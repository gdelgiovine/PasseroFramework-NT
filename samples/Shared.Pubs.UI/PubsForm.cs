using System.Globalization;
#if WISEJ
using Wisej.Web;
using Passero.Framework.NT.Wisej;
using EditSession = Passero.Framework.NT.Wisej.WisejEditSession;
#else
using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;
using EditSession = Passero.Framework.NT.WinFormsNT.WinFormsNtEditSession;
#endif
#if F19_RDL
using System.Text;
#if WISEJ
using Passero.Framework.NT.Reports;
#else
using Passero.Framework.NT.Reports.WinFormsNT;
#endif
#endif

namespace Passero.Framework.NT.Pubs;

public sealed class PubsForm : Form
{
    private readonly PubsDatabase _db;
    private readonly EditSession _window;
    private readonly OrmEngine _engine;
    private readonly bool _readOnly;
    private readonly EntityPage<Publisher> _publishers;
    private readonly EntityPage<Title> _titles;
    private readonly EntityPage<Sale> _sales;
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly Label _status = new() { AutoSize = true, Text = "Loading catalogue..." };
    private readonly FlowLayoutPanel _actions = new() { Dock = DockStyle.Top, Height = 68 };
    private Form? _dialog;
    private bool _ready, _busy, _closing;

    public PubsForm(PubsDatabase db, OrmEngine engine, bool readOnly, bool smoke = false)
    {
        _db = db; _engine = engine; _readOnly = readOnly;
        Text = "PasseroFramework-NT | Pubs | " + engine + (readOnly ? " | Reader" : " | Editor");
        Width = 1120; Height = 740;
#if WISEJ
        // Keep the entire fixture below the Wisej startup notification area,
        // following the already validated F17 real-browser host layout.
        if (smoke)
        {
            StartPosition = FormStartPosition.Manual;
            Location = new System.Drawing.Point(30, 145);
            Height = 700;
        }
#endif
        _window = EditSession.OpenAuthenticated(DemoPolicy.Principal(readOnly), new DemoPolicy(), a => db.Factory(engine, a));
        _publishers = new(_window, PubsQueries.Publishers, readOnly, ShowQbe, SetStatus);
        _titles = new(_window, PubsQueries.Titles, readOnly, ShowQbe, SetStatus);
        _sales = new(_window, PubsQueries.Sales, readOnly, ShowQbe, SetStatus);
        _publishers.TextField("Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
        _publishers.TextField("Name", p => p.pub_name, (p,v) => p.pub_name = v);
        _publishers.TextField("City", p => p.city, (p,v) => p.city = v);
        _publishers.TextField("State", p => p.state, (p,v) => p.state = v);
        _publishers.TextField("Country", p => p.country, (p,v) => p.country = v);
        _titles.TextField("Title ID", p => p.title_id, (p,v) => p.title_id = v);
        _titles.TextField("Title", p => p.title, (p,v) => p.title = v);
        _titles.TextField("Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
        _titles.TextField("Category", p => p.type, (p,v) => p.type = v);
        _titles.NumberField(nameof(Title.price), "Price", p => p.price, (p,v) => p.price = v, decimal.Parse);
        _titles.NumberField(nameof(Title.ytd_sales), "YTD sales", p => p.ytd_sales, (p,v) => p.ytd_sales = v, int.Parse);
        _sales.TextField("Store ID", p => p.stor_id, (p,v) => p.stor_id = v);
        _sales.TextField("Order", p => p.ord_num, (p,v) => p.ord_num = v);
        _sales.TextField("Title ID", p => p.title_id, (p,v) => p.title_id = v);
        _sales.NumberField(nameof(Sale.qty), "Quantity", p => p.qty, (p,v) => p.qty = v, int.Parse);
        _sales.TextField("Terms", p => p.payterms, (p,v) => p.payterms = v);
        AddPage("Publishers", _publishers); AddPage("Titles", _titles); AddPage("Sales", _sales);
        ButtonAction("Titles of publisher", async () =>
        {
            var id = _publishers.Vm.ModelItem?.pub_id ?? throw new InvalidOperationException("Select a publisher.");
            await _titles.LoadAsync(PubsQueries.ForPublisher(id)); _tabs.SelectedIndex = 1;
            SetStatus("Titles for publisher " + id);
        });
        ButtonAction("Sales of title", async () =>
        {
            var id = _titles.Vm.ModelItem?.title_id ?? throw new InvalidOperationException("Select a title.");
            await _sales.LoadAsync(PubsQueries.ForTitle(id)); _tabs.SelectedIndex = 2;
            SetStatus("Sales for title " + id);
        });
        ButtonAction("All records", async () => { await LoadAllAsync(); SetStatus("All records"); });
        if (!readOnly)
            ButtonAction("Add catalogue (transaction)", async () => { var id = await PubsQueries.AddCatalogAsync(_window.Session); await LoadAllAsync(); SetStatus("Committed publisher, title and sale: " + id); });
#if F19_RDL
        ButtonAction("Titles report", () => { OpenDialog(CreateReport()); return Task.CompletedTask; });
#endif
        Controls.Add(_tabs); Controls.Add(_actions);
        if (smoke)
        {
            // Reserve a distinct footer for the actual test action and result.
            var testActions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52 };
            AddAction(testActions, "Run F19 test", RunSmokeAsync);
            testActions.Controls.Add(_status);
            Controls.Add(testActions);
        }
        else _actions.Controls.Add(_status);
        FormClosing += Closing;
    }

    private void AddPage(string caption, Control content)
    {
        var page = new TabPage { Text = caption }; page.Controls.Add(content);
        _tabs.TabPages.Add(page);
    }
    private void SetStatus(string text) => _status.Text = text;
    private void ButtonAction(string caption, Func<Task> work) => AddAction(_actions, caption, work);
    private void AddAction(FlowLayoutPanel panel, string caption, Func<Task> work)
    {
        var b = new Button { Text = caption, AutoSize = true };
        b.Click += async (_, _) => await RunAsync(work);
        panel.Controls.Add(b);
    }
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
#if F19_RDL
    private QBEReport<Title> CreateReport(IQbeReportPresenter? presenter = null)
    {
        var template = Path.Combine(AppContext.BaseDirectory, "PubsTitles.rdlc");
        var query = QbeQuery<Title>.ForEntity(fields: PubsQueries.Titles, fixedQuery: _titles.Scope);
        var report = new QbeReport<Title>("Pubs", "Titles catalogue", template, "Items",
            new QbeSession<Title>(query, _titles.Vm.Repository), new SsrsReportRenderer(),
            parameters: new Dictionary<string, IReadOnlyList<string>> { ["Title"] = new[] { "Pubs titles catalogue" } });
#if WISEJ
        return new QBEReport<Title>(report, presenter ?? new WisejReportPresenter());
#else
        return new QBEReport<Title>(report, presenter ?? new SsrsReportPresenter());
#endif
    }
#endif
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
#if F19_RDL
        await ExerciseReportAsync();
#endif
        await _sales.LoadAsync(PubsQueries.ForTitle("BU1032"));
        Require(_sales.Vm.Count == 2, "sale detail");
        await _publishers.Nav.ExecuteAsync(NavigationAction.New);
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
        await readVm.LoadAsync();
        Require(readVm.Count == 4 && !readVm.CanExecute(ViewModelCommand.AddNew) && !readVm.CanAccess(DataOperation.Delete), "reader policy");
        await LoadAllAsync();
#if F19_RDL
        SetStatus("PASS F19 RDL " + _engine);
#else
        SetStatus("PASS F19 " + _engine);
#endif
        Console.WriteLine(_status.Text);
    }
#if F19_RDL
    private async Task ExerciseReportAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var ct = timeout.Token;
        var renderer = new SsrsReportRenderer();
        var presenter = new ReportProbe();
        using var report = CreateReport(presenter);
        var htmlFormat = renderer.Formats.Single(f => f.Name == "HTML5");
        var scoped = await report.RenderAsync(htmlFormat, ct: ct);
        var scopedText = Encoding.UTF8.GetString(scoped.Bytes);
        Require(scoped.Request.DataSets["Items"].Count == 2 &&
            scopedText.Contains("Business data essentials") &&
            scopedText.Contains("Practical database design") &&
            !scopedText.Contains("Modern application architecture") &&
            !scopedText.Contains("Understanding organizations"), "report publisher scope");
        report.SetFilter(nameof(Title.title_id), FilterOperator.Equal, "BU1032");
        var html = await report.RenderAsync(htmlFormat, ct: ct);
        var text = Encoding.UTF8.GetString(html.Bytes);
        Require(html.Request.DataSets["Items"].Count == 1 &&
            text.Contains("Business data essentials") &&
            !text.Contains("Practical database design") &&
            !text.Contains("Modern application architecture"), "report QBE scope");
        var rows = (IReadOnlyList<Title>)html.Request.DataSets["Items"].Rows;
        Require(rows.Single().title_id == "BU1032" && rows[0].Qty == 120 &&
            rows[0].Total == 2398.80m, "report typed computed values");
        var pdf = await report.RenderAsync(QbeReportFormat.Pdf, ct: ct);
        Require(pdf.Bytes.AsSpan().StartsWith("%PDF-"u8) &&
            pdf.Request.DataSets["Items"].Count == 1, "report PDF");
#if WISEJ
        Require(presenter.Count == 3, "Wisej native HTML/PDF preview controls");
#else
        await report.PreviewAsync(ct);
        Require(report.LastNativePreview?.DataSets["Items"].Count == 1 &&
            report.LastOutput is null && presenter.NativeCount == 1 &&
            presenter.Count == 3, "WinForms-NT native report preview");
#endif
        Require(_titles.Vm.Count == 2, "report must not change target ViewModel");
        Console.WriteLine("PASS F19 reporting scope, HTML, PDF and native preview " + _engine);
    }

