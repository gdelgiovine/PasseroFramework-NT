using Wisej.Web;
using Passero.Framework.NT.PasseroDemo.Fixtures;

namespace Passero.Framework.NT.PasseroDemo.WisejHost;

public partial class AuthorForm : Form
{
    private DemoDatabase? _database;
    private PasseroSession? _session;
    private CrudPage<Author>? _page;
    private bool _initializing, _testing, _closing, _shuttingDown;

    public AuthorForm() => InitializeComponent();

    private void Configure(DemoDatabase db, DemoOrmMode engine, bool reader, bool smoke)
    {
        _database = db;
        _session = db.OpenSession(engine, reader);
        _page = new(this, new DemoEditors(_session), editSource, rowsSource, navigatorBar, grid, status, validation, reader);
        _page.TextField(au_idBox, nameof(Author.au_id));
        _page.TextField(au_lnameBox, nameof(Author.au_lname));
        _page.TextField(au_fnameBox, nameof(Author.au_fname));
        _page.TextField(phoneBox, nameof(Author.phone));
        _page.TextField(addressBox, nameof(Author.address));
        _page.TextField(cityBox, nameof(Author.city));
        _page.TextField(stateBox, nameof(Author.state));
        _page.TextField(zipBox, nameof(Author.zip));
        _page.TextField(emailBox, nameof(Author.email));
        _page.CheckField(contractBox, nameof(Author.contract));
        Text = "Authors | " + engine + (reader ? " | Reader" : " | Editor");
        smokeButton.Visible = smoke;
        smokeButton.Enabled = false;
        FormClosing += Closing;
    }

    internal static async Task<AuthorForm> OpenAsync(DemoOrmMode engine, bool reader, bool smoke)
    {
        var db = await DemoDatabase.CreateAsync();
        AuthorForm? form = null;
        try
        {
            // Keep the form instance reachable even if runtime wiring fails.
            form = new AuthorForm();
            form.Configure(db, engine, reader, smoke);
            form._initializing = true;
            form.Show();
            await form._page!.LoadAsync();
            form._initializing = false;
            form.smokeButton.Enabled = true;
            form.status.Text = "Ready Authors";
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
                () => { au_idBox.Text = "999-99-1940"; au_fnameBox.Text = "Demo"; au_lnameBox.Text = "Author"; phoneBox.Text = "555-010-0194"; emailBox.Text = "author@example.test"; contractBox.Checked = true; },
                () => au_idBox.Text == "" && au_lnameBox.Text == "" && !contractBox.Checked,
                row => row.au_id == "999-99-1940" && row.au_fname == "Demo" && row.au_lname == "Author" && row.phone == "555-010-0194" && row.email == "author@example.test" && row.contract,
                () => { au_lnameBox.Text = "Updated Author"; contractBox.Checked = false; },
                row => row.au_id == "999-99-1940" && row.au_lname == "Updated Author" && !row.contract);
            status.Text = "PASS Authors";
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
