using Passero.Framework.NT.PasseroDemo.Fixtures;
using Wisej.Web;

namespace Passero.Framework.NT.PasseroDemo.WisejHost;

public partial class LauncherForm : Form
{
    private DemoOrmMode _engine;
    private bool _reader, _smoke, _opening;
    private Form? _child;

    public LauncherForm() => InitializeComponent();

    public LauncherForm(DemoOrmMode engine, bool reader, bool smoke) : this()
    {
        _engine = engine; _reader = reader; _smoke = smoke;
        Text = "PasseroDemo | " + engine + (reader ? " | Reader" : " | Editor");
        FormClosing += (_, e) => { if (_opening || _child is not null) e.Cancel = true; };
    }

    private async void PublishersClick(object? sender, EventArgs e)
        => await OpenAsync(() => PublisherForm.OpenAsync(_engine, _reader, _smoke));

    private async void AuthorsClick(object? sender, EventArgs e)
        => await OpenAsync(() => AuthorForm.OpenAsync(_engine, _reader, _smoke));

    private async void TitleAuthorsFormClick(object? sender, EventArgs e)
        => await OpenAsync(() => TitleAuthorsForm.OpenAsync(_engine, _reader, _smoke));

    private async void RoyaltyFormClick(object? sender, EventArgs e)
        => await OpenAsync(() => RoyaltyForm.OpenAsync(_engine, _reader, _smoke));

    private async void SalesFormClick(object? sender, EventArgs e)
        => await OpenAsync(() => SalesForm.OpenAsync(_engine, _reader, _smoke));

    private async Task OpenAsync<TForm>(Func<Task<TForm>> open) where TForm : Form
    {
        if (_opening || _child is not null) return;
        _opening = true;
        status.Text = "";
        SetButtons(false);
        try
        {
            _child = await open();
            _child.FormClosed += (_, _) => { _child = null; SetButtons(true); Application.Update(this); };
        }
        catch (Exception ex) { status.Text = "Error: " + ex.Message; Console.Error.WriteLine(ex); SetButtons(true); }
        finally { _opening = false; Application.Update(this); }
    }

    private void SetButtons(bool enabled) => publishersButton.Enabled = authorsButton.Enabled = TitleAuthorsFormButton.Enabled = RoyaltyFormButton.Enabled = SalesFormButton.Enabled = enabled;
}