#if WISEJ
    private sealed class ReportProbe : IQbeReportPresenter
    {
        public int Count { get; private set; }
        public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            using var preview = new WisejReportPresenter().CreatePreview(output);
            Require(!export && preview.Controls.Count == 1 &&
                (output.Request.Format == QbeReportFormat.Pdf ? preview.Controls[0] is PdfViewer : preview.Controls[0] is HtmlPanel),
                "Wisej report preview control");
            preview.Show();
            preview.Close();
            Count++;
            return Task.CompletedTask;
        }
    }
#else
    private sealed class ReportProbe : IQbeNativeReportPresenter
    {
        public int Count { get; private set; }
        public int NativeCount { get; private set; }
        public Task PresentAsync(QbeReportOutput output, bool export, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Require(!export, "report preview probe");
            Count++;
            return Task.CompletedTask;
        }

        public async Task PresentNativeAsync(QbeReportRequest request, CancellationToken ct)
        {
            Require(request.DataSets["Items"].Count == 1, "native report dataset");
            using var preview = new Form { Text = request.Name, Width = 900, Height = 600 };
            using var viewer = SsrsReportPresenter.CreateViewer(request, ct);
            Exception? error = null;
            var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            viewer.RenderingComplete += (_, e) => { error = e.Exception; rendered.TrySetResult(); };
            viewer.ReportError += (_, e) => { error = e.Exception; e.Handled = true; rendered.TrySetResult(); };
            preview.Controls.Add(viewer);
            preview.Show();
            viewer.RefreshReport();
            await rendered.Task.WaitAsync(TimeSpan.FromSeconds(60), ct);
            ct.ThrowIfCancellationRequested();
            if (error is not null) throw new InvalidOperationException("Native Pubs report rendering failed.", error);
            Require(viewer.GetTotalPages() > 0, "native report pages");
            preview.Close();
            NativeCount++;
        }
    }
