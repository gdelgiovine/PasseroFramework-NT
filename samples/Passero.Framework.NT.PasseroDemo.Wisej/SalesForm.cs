using Wisej.Web;
using Passero.Framework.NT.PasseroDemo.Fixtures;

namespace Passero.Framework.NT.PasseroDemo.WisejHost;

public partial class SalesForm : Form
{
    private DemoDatabase? _database;
    private PasseroSession? _session;
    private DemoLookups? _lookups;
    private DemoEditors? _editors;
    private bool _atomicDisabled;
    private MasterDetailPage<Salesmaster, Salesdetail>? _page;
    private bool _initializing, _testing, _closing, _shuttingDown;

    public SalesForm() => InitializeComponent();

    private void Configure(DemoDatabase db, DemoOrmMode engine, bool reader, bool smoke)
    {
        _database = db;
        _session = db.OpenSession(engine, reader);
        var editors = _editors = new DemoEditors(_session);
        _lookups = editors.Lookups();
        var linked = editors.Sales(() => _page?.Nav.ActiveViewModelKey != "Detail" || !_page.Nav.HasPendingEditor);
        _page = new(this, linked, navigatorBar, masterEdit, masterRows, masterGrid, masterErrors,
            detailEdit, detailRows, detailGrid, detailErrors, detailGroup, masterButton, detailButton, status, reader);
        _page.Master.Bind(m_ord_num, nameof(Salesmaster.ord_num), true);
        _page.Master.Bind(m_stor_id, nameof(Salesmaster.stor_id));
        _page.Master.Bind(m_ord_date, nameof(Salesmaster.ord_date));
        _page.Master.Bind(m_payterms, nameof(Salesmaster.payterms));
        _page.Master.Bind(m_stor_ord_num, nameof(Salesmaster.stor_ord_num));
        _page.Master.Bind(m_stor_ord_date, nameof(Salesmaster.stor_ord_date));
        _page.Detail.Bind(d_ord_num, nameof(Salesdetail.ord_num), true);
        _page.Detail.Bind(d_title_id, nameof(Salesdetail.title_id));
        _page.Detail.Bind(d_qty, nameof(Salesdetail.qty));
        _page.Detail.Bind(d_price, nameof(Salesdetail.price));
        Text = "Sales Orders | " + engine + (reader ? " | Reader" : " | Editor");
        atomicButton.Visible = !reader;
        smokeButton.Visible = smoke;
        smokeButton.Enabled = false;
        FormClosing += Closing;
    }

    internal static async Task<SalesForm> OpenAsync(DemoOrmMode engine, bool reader, bool smoke)
    {
        var db = await DemoDatabase.CreateAsync();
        SalesForm? form = null;
        try
        {
            form = new SalesForm();
            form.Configure(db, engine, reader, smoke);
            form._initializing = true;
            form.Show();
            await form._page!.LoadAsync();
            form._initializing = false;
            form.smokeButton.Enabled = true;
            form.status.Text = "Ready Sales Orders";
            Application.Update(form);
            return form;
        }
        catch
        {
            if (form is not null) { await form.ShutdownAsync(); form.Close(); }
            else await db.DisposeAsync();
            throw;
        }
    }

    private async void LookupMasterClick(object? sender, EventArgs e)
    {
        if (_page is null || !_page.Activate(false)) return;
        var vm = _page.Master.Vm;
        bool writable = _page.Master.CanWrite;
        await _page.RunLookupAsync(false, async () =>
        {
            var expected = vm.ModelItem;
            var selected = await DemoQueryUi.PickAsync(this, _session!.CreateRepository<Store>(), nameof(Store.stor_id), m_stor_id.Text);
            if (selected is null) return "Lookup canceled.";
            if (writable && expected is not null) vm.EditCurrent(expected, row => row.stor_id = selected.stor_id);
            return selected.stor_name ?? selected.stor_id;
        });
    }
    private Task LookupMasterAsync() => _page!.RunLookupAsync(false, async () =>
    {
        var result = await _lookups!.StoreAsync(m_stor_id.Text);
        return result.Item is { } item ? item.stor_name ?? "" : "Master lookup: " + result.Outcome;
    });

