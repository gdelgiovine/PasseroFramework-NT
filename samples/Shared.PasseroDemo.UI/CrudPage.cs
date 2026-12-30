#if WISEJ
using Wisej.Web;
using Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;
#endif

namespace Passero.Framework.NT.PasseroDemo;

/// <summary>Runtime-only wiring for designer-owned controls; the form owns sources, toolbar and session.</summary>
internal sealed class CrudPage<T> : IDisposable where T : class, new()
{
    private readonly DataNavigatorViewModel _entry;
    private readonly BindingSource _editSource;
    private readonly CommittedRowsBinding<T> _rows;
    private readonly ValidationAdapter<T> _validation;
    private readonly DataGridView _grid;
    private readonly Label _status;
    private readonly bool _reader;
    private readonly List<Control> _fields = [];
    private bool _ready, _disposed, _smoking, _auxiliary;
    public ViewModel<T> Vm { get; }
    public DataNavigator Nav { get; }
    public bool Clean => !_auxiliary && !Nav.IsBusy && !Nav.IsDirty && !Nav.HasPendingEditor && !Nav.RequiresReconciliation;

    public CrudPage(Form owner, DemoEditors editors, BindingSource editSource, BindingSource committedSource,
        DataNavigatorBar toolbar, DataGridView grid, Label status, Label validation, bool reader)
    {
        Vm = editors.Create<T>();
        _editSource = editSource; _grid = grid; _status = status; _reader = reader;
        Nav = toolbar.Navigator;
        _validation = new(Vm);
        _validation.BindSummary(message => validation.Text = message);
        _entry = Nav.AddValidatedViewModel(Vm, editSource, _validation, typeof(T).Name, "editor");
        if (!Nav.SetActiveViewModel(Vm)) throw new InvalidOperationException("Cannot activate editor.");
        _rows = new(Vm, committedSource);
        grid.DataSource = committedSource;
        grid.CellDoubleClick += SelectRow;
        Nav.StateChanged += UpdateFields;
        Nav.Error += Failed;
        toolbar.ConfigureHostActions(find: () => OpenAuxiliary(owner, false), print: () => OpenAuxiliary(owner, true));
    }

    private async void OpenAuxiliary(Form owner, bool report)
    {
        if (!_ready || !Clean || _smoking) return;
        _auxiliary = true;
        try
        {
            using Form dialog = report ? DemoQueryUi.Report(Vm, DemoQueryUi.Scope(Vm.CurrentQuery))
                : DemoQueryUi.Find(Vm, () => !Nav.HasPendingEditor);
            await DemoQueryUi.ShowAsync(owner, dialog);
        }
        catch (Exception ex) { _status.Text = "Error: " + ex.Message; }
        finally { _auxiliary = false; }
    }

    public void TextField(TextBox control, string member)
    {
        Bind(control, "Text", member);
        control.TextChanged += Pending;
    }

    public void CheckField(CheckBox control, string member)
    {
        Bind(control, "Checked", member);
        control.CheckedChanged += Pending;
    }

    private void Bind(Control control, string property, string member)
    {
        control.DataBindings.Add(property, _editSource, member, true, DataSourceUpdateMode.OnPropertyChanged);
        _fields.Add(control);
        control.Enabled = false;
    }

    private void Pending(object? sender, EventArgs e)
    {
        if (_ready && !_disposed && !_reader && !Nav.IsBusy && Vm.HasCurrent)
            Nav.MarkEditorPending(_entry);
    }

    private void UpdateFields(object? sender, EventArgs e)
    {
        var writable = _ready && !_reader && !Nav.IsBusy && Vm.HasCurrent && !Vm.RequiresReconciliation
            && Vm.CanAccess(Vm.AddNewState ? DataOperation.Insert : DataOperation.Update);
        foreach (var field in _fields)
        {
            // Readers may inspect and copy text but cannot modify the underlying buffer.
            if (field is TextBox box) { box.Enabled = _ready && Vm.HasCurrent; box.ReadOnly = !writable; }
            else field.Enabled = writable;
        }
    }

    private async void SelectRow(object? sender, DataGridViewCellEventArgs e)
    {
        if (_ready && e.RowIndex >= 0)
            await Nav.SelectPositionAsync(_entry, e.RowIndex, _rows.Revision);
    }