#endif
#endif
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
        await _window.DisposeAsync();
        await _db.DisposeAsync();
        _closing = true;
    }
}

internal sealed class EntityPage<T> : UserControl where T : class, new()
{
    private readonly FlowLayoutPanel _editor = new() { Dock = DockStyle.Top, Height = 108, AutoScroll = true };
    private readonly DirectBindingAdapter<T> _fields;
    private readonly ValidationAdapter<T> _validation;
    private readonly CommittedRowsBinding<T> _rows;
    private readonly bool _readOnly;
    private readonly QbeField<T>[] _queryFields;
    private bool _writing;
    public ViewModel<T> Vm { get; }
    public DataNavigator<T> Nav { get; }
    public long Revision => _rows.Revision;
    public QuerySpec? Scope { get; private set; }
    public Dictionary<string, TextBox> Boxes { get; } = new();
    public bool Clean => !Nav.IsBusy && !Nav.IsDirty && !Nav.HasPendingEditor && !Nav.RequiresReconciliation;

    public EntityPage(EditSession window, QbeField<T>[] queryFields, bool readOnly, Action<Form> showQuery, Action<string> status)
    {
        Dock = DockStyle.Fill; _readOnly = readOnly; _queryFields = queryFields;
        Vm = window.Session.CreateViewModel<T>();
        var source = window.Own(new BindingSource());
        _rows = window.Own(new CommittedRowsBinding<T>(Vm, source));
        var grid = window.Own(new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false });
        foreach (var field in queryFields)
            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = field.Property, HeaderText = field.Caption, Width = 145, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.DataSource = source;
        var error = new Label { Dock = DockStyle.Bottom, Height = 30 };
        _validation = window.Own(new ValidationAdapter<T>(Vm));
        _validation.BindSummary(message => error.Text = message);
        _fields = window.Own(new DirectBindingAdapter<T>(Vm));
        var toolbar = window.Own(new DataNavigatorBar<T>(Vm, _fields.ReadControls, _fields.WriteControls) { Dock = DockStyle.Top, Height = 75 });
        Nav = toolbar.Navigator; Nav.AttachValidation(_validation);
        Nav.Error += (_, e) => status(e.Exception.Message);
        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0) await Nav.SelectPositionAsync(e.RowIndex, _rows.Revision);
        };
        var qbe = new Button { Text = "QBE search", Dock = DockStyle.Top, Height = 32 };
        qbe.Click += (_, _) => showQuery(CreateQbe());
        Controls.Add(grid); Controls.Add(error); Controls.Add(_editor); Controls.Add(qbe); Controls.Add(toolbar);
    }
    private TextBox Field(string caption)
    {
        var box = new TextBox { Width = 150, ReadOnly = _readOnly };
        _editor.Controls.Add(new Label { Text = caption, AutoSize = true }); _editor.Controls.Add(box);
        Boxes.Add(caption, box);
        box.TextChanged += (_, _) =>
        {
            if (!_writing && !_readOnly && Vm.HasCurrent && !Nav.IsBusy) Nav.MarkEditorPending();
        };
        return box;
    }
    private void Display(TextBox box, string value)
    { _writing = true; try { box.Text = value; } finally { _writing = false; } }
    public void TextField(string caption, Func<T,string> read, Action<T,string> write)
    {
        var box = Field(caption);
        _fields.Bind(read, v => Display(box, v), () => box.Text, write, "");
    }
    public void NumberField<TValue>(string member, string caption, Func<T,TValue> read, Action<T,TValue> write,
        Func<string, IFormatProvider, TValue> parse)
    {
        var box = Field(caption);
        _fields.BindValidated(_validation, member, read, v => Display(box, Convert.ToString(v, CultureInfo.CurrentCulture) ?? ""),
            () => parse(box.Text, CultureInfo.CurrentCulture), write, errorMessage: "Enter a valid number.");
    }
    public async Task LoadAsync(QuerySpec? query = null)
    {
        if (!Clean) throw new InvalidOperationException("Save or undo pending edits.");
        await Vm.LoadAsync(query ?? new QuerySpec());
        if (Vm.LastOutcome != OperationOutcome.Succeeded) throw new InvalidOperationException("Load failed.", Vm.LastOperationError);
        Scope = query;
    }
    public QBEForm<T> CreateQbe() => new(new QbeSession<T>(QbeQuery<T>.ForEntity(fields: _queryFields, fixedQuery: Scope), Vm.Repository, Vm, Nav.FlushEditors, () => !Nav.HasPendingEditor));
}
