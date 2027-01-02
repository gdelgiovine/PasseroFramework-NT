using Wisej.Web;
using Passero.Framework.NT.Wisej;
using EditSession = Passero.Framework.NT.Wisej.WisejEditSession;

namespace Passero.Framework.NT.Pubs
{
    public partial class PubsForm : Form
    {
        private readonly PubsDatabase _db = null!;
        private readonly EditSession _window = null!;
        private readonly OrmEngine _engine;
        private readonly bool _readOnly;
        private readonly EntityPage<Publisher> _publishers = null!;
        private readonly EntityPage<Title> _titles = null!;
        private readonly EntityPage<Sale> _sales = null!;
        private Form? _dialog;
        private Func<Form>? _reportFactory = null;
        private Func<Task>? _reportSmoke = null;
        partial void ConfigureReporting();
        private bool _ready, _busy, _closing;

        public PubsForm()
        {
            InitializeComponent();
        }

        public PubsForm(PubsDatabase db, OrmEngine engine, bool readOnly, bool smoke = false) : this()
        {
            _db = db; _engine = engine; _readOnly = readOnly;
            Text = "PasseroFramework-NT | Pubs | " + engine + (readOnly ? " | Reader" : " | Editor");
            // Keep the entire fixture below the Wisej startup notification area,
            // following the already validated F17 real-browser host layout.
            if (smoke)
            {
                StartPosition = FormStartPosition.Manual;
                Location = new System.Drawing.Point(30, 145);
                Height = 700;
            }
            _window = EditSession.OpenAuthenticated(DemoPolicy.Principal(readOnly), new DemoPolicy(), a => db.Factory(engine, a));
            _publishers = new(_window, PubsQueries.Publishers, readOnly, ShowQbe, SetStatus, _publishersTab, _publishersGrid, _publishersError);
            _titles = new(_window, PubsQueries.Titles, readOnly, ShowQbe, SetStatus, _titlesTab, _titlesGrid, _titlesError);
            _sales = new(_window, PubsQueries.Sales, readOnly, ShowQbe, SetStatus, _salesTab, _salesGrid, _salesError);
            _publishers.TextField(_publishersPublisherIdBox, "Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
            _publishers.TextField(_publishersNameBox, "Name", p => p.pub_name, (p,v) => p.pub_name = v);
            _publishers.TextField(_publishersCityBox, "City", p => p.city, (p,v) => p.city = v);
            _publishers.TextField(_publishersStateBox, "State", p => p.state, (p,v) => p.state = v);
            _publishers.TextField(_publishersCountryBox, "Country", p => p.country, (p,v) => p.country = v);
            _titles.TextField(_titlesTitleIdBox, "Title ID", p => p.title_id, (p,v) => p.title_id = v);
            _titles.TextField(_titlesTitleBox, "Title", p => p.title, (p,v) => p.title = v);
            _titles.TextField(_titlesPublisherIdBox, "Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
            _titles.TextField(_titlesCategoryBox, "Category", p => p.type, (p,v) => p.type = v);
            _titles.NumberField(nameof(Title.price), _titlesPriceBox, "Price", p => p.price, (p,v) => p.price = v, decimal.Parse);
            _titles.NumberField(nameof(Title.ytd_sales), _titlesYtdSalesBox, "YTD sales", p => p.ytd_sales, (p,v) => p.ytd_sales = v, int.Parse);
            _sales.TextField(_salesStoreIdBox, "Store ID", p => p.stor_id, (p,v) => p.stor_id = v);
            _sales.TextField(_salesOrderBox, "Order", p => p.ord_num, (p,v) => p.ord_num = v);
            _sales.TextField(_salesTitleIdBox, "Title ID", p => p.title_id, (p,v) => p.title_id = v);
            _sales.NumberField(nameof(Sale.qty), _salesQuantityBox, "Quantity", p => p.qty, (p,v) => p.qty = v, int.Parse);
            _sales.TextField(_salesTermsBox, "Terms", p => p.payterms, (p,v) => p.payterms = v);
            _addCatalogue.Visible = !readOnly;
            ConfigureReporting();
            _titlesReport.Visible = _reportFactory is not null;
            _testActions.Visible = smoke;
            _normalStatus.Visible = !smoke;
            FormClosing += Closing;
        }

        private void SetStatus(string text)
        {
            _status.Text = text;
            _normalStatus.Text = text;
        }

        private async void TitlesOfPublisherClick(object? sender, EventArgs e) => await RunAsync(async () =>
        {
            var id = _publishers.Vm.ModelItem?.pub_id ?? throw new InvalidOperationException("Select a publisher.");
            await _titles.LoadAsync(PubsQueries.ForPublisher(id)); _tabs.SelectedIndex = 1;
            SetStatus("Titles for publisher " + id);
        });

        private async void SalesOfTitleClick(object? sender, EventArgs e) => await RunAsync(async () =>
        {
            var id = _titles.Vm.ModelItem?.title_id ?? throw new InvalidOperationException("Select a title.");
            await _sales.LoadAsync(PubsQueries.ForTitle(id)); _tabs.SelectedIndex = 2;
            SetStatus("Sales for title " + id);
        });

        private async void AllRecordsClick(object? sender, EventArgs e) =>
            await RunAsync(async () => { await LoadAllAsync(); SetStatus("All records"); });

        private async void AddCatalogueClick(object? sender, EventArgs e) =>
            await RunAsync(async () => { var id = await PubsQueries.AddCatalogAsync(_window.Session); await LoadAllAsync(); SetStatus("Committed publisher, title and sale: " + id); });

        private void TitlesReportClick(object? sender, EventArgs e)
        {
            if (_reportFactory is { } createReport)
                _ = RunAsync(() => { OpenDialog(createReport()); return Task.CompletedTask; });
        }

        private async void RunSmokeClick(object? sender, EventArgs e) => await RunAsync(RunSmokeAsync);

        private bool Clean => _publishers.Clean && _titles.Clean && _sales.Clean;
        private async Task RunAsync(Func<Task> action)
        {
            if (!_ready || _busy || _dialog is not null) return;
            if (!Clean) { SetStatus("Save or undo edits before switching records or opening a query."); return; }
            _busy = true; _tabs.Enabled = false;
            try { await _window.RunAsync(_ => action()); }
            catch (Exception ex) { SetStatus("Error: " + ex.Message); Console.Error.WriteLine(ex); }
            finally { _tabs.Enabled = true; _busy = false; }
        }
        public async Task InitializeAsync()
        {
            _busy = true;
            try { await LoadAllAsync(); _ready = true; SetStatus("Ready F19 " + _engine); }
            catch (Exception ex) { SetStatus("Error: " + ex.Message); throw; }
            finally { _busy = false; }
        }
        private async Task LoadAllAsync()
        {
            await _publishers.LoadAsync(); await _titles.LoadAsync(); await _sales.LoadAsync();
        }
        private void ShowQbe(Form dialog)
        {
            if (!_ready || _busy || _dialog is not null || !Clean)
            { dialog.Dispose(); SetStatus("Save or undo edits before opening a query."); return; }
            OpenDialog(dialog);
        }
        private void OpenDialog(Form dialog)
        {
            _dialog = dialog; _tabs.Enabled = false; _actions.Enabled = false;
            dialog.FormClosed += (_, _) => { _dialog = null; _tabs.Enabled = true; _actions.Enabled = true; };
            dialog.Show();
        }
        public async Task RunSmokeAsync()
        {
            if (_readOnly) throw new InvalidOperationException("Smoke requires editor mode.");
            Require(_publishers.Vm.Count == 3 && _titles.Vm.Count == 4 && _sales.Vm.Count == 4, "seed rows");
            using (var query = _publishers.CreateQbe())
            {
                query.SetFilter(nameof(Publisher.pub_id), FilterOperator.Equal, "0736");
                await query.SearchAsync();
                Require(query.Results.Count == 1, "QBE publisher");
                Require(await query.ApplyAsync() == OperationOutcome.Succeeded, "QBE apply");
            }
            await _titles.LoadAsync(PubsQueries.ForPublisher("0736"));
            Require(_titles.Vm.Count == 2, "publisher detail");
            if (_reportSmoke is { } exerciseReport) await exerciseReport();
            await _sales.LoadAsync(PubsQueries.ForTitle("BU1032"));
            Require(_sales.Vm.Count == 2, "sale detail");
            (await _publishers.Nav.ExecuteWithExecutionResultAsync(NavigationAction.New)).ThrowIfFailed();
            Require(_publishers.Vm.AddNewState && string.IsNullOrEmpty(_publishers.Vm.ModelItem!.pub_id), "blank insert buffer");
            _publishers.Boxes["Publisher ID"].Text = "F190";
            _publishers.Boxes["Name"].Text = "F19 smoke publisher";
            _publishers.Nav.MarkEditorPending();
            Require((await _publishers.Nav.ExecuteWithResultAsync(NavigationAction.Save)).Outcome == OperationOutcome.Committed, "CRUD insert");
            await _publishers.LoadAsync();
            int position = _publishers.Vm.ModelItems.ToList().FindIndex(p => p.pub_id == "F190");
            Require(position >= 0, "persisted insert");
            await _publishers.Nav.SelectPositionAsync(position, _publishers.Revision);
            _publishers.Boxes["Name"].Text = "F19 updated";
            _publishers.Nav.MarkEditorPending();
            Require((await _publishers.Nav.ExecuteWithResultAsync(NavigationAction.Save)).Outcome == OperationOutcome.Committed, "CRUD update");
            Require((await _publishers.Nav.ExecuteWithResultAsync(NavigationAction.Delete)).Outcome == OperationOutcome.Committed, "CRUD delete");
            string added = await PubsQueries.AddCatalogAsync(_window.Session);
            await _titles.LoadAsync(PubsQueries.ForPublisher(added));
            Require(_titles.Vm.Count == 1, "UoW title");
            await _sales.LoadAsync(PubsQueries.ForTitle(_titles.Vm.ModelItem!.title_id));
            Require(_sales.Vm.Count == 1, "UoW sale");
            await using var reader = EditSession.OpenAuthenticated(DemoPolicy.Principal(true), new DemoPolicy(), a => _db.Factory(_engine, a));
            var readVm = reader.Session.CreateViewModel<Publisher>();
            (await readVm.LoadWithResultAsync()).ThrowIfFailed();
            Require(readVm.Count == 4 && !readVm.CanExecute(ViewModelCommand.AddNew) && !readVm.CanAccess(DataOperation.Delete), "reader policy");
            await LoadAllAsync();
            SetStatus((_reportSmoke is null ? "PASS F19 " : "PASS F19 RDL ") + _engine);
            Console.WriteLine(_status.Text);
        }
        private static void Require(bool ok, string step) { if (!ok) throw new InvalidOperationException("F19: " + step); }
        private async void Closing(object? sender, FormClosingEventArgs e)
        {
            if (_closing) return;
            e.Cancel = true;
            if (_busy || _dialog is not null || !Clean) { SetStatus("Close the query or save/undo edits first."); return; }
            try { await ShutdownAsync(); Close(); }
            catch (Exception ex) { SetStatus(ex.Message); }
        }
        public async Task ShutdownAsync()
        {
            if (_closing) return;
            _publishersGrid.DataSource = null;
            _titlesGrid.DataSource = null;
            _salesGrid.DataSource = null;
            await _window.DisposeAsync();
            await _db.DisposeAsync();
            _closing = true;
        }
    }
}
