using System.Windows.Forms;
using Passero.Framework.NT;
using Passero.Framework.NT.WinFormsNT;

namespace Passero.BrowserSmoke;

public partial class BrowserForm : Form
{
    private ViewModel<BrowserRow>? vm;
    private DirectBindingAdapter<BrowserRow>? binding;
    private DataNavigator<BrowserRow>? navigator;
    private BrowserRepository? repository;

    public BrowserForm()
    {
        InitializeComponent();
        Shown += OnShown;
        runButton.Click += OnRun;
        FormClosed += OnClosed;
    }

    private async void OnClosed(object? sender, FormClosedEventArgs e)
    {
        try
        {
            navigator?.Dispose();
            binding?.Dispose();
            if (vm is not null) await vm.DisposeAsync();
        }
        catch (Exception ex) { Console.WriteLine("FAIL F21.2 WinForms browser cleanup: " + ex); }
    }

    private async void OnShown(object? sender, EventArgs e)
    {
        try
        {
            var metadata = EntityRuntime<BrowserRow>.GetGenerated();
            repository = new BrowserRepository();
            vm = new ViewModel<BrowserRow>(repository, metadata);
            binding = new DirectBindingAdapter<BrowserRow>(vm);
            binding.Bind(row => row.Name, value => nameBox.Text = value,
                () => nameBox.Text, (row, value) => row.Name = value, "");
            navigator = new DataNavigator<BrowserRow>(vm, binding.ReadControls, binding.WriteControls);
            await vm.LoadAsync();
            Check(vm.Count == 1 && nameBox.Text == "seed", "initial binding");
            runButton.Enabled = true;
            statusLabel.Text = "Ready";
            Console.WriteLine("READY F21.2 WinForms browser");
        }
        catch (Exception ex) { Fail(ex); }
    }

    private async void OnRun(object? sender, EventArgs e)
    {
        runButton.Enabled = false;
        try
        {
            var editor = vm ?? throw new InvalidOperationException();
            var nav = navigator ?? throw new InvalidOperationException();
            var repo = repository ?? throw new InvalidOperationException();
            await Execute(nav, NavigationAction.New);
            Check(editor.AddNewState && nameBox.Text == "", "new buffer");
            editor.ModelItem!.Id = 2;
            nameBox.Text = "browser";
            nav.MarkEditorPending();
            await Execute(nav, NavigationAction.Save);
            Check(editor.Count == 2 && !editor.IsDirty && editor.ModelItemShadow!.Name == "browser", "save");
            nameBox.Text = "discard";
            nav.MarkEditorPending();
            await Execute(nav, NavigationAction.Undo);
            Check(nameBox.Text == "browser" && !editor.IsDirty, "undo");
            var definition = QbeQuery<BrowserRow>.ForEntity(EntityRuntime<BrowserRow>.GetGenerated());
            var session = new QbeSession<BrowserRow>(definition, repo, editor);
            var query = definition.Build([new QbeInput(nameof(BrowserRow.Name), FilterOperator.Equal, "browser")]);
            var rows = await session.PreviewAsync(query);
            Check(rows.Count == 1 && rows[0].Id == 2 && editor.Count == 2, "QBE preview");
            await session.ApplyAsync(query);
            Check(editor.Count == 1 && nameBox.Text == "browser", "QBE apply");
            await Execute(nav, NavigationAction.Delete);
            Check(editor.Count == 0 && nameBox.Text == "", "delete");
            Check((await repo.QueryAsync(new QuerySpec())).Single().Id == 1, "persisted rows");
            statusLabel.Text = "Passed";
            Console.WriteLine("PASS F21.2 WinForms browser");
        }
        catch (Exception ex) { Fail(ex); }
    }

    private static async Task Execute(DataNavigator<BrowserRow> nav, NavigationAction action)
    {
        var result = await nav.ExecuteWithResultAsync(action);
        if (result.Error is not null) throw result.Error;
        Check(result.Disposition is NavigatorDisposition.Executed or NavigatorDisposition.EditorDiscarded,
            action.ToString());
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private void Fail(Exception ex)
    {
        statusLabel.Text = "Failed";
        Console.WriteLine("FAIL F21.2 WinForms browser: " + ex);
    }
}