    private void Failed(object? sender, NavigatorErrorEventArgs e)
    {
        if (!_smoking) _status.Text = "Error: " + e.Exception.Message;
    }

    public async Task LoadAsync()
    {
        await Vm.LoadAsync();
        if (Vm.LastOutcome != OperationOutcome.Succeeded)
            throw new InvalidOperationException("Load failed.", Vm.LastOperationError);
        _ready = true;
        UpdateFields(this, EventArgs.Empty);
    }

    public async Task SmokeAsync(Action fill, Func<bool> blank, Func<T, bool> matches, Action update,
        Func<T, bool> updated)
    {
        _smoking = true;
        try { await SmokeCoreAsync(fill, blank, matches, update, updated); }
        finally { _smoking = false; }
    }

    private async Task SmokeCoreAsync(Action fill, Func<bool> blank, Func<T, bool> matches, Action update,
        Func<T, bool> updated)
    {
        Require(Vm.Count > 0, "seed rows");
        await DemoQueryUi.SmokeAsync(Vm);
        if (_reader)
        {
            Require(!Nav.CanExecute(NavigationAction.New) && !Nav.CanExecute(NavigationAction.Delete)
                && !Nav.CanExecute(NavigationAction.Save), "reader commands");
            Require((await Nav.ExecuteWithResultAsync(NavigationAction.New)).Disposition == NavigatorDisposition.Unavailable,
                "reader rejected New");
            return;
        }
        var count = Vm.Count;
        Require((await Nav.ExecuteWithResultAsync(NavigationAction.New)).Outcome == OperationOutcome.Succeeded
            && Vm.AddNewState && blank(), "blank New buffer");
        Require(_rows.Revision == Vm.RowsRevision && Vm.Count == count, "committed grid unchanged");
        // New without required fields must not commit.
        await Nav.ExecuteWithResultAsync(NavigationAction.Save);
        Require(Vm.Count == count && Vm.AddNewState, "validation");
        fill();
        Require((await Nav.ExecuteWithResultAsync(NavigationAction.Save)).Outcome == OperationOutcome.Committed,
            "insert from controls");
        await Nav.ExecuteWithResultAsync(NavigationAction.Refresh);
        var position = Vm.ModelItems.ToList().FindIndex(row => matches(row));
        Require(Vm.Count == count + 1 && position >= 0, "persisted insert");
        await Nav.SelectPositionAsync(_entry, position, _rows.Revision);
        update();
        Require(((await Nav.ExecuteWithResultAsync(NavigationAction.Undo)).Outcome is OperationOutcome.Succeeded or OperationOutcome.NoOp)
            && Vm.ModelItem is not null && matches(Vm.ModelItem), "undo");
        update();
        Require((await Nav.ExecuteWithResultAsync(NavigationAction.Save)).Outcome == OperationOutcome.Committed, "update");
        await Nav.ExecuteWithResultAsync(NavigationAction.Refresh);
        position = Vm.ModelItems.ToList().FindIndex(row => updated(row));
        Require(position >= 0, "persisted update");
        await Nav.SelectPositionAsync(_entry, position, _rows.Revision);
        Require((await Nav.ExecuteWithResultAsync(NavigationAction.Delete)).Outcome == OperationOutcome.Committed, "delete");
        await Nav.ExecuteWithResultAsync(NavigationAction.Refresh);
        Require(Vm.Count == count && !Vm.ModelItems.Any(updated), "persisted delete");
    }

    private static void Require(bool ok, string step)
    {
        if (!ok) throw new InvalidOperationException(typeof(T).Name + ": " + step);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var field in _fields)
        {
            if (field is TextBox box) box.TextChanged -= Pending;
            if (field is CheckBox check) check.CheckedChanged -= Pending;
            field.DataBindings.Clear();
        }
        _grid.CellDoubleClick -= SelectRow;
        Nav.StateChanged -= UpdateFields;
        Nav.Error -= Failed;
        Nav.Dispose();
        _grid.DataSource = null;
        _rows.Dispose();
        _validation.Dispose();
    }
}
