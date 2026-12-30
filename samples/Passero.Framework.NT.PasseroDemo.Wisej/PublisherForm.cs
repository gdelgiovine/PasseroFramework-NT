using Wisej.Web;
using Passero.Framework.NT.PasseroDemo.Fixtures;

namespace Passero.Framework.NT.PasseroDemo.WisejHost;

public partial class PublisherForm : Form
{
    private DemoDatabase? _database;
    private PasseroSession? _session;
    private CrudPage<Publisher>? _page;
    private bool _initializing, _testing, _closing, _shuttingDown;

    public PublisherForm() => InitializeComponent();

    private void Configure(DemoDatabase db, DemoOrmMode engine, bool reader, bool smoke)
    {
        _database = db;
        _session = db.OpenSession(engine, reader);
        _page = new(this, new DemoEditors(_session), editSource, rowsSource, navigatorBar, grid, status, validation, reader);
        _page.TextField(pub_idBox, nameof(Publisher.pub_id));
        _page.TextField(pub_nameBox, nameof(Publisher.pub_name));
        _page.TextField(cityBox, nameof(Publisher.city));
        _page.TextField(stateBox, nameof(Publisher.state));
        _page.TextField(countryBox, nameof(Publisher.country));
        _page.TextField(phoneBox, nameof(Publisher.phone));
        _page.TextField(emailBox, nameof(Publisher.email));
        Text = "Publishers | " + engine + (reader ? " | Reader" : " | Editor");
        smokeButton.Visible = smoke;
        smokeButton.Enabled = false;
        FormClosing += Closing;
    }

    internal static async Task<PublisherForm> OpenAsync(DemoOrmMode engine, bool reader, bool smoke)
    {
        var db = await DemoDatabase.CreateAsync();
        PublisherForm? form = null;
        try
        {
            // Keep the form instance reachable even if runtime wiring fails.
            form = new PublisherForm();
            form.Configure(db, engine, reader, smoke);
            form._initializing = true;
            form.Show();
            await form._page!.LoadAsync();
            form._initializing = false;
            form.smokeButton.Enabled = true;
            form.status.Text = "Ready Publishers";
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

    private async void SmokeClick(object? sender, EventArgs e)
    {
        if (_page is null || _testing || !_page.Clean) return;
        _testing = true;
        smokeButton.Enabled = false;
        navigatorBar.Enabled = grid.Enabled = closeButton.Enabled = false;
        try
        {
            await _page.SmokeAsync(
                () => { pub_idBox.Text = "F194"; pub_nameBox.Text = "F19.2.4 Publisher"; phoneBox.Text = "555-0101"; emailBox.Text = "publisher@example.test"; },
                () => pub_idBox.Text == "" && pub_nameBox.Text == "",
                row => row.pub_id == "F194" && row.pub_name == "F19.2.4 Publisher" && row.phone == "555-0101" && row.email == "publisher@example.test",
                () => { pub_nameBox.Text = "F19.2.4 Updated Publisher"; },
                row => row.pub_id == "F194" && row.pub_name == "F19.2.4 Updated Publisher");
            status.Text = "PASS Publishers";
        }
        catch (Exception ex) { status.Text = "Error: " + ex.Message; Console.Error.WriteLine(ex); }
        finally { _testing = false; smokeButton.Enabled = true; navigatorBar.Enabled = grid.Enabled = closeButton.Enabled = true; Application.Update(this); }
    }

    private async void CloseClick(object? sender, EventArgs e) => await RequestCloseAsync(false);

    private async void Closing(object? sender, FormClosingEventArgs e)
    {
        if (_closing) return;
        e.Cancel = true;
        // A close initiated by the title bar must return from FormClosing before
        // issuing the second Close, even when database disposal completes synchronously.
        await RequestCloseAsync(true);
    }

    internal async Task RequestCloseAsync(bool defer)
    {
        if (_closing || _shuttingDown) return;
        if (_initializing || _testing || _page?.Clean == false)
        { status.Text = "Wait for completion or save/undo edits before closing."; return; }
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
        editSource.Dispose();
        rowsSource.Dispose();
        _closing = true;
    }
}
