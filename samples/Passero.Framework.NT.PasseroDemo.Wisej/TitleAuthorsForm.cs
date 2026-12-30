using Wisej.Web;
using Passero.Framework.NT.PasseroDemo.Fixtures;

namespace Passero.Framework.NT.PasseroDemo.WisejHost;

public partial class TitleAuthorsForm : Form
{
    private DemoDatabase? _database;
    private PasseroSession? _session;
    private DemoLookups? _lookups;
    private MasterDetailPage<Title, Titleauthor>? _page;
    private bool _initializing, _testing, _closing, _shuttingDown;

    public TitleAuthorsForm() => InitializeComponent();

    private void Configure(DemoDatabase db, DemoOrmMode engine, bool reader, bool smoke)
    {
        _database = db;
        _session = db.OpenSession(engine, reader);
        var editors = new DemoEditors(_session);
        _lookups = editors.Lookups();
        var linked = editors.TitleAuthors(() => _page?.Nav.ActiveViewModelKey != "Detail" || !_page.Nav.HasPendingEditor);
        _page = new(this, linked, navigatorBar, masterEdit, masterRows, masterGrid, masterErrors,
            detailEdit, detailRows, detailGrid, detailErrors, detailGroup, masterButton, detailButton, status, reader);
        _page.Master.Bind(m_title_id, nameof(Title.title_id));
        _page.Master.Bind(m_title, nameof(Title.title));
        _page.Master.Bind(m_type, nameof(Title.type));
        _page.Master.Bind(m_pub_id, nameof(Title.pub_id));
        _page.Master.Bind(m_price, nameof(Title.price));
        _page.Master.Bind(m_advance, nameof(Title.advance));
        _page.Master.Bind(m_royalty, nameof(Title.royalty));
        _page.Master.Bind(m_ytd_sales, nameof(Title.ytd_sales));
        _page.Master.Bind(m_notes, nameof(Title.notes));
        _page.Master.Bind(m_pubdate, nameof(Title.pubdate));
        _page.Detail.Bind(d_title_id, nameof(Titleauthor.title_id), true);
        _page.Detail.Bind(d_au_id, nameof(Titleauthor.au_id));
        _page.Detail.Bind(d_au_ord, nameof(Titleauthor.au_ord));
        _page.Detail.Bind(d_royaltyper, nameof(Titleauthor.royaltyper));
        Text = "Titles and Authors | " + engine + (reader ? " | Reader" : " | Editor");
        smokeButton.Visible = smoke;
        smokeButton.Enabled = false;
        FormClosing += Closing;
    }

    internal static async Task<TitleAuthorsForm> OpenAsync(DemoOrmMode engine, bool reader, bool smoke)
    {
        var db = await DemoDatabase.CreateAsync();
        TitleAuthorsForm? form = null;
        try
        {
            form = new TitleAuthorsForm();
            form.Configure(db, engine, reader, smoke);
            form._initializing = true;
            form.Show();
            await form._page!.LoadAsync();
            form._initializing = false;
            form.smokeButton.Enabled = true;
            form.status.Text = "Ready Titles and Authors";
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
            var selected = await DemoQueryUi.PickAsync(this, _session!.CreateRepository<Publisher>(), nameof(Publisher.pub_id), m_pub_id.Text);
            if (selected is null) return "Lookup canceled.";
            if (writable && expected is not null) vm.EditCurrent(expected, row => row.pub_id = selected.pub_id);
            return selected.pub_name ?? selected.pub_id;
        });
    }
    private Task LookupMasterAsync() => _page!.RunLookupAsync(false, async () =>
    {
        var result = await _lookups!.PublisherAsync(m_pub_id.Text);
        return result.Item is { } item ? item.pub_name ?? "" : "Master lookup: " + result.Outcome;
    });

    private async void LookupDetailClick(object? sender, EventArgs e)
    {
        if (_page is null || !_page.Activate(true)) return;
        var vm = _page.Detail.Vm;
        bool writable = _page.Detail.CanWrite;
        await _page.RunLookupAsync(true, async () =>
        {
            var expected = vm.ModelItem;
            var selected = await DemoQueryUi.PickAsync(this, _session!.CreateRepository<Author>(), nameof(Author.au_id), d_au_id.Text);
            if (selected is null) return "Lookup canceled.";
            if (writable && expected is not null) vm.EditCurrent(expected, row => row.au_id = selected.au_id);
            return selected.au_fullname;
        });
    }
    private Task LookupDetailAsync() => _page!.RunLookupAsync(true, async () =>
    {
        var result = await _lookups!.AuthorAsync(d_au_id.Text);
        if (result.Item is not { } item) return "Detail lookup: " + result.Outcome;
        return item.au_fullname ?? "";
    });

    internal Task RunSmokeAsync() => _page!.SmokeAsync(
        async () => { m_title_id.Text = "F195A"; m_title.Text = "Master detail authors"; m_type.Text = "business"; m_pub_id.Text = "P001"; m_price.Text = "20"; m_pubdate.Text = new DateTime(2026, 4, 1).ToString(); await LookupMasterAsync(); },
        m => m.title_id == "F195A",
        async () => { d_au_id.Text = "100-10-0002"; d_au_ord.Text = "1"; d_royaltyper.Text = "90"; await LookupDetailAsync(); },
        d => d.title_id == _page.Master.Vm.ModelItem!.title_id,
        d => d.au_id == "100-10-0002" && d.royaltyper == 90,
        () => d_royaltyper.Text = "95",
        d => d.royaltyper == 95);

    private async void SmokeClick(object? sender, EventArgs e)
    {
        if (_page is null || _testing || !_page.Clean) return;
        _testing = true;
        smokeButton.Enabled = closeButton.Enabled = false;
        try { await RunSmokeAsync(); status.Text = "PASS Titles and Authors"; }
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