    private async void LookupDetailClick(object? sender, EventArgs e)
    {
        if (_page is null || !_page.Activate(true)) return;
        var vm = _page.Detail.Vm;
        bool writable = _page.Detail.CanWrite && vm.AddNewState;
        await _page.RunLookupAsync(true, async () =>
        {
            var expected = vm.ModelItem;
            var repo = _session!.CreateRepository<Title>();
            using var lookup = new LookupSession<Title>(repo);
            var result = await lookup.SelectAsync(_ => DemoQueryUi.PickAsync(this, repo, nameof(Title.title_id), d_title_id.Text),
                row => [new(nameof(Title.title_id), row.title_id)], _session.LifetimeToken);
            result.ThrowIfFailed();
            if (result.Value?.Item is not { } selected) return "Lookup: " + result.Value?.Outcome;
            if (writable && expected is not null) DemoLookups.ApplyTitle(vm, expected, selected);
            return selected.title;
        });
    }
    private Task LookupDetailAsync() => _page!.RunLookupAsync(true, async () =>
    {
        var result = await _lookups!.TitleAsync(d_title_id.Text);
        if (result.Item is not { } item) return "Detail lookup: " + result.Outcome;
        if (_page.Detail.Vm.AddNewState) DemoLookups.ApplyTitle(_page.Detail.Vm, _page.Detail.Vm.ModelItem!, item);
        return item.title ?? "";
    });

    private async Task<int> DuplicateOrderAsync()
    {
        if (_atomicDisabled) throw new InvalidOperationException("Reopen the fixture before another atomic request.");
        bool attempted = false;
        atomicButton.Enabled = false;
        try
        {
            return await _page!.RunAtomicAsync(async () =>
            {
                var master = _page.Master.Vm.ModelItemShadow!;
                var detail = _page.Detail.Vm.ModelItemShadow!;
                attempted = true;
                var result = await _editors!.CreateOrderWithLineAsync(
                    new Salesmaster { stor_id = master.stor_id, ord_date = master.ord_date, payterms = master.payterms },
                    new Salesdetail { title_id = detail.title_id, qty = detail.qty, price = detail.price });
                return result.Header.ord_num;
            }, row => row.ord_num);
        }
        catch { _atomicDisabled = attempted; throw; }
        finally { atomicButton.Enabled = !_atomicDisabled; }
    }

    private async void AtomicClick(object? sender, EventArgs e)
    {
        try { await DuplicateOrderAsync(); }
        catch (Exception ex) { status.Text = "Error: " + ex.Message; Console.Error.WriteLine(ex); }
    }

    internal async Task RunSmokeAsync()
    {
        await _page!.SmokeAsync(
        async () => { m_stor_id.Text = "S001"; m_ord_date.Text = new DateTime(2026, 4, 1).ToString(); m_stor_ord_num.Text = "F195-SALE"; await LookupMasterAsync(); },
        m => m.stor_ord_num == "F195-SALE" && m.ord_num > 2,
        async () => { d_title_id.Text = "T00002"; d_qty.Text = "3"; await LookupDetailAsync(); },
        d => d.ord_num == _page.Master.Vm.ModelItem!.ord_num,
        d => d.title_id == "T00002" && d.qty == 3 && d.price == 25m,
        () => d_qty.Text = "4",
        d => d.qty == 4);
        if (!_page.IsReader)
        {
            var id = await DuplicateOrderAsync();
            if (_page.Master.Vm.ModelItem?.ord_num != id || _page.Detail.Vm.Count != 1 ||
                _page.Detail.Vm.ModelItem?.ord_num != id) throw new InvalidOperationException("Atomic order scope failed.");
        }
    }

    private async void SmokeClick(object? sender, EventArgs e)
    {
        if (_page is null || _testing || !_page.Clean) return;
        _testing = true;
        smokeButton.Enabled = closeButton.Enabled = false;
        try { await RunSmokeAsync(); status.Text = "PASS Sales Orders"; }
        catch (Exception ex) { status.Text = "Error: " + ex.Message; Console.Error.WriteLine(ex); }
        finally { _testing = false; smokeButton.Enabled = closeButton.Enabled = true; Application.Update(this); }
    }

    private async void CloseClick(object? sender, EventArgs e) => await RequestCloseAsync(false);

    private async void Closing(object? sender, FormClosingEventArgs e)
    {
        if (_closing) return;
        e.Cancel = true;
        await RequestCloseAsync(true);
    }

    internal async Task RequestCloseAsync(bool defer)
    {
        if (_closing || _shuttingDown) return;
        if (_initializing || _testing || _page?.Clean == false)
        { status.Text = "Wait or save/undo edits before closing."; return; }
        _shuttingDown = true;
        if (defer) await Task.Yield();
        try { await ShutdownAsync(); Close(); }
        catch (Exception ex) { status.Text = "Error: " + ex.Message; Console.Error.WriteLine(ex); }
    }

    private async Task ShutdownAsync()
    {
        if (_closing) return;
        _shuttingDown = true;
        if (_page is not null) _page.Dispose();
        else navigatorBar.Dispose();
        if (_session is not null) await _session.DisposeAsync();
        if (_database is not null) await _database.DisposeAsync();
        masterEdit.Dispose(); masterRows.Dispose(); detailEdit.Dispose(); detailRows.Dispose();
        _closing = true;
    }
}
