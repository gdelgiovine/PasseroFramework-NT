#if WISEJ
using Wisej.Web;
using Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;
#endif

namespace Passero.Framework.NT.PasseroDemo;

// Only UI composition lives here. Scope and key guards remain in the portable coordinator.
internal sealed class LinkedPane<T> : IDisposable where T : class, new()
{
    private readonly DataNavigator _nav;
    private readonly BindingSource _source;
    private readonly DataGridView _grid;
    private readonly ValidationAdapter<T> _validation;
    private readonly CommittedRowsBinding<T> _rows;
    private readonly List<(TextBox Box, bool Fixed, string Member, Type Type)> _fields = [];
    private readonly Func<bool> _available;
    private bool _ready, _controlsDetached, _disposed;
    public ViewModel<T> Vm { get; }
    public DataNavigatorViewModel Entry { get; }
    public bool Active => _nav.ActiveViewModelIs(Vm);
    public bool Available => _available();
    public bool CanWrite { get; private set; }

    public LinkedPane(ViewModel<T> vm, DataNavigator nav, BindingSource source, BindingSource rows,
        DataGridView grid, Label errors, string name, Func<bool> available)
    {
        Vm = vm; _nav = nav; _source = source; _grid = grid; _available = available;
        _validation = new(vm);
        _validation.BindSummary(message => errors.Text = message);
        Entry = nav.AddValidatedViewModel(vm, source, _validation, name, name);
        _rows = new(vm, rows);
        grid.DataSource = rows;
        grid.CellDoubleClick += SelectRow;
        grid.Enter += Activate;
    }

    public void Bind(TextBox box, string member, bool fixedField = false)
    {
        var binding = new Binding("Text", _source, member, true,
            fixedField ? DataSourceUpdateMode.Never : DataSourceUpdateMode.OnPropertyChanged);
        binding.BindingComplete += (_, e) =>
        {
            if (!_ready || _disposed || !Active || !Available || Vm.IsBusy || !Vm.HasCurrent ||
                !Vm.CanAccess(Vm.AddNewState ? DataOperation.Insert : DataOperation.Update) ||
                e.BindingCompleteContext != BindingCompleteContext.DataSourceUpdate) return;
            _validation.SetConversionError(member, e.BindingCompleteState == BindingCompleteState.Success
                ? null : "Invalid value: " + member);
        };
        box.DataBindings.Add(binding);
        _fields.Add((box, fixedField, member, System.ComponentModel.TypeDescriptor.GetProperties(typeof(T))[member]!.PropertyType));
        box.TextChanged += Pending;
        box.Enter += Activate;
        box.ReadOnly = true;
    }

    private void Pending(object? sender, EventArgs e)
    {
        if (!_ready || _disposed || !CanWrite || !Active || _nav.IsBusy || sender is not TextBox box) return;
        var field = _fields.Single(f => ReferenceEquals(f.Box, box));
        if (field.Fixed) return;
        var valueType = Nullable.GetUnderlyingType(field.Type) ?? field.Type;
        if (valueType != typeof(string))
        {
            string? error = null;
            try
            {
                if (!(string.IsNullOrWhiteSpace(box.Text) && Nullable.GetUnderlyingType(field.Type) is not null))
                    _ = System.ComponentModel.TypeDescriptor.GetConverter(valueType).ConvertFromString(box.Text);
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException or NotSupportedException or OverflowException)
            { error = "Invalid value: " + field.Member; }
            _validation.SetConversionError(field.Member, error);
        }
        _nav.MarkEditorPending(Entry);
    }

    private void Activate(object? sender, EventArgs e)
    {
        if (_ready && !_disposed && Available && !_nav.IsBusy) _nav.SetActiveViewModel(Vm);
    }

    private async void SelectRow(object? sender, DataGridViewCellEventArgs e)
    {
        if (_ready && Available && e.RowIndex >= 0 && _nav.SetActiveViewModel(Vm))
            await _nav.SelectPositionAsync(Entry, e.RowIndex, _rows.Revision);
    }

    public async Task SelectResultAsync(T selected)
    {
        var fields = QbeQuery<T>.ForEntity().Fields;
        var positions = Vm.ModelItems.Select((row, i) => (row, i))
            .Where(item => fields.All(f => Equals(f.GetValue(item.row), f.GetValue(selected)))).Select(item => item.i).ToArray();
        if (positions.Length != 1) throw new InvalidOperationException("The selected record changed or is not in the loaded detail page. Refresh first.");
        await _nav.SelectPositionAsync(Entry, positions[0], _rows.Revision);
    }

    public void Update(bool enabled, bool reader)
    {
        if (_controlsDetached || _disposed) return;
        _ready = enabled;
        CanWrite = enabled && Available && Active && !reader && !_nav.IsBusy && Vm.HasCurrent
            && !Vm.RequiresReconciliation && Vm.CanAccess(Vm.AddNewState ? DataOperation.Insert : DataOperation.Update);
        _grid.Enabled = enabled && Available && !_nav.IsBusy;
        foreach (var (box, fixedField, _, _) in _fields)
        {
            box.Enabled = enabled && Available && Vm.HasCurrent;
            box.ReadOnly = fixedField || !CanWrite;
        }
    }

    // Detach native controls while the BindingSource still exposes its typed list.
    // The navigator owns the edit adapter and resets its source during Dispose.
    public void DetachControls()
    {
        if (_controlsDetached) return;
        _controlsDetached = true;
        _ready = false;
        CanWrite = false;
        foreach (var (box, _, _, _) in _fields)
        {
            box.TextChanged -= Pending; box.Enter -= Activate; box.DataBindings.Clear();
        }
        _grid.CellDoubleClick -= SelectRow; _grid.Enter -= Activate;
        _grid.DataSource = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        DetachControls();
        _disposed = true;
        _rows.Dispose(); _validation.Dispose();
    }
}

internal sealed class MasterDetailPage<TMaster, TDetail> : IDisposable
    where TMaster : class, new() where TDetail : class, new()
{
    private readonly LinkedEditor<TMaster, TDetail> _linked;
    private readonly DataNavigatorBar _toolbar;
    private readonly Control _detailGroup;
    private readonly Button _masterButton, _detailButton;
    private readonly Label _status;
    private readonly bool _reader;
    private bool _ready, _external, _disposed;
    public DataNavigator Nav => _toolbar.Navigator;
    public LinkedPane<TMaster> Master { get; }
    public LinkedPane<TDetail> Detail { get; }
    public bool IsReader => _reader;
    public bool Clean => !_external && !Nav.IsBusy && !_linked.Coordinator.IsRefreshing &&
        !Nav.HasPendingEditor && !Master.Vm.IsDirty && !Detail.Vm.IsDirty &&
        !Master.Vm.RequiresReconciliation && !Detail.Vm.RequiresReconciliation;

    public MasterDetailPage(Form owner, LinkedEditor<TMaster, TDetail> linked, DataNavigatorBar toolbar,
        BindingSource masterEdit, BindingSource masterRows, DataGridView masterGrid, Label masterErrors,
        BindingSource detailEdit, BindingSource detailRows, DataGridView detailGrid, Label detailErrors,
        Control detailGroup, Button masterButton, Button detailButton, Label status, bool reader)
    {
        _linked = linked; _toolbar = toolbar; _detailGroup = detailGroup;
        _masterButton = masterButton; _detailButton = detailButton; _status = status; _reader = reader;
        Master = new(linked.Master, Nav, masterEdit, masterRows, masterGrid, masterErrors, "Master", () => !_external);
        Detail = new(linked.Detail, Nav, detailEdit, detailRows, detailGrid, detailErrors, "Detail",
            () => !_external && linked.Coordinator.IsSynchronized);
        if (!Nav.SetActiveViewModel(Master.Vm)) throw new InvalidOperationException("Cannot activate master.");
        Nav.ConfigureAfterDispatch(AfterDispatchAsync);
        Nav.StateChanged += StateChanged;
        Nav.ActionFinished += Finished;
        Nav.Error += Failed;
        toolbar.ConfigureHostActions(find: () => OpenAuxiliary(owner, false), print: () => OpenAuxiliary(owner, true));
        masterButton.Click += ActivateMaster;
        detailButton.Click += ActivateDetail;
        Update();
    }

    private async void OpenAuxiliary(Form owner, bool report)
    {
        if (!_ready || !Clean) return;
        TDetail? selected = null;
        _external = true; Update();
        try
        {
            if (Master.Active)
            {
                using Form dialog = report ? DemoQueryUi.Report(Master.Vm, DemoQueryUi.Scope(Master.Vm.CurrentQuery))
                    : DemoQueryUi.Find(Master.Vm, () => !Nav.HasPendingEditor && !Detail.Vm.IsDirty);
                await DemoQueryUi.ShowAsync(owner, dialog);
                if (!_linked.Coordinator.IsSynchronized) await RefreshScopeAsync(default);
            }
            else if (_linked.Coordinator.IsSynchronized)
            {
                // A detail cannot be independently reloaded: keep the coordinator's parent criteria.
                var scope = DemoQueryUi.Scope(Detail.Vm.CurrentQuery);
                if (report)
                {
                    using var dialog = DemoQueryUi.Report(Detail.Vm, scope);
                    await DemoQueryUi.ShowAsync(owner, dialog);
                }
                else
                {
                    using var dialog = DemoQueryUi.Picker(Detail.Vm.Repository, scope);
                    await DemoQueryUi.ShowAsync(owner, dialog);
                    selected = dialog.AcceptedSelection?.SingleOrDefault();
                }
            }
        }
        catch (Exception ex) { _status.Text = "Error: " + ex.Message; }
        finally { _external = false; Update(); }
        if (selected is not null)
        {
            try { await Detail.SelectResultAsync(selected); }
            catch (Exception ex) { _status.Text = "Error: " + ex.Message; }
        }
    }

    private void ActivateMaster(object? sender, EventArgs e) => Activate(false);
    private void ActivateDetail(object? sender, EventArgs e) => Activate(true);
    public bool Activate(bool detail)
    {
        if (!_ready || _external || Nav.IsBusy || detail && !_linked.Coordinator.IsSynchronized) return false;
        bool ok = detail ? Nav.SetActiveViewModel(Detail.Vm) : Nav.SetActiveViewModel(Master.Vm);
        if (!ok) _status.Text = "Save or undo edits before switching.";
        Update();
        return ok;
    }

    private void Failed(object? sender, NavigatorErrorEventArgs e)
        => _status.Text = ExecutionResult.FromException("Navigator", e.Exception).ResultMessage;

    private void Finished(object? sender, NavigatorResult result)
    {
        var execution = result.ExecutionResult;
        if (execution.Failed || execution.Warning) _status.Text = execution.ResultMessage;
    }
    private void StateChanged(object? sender, EventArgs e) => Update();

    private void Update()
    {
        if (_disposed) return;
        bool scoped = _linked.Coordinator.IsSynchronized;
        bool enabled = _ready && !_external && !_linked.Coordinator.IsRefreshing;
        _toolbar.Enabled = enabled;
        _detailGroup.Visible = scoped;
        _masterButton.Enabled = enabled && !Nav.IsBusy && !Master.Active;
        _detailButton.Enabled = enabled && !Nav.IsBusy && scoped && !Detail.Active;
        Master.Update(enabled, _reader);
        Detail.Update(enabled, _reader);
    }

    private async Task RefreshScopeAsync(CancellationToken ct)
    {
        // Hide stale rows before any awaited I/O.
        Update();
        var outcome = await _linked.RefreshDetailAsync(ct);
        if (outcome != OperationOutcome.Succeeded && Master.Vm.HasCurrent)
            throw new InvalidOperationException("Could not load detail scope.", Detail.Vm.LastOperationError);
    }

    private async Task AfterDispatchAsync(DataNavigatorViewModel entry, NavigatorResult result, CancellationToken ct)
    {
        if (ReferenceEquals(entry, Master.Entry) && !Master.Vm.IsDirty && !Master.Vm.RequiresReconciliation
            && !Nav.HasPendingEditor && !_linked.Coordinator.IsSynchronized)
            await RefreshScopeAsync(ct);
    }

    public async Task LoadAsync()
    {
        var result = await Master.Vm.LoadWithResultAsync();
        result.ThrowIfFailed();
        if (result.Outcome != OperationOutcome.Succeeded)
            throw new InvalidOperationException(result.ResultMessage);
        await RefreshScopeAsync(default);
        _ready = true;
        Update();
    }

    // Lookup or atomic use cases execute on the owning UI context with navigation suspended.
    public async Task RunLookupAsync(bool detail, Func<Task<string>> lookup)
    {
        if (!Activate(detail) || Nav.IsBusy) return;
        try
        {
            Nav.FlushEditors();
            _external = true; Update();
            _status.Text = await lookup();
        }
        catch (Exception ex) { _status.Text = "Error: " + ex.Message; }
        finally { _external = false; Update(); }
    }

    public async Task<int> RunAtomicAsync(Func<Task<int>> commit, Func<TMaster, int> key)
    {
        if (_reader || !Clean || !_linked.Coordinator.IsSynchronized || !Detail.Vm.HasCurrent || !Activate(false))
            throw new InvalidOperationException("Select a clean master and detail in editor mode.");
        Nav.FlushEditors();
        if (!Clean) throw new InvalidOperationException("Save or undo edits first.");
        _external = true; Update();
        int committedId = 0;
        try
        {
            committedId = await commit();
            var loaded = await Master.Vm.LoadWithResultAsync();
            loaded.ThrowIfFailed();
            if (loaded.Outcome != OperationOutcome.Succeeded)
                throw new InvalidOperationException("Order committed; reload failed.", loaded.Exception);
            int position = Master.Vm.ModelItems.ToList().FindIndex(row => key(row) == committedId);
            if (position < 0) throw new InvalidOperationException("Order committed; generated ID not in loaded rows.");
            Master.Vm.MoveAt(position);
            await RefreshScopeAsync(default);
            _status.Text = "Committed order " + committedId;
            return committedId;
        }
        catch (Exception ex) when (committedId != 0)
        {
            throw new InvalidOperationException("Order " + committedId + " committed; refresh required. Do not retry.", ex);
        }
        finally { _external = false; Update(); }
    }

    public async Task SmokeAsync(Func<Task> fillMaster, Func<TMaster, bool> masterSaved,
        Func<Task> fillDetail, Func<TDetail, bool> inScope, Func<TDetail, bool> detailSaved,
        Action editDetail, Func<TDetail, bool> detailUpdated)
    {
        Check(Master.Active && Master.Vm.Count >= 2 && _linked.Coordinator.IsSynchronized, "initial master and scope");
        Check(Detail.Vm.ModelItems.All(inScope), "initial detail scope");
        await DemoQueryUi.SmokeAsync(Master.Vm);
        await RefreshScopeAsync(default);
        Check(_linked.Coordinator.IsSynchronized && Detail.Vm.ModelItems.All(inScope), "QBE master apply and refreshed detail scope");
        Check((await Nav.ExecuteWithResultAsync(NavigationAction.Next)).Outcome == OperationOutcome.Succeeded, "master next");
        Check(_linked.Coordinator.IsSynchronized && Detail.Vm.ModelItems.All(inScope), "next detail scope");
        if (_reader)
        {
            Check(!Nav.CanExecute(NavigationAction.New) && Activate(true) && !Nav.CanExecute(NavigationAction.Delete), "reader policies");
            Check(Activate(false), "reader return to master");
            return;
        }
        Check((await Nav.ExecuteWithResultAsync(NavigationAction.New)).Outcome == OperationOutcome.Succeeded, "master new");
        Check(!_linked.Coordinator.IsSynchronized && !Activate(true), "unsaved master has no detail scope");
        await fillMaster();
        Check((await Nav.ExecuteWithResultAsync(NavigationAction.Save)).Outcome == OperationOutcome.Committed
            && Master.Vm.ModelItem is { } m && masterSaved(m) && _linked.Coordinator.IsSynchronized, "master committed");
        Check(Detail.Vm.Count == 0 && Activate(true), "empty detail scope");
        Check((await Nav.ExecuteWithResultAsync(NavigationAction.New)).Outcome == OperationOutcome.Succeeded
            && Detail.Vm.ModelItem is { } d && inScope(d), "propagated detail key");
        await fillDetail();
        Check(!Activate(false), "dirty detail blocks master activation");
        Check((await Nav.ExecuteWithResultAsync(NavigationAction.Save)).Outcome == OperationOutcome.Committed
            && Detail.Vm.ModelItem is { } saved && detailSaved(saved), "detail insert");
        editDetail();
        Check((await Nav.ExecuteWithResultAsync(NavigationAction.Undo)).Outcome == OperationOutcome.Succeeded
            && Detail.Vm.ModelItem is { } restored && detailSaved(restored), "detail undo");
        editDetail();
        Check((await Nav.ExecuteWithResultAsync(NavigationAction.Save)).Outcome == OperationOutcome.Committed, "detail update");
        Check((await Nav.ExecuteWithResultAsync(NavigationAction.Refresh)).Outcome == OperationOutcome.Succeeded
            && Detail.Vm.ModelItems.Any(detailUpdated), "detail reload");
        Check((await Nav.ExecuteWithResultAsync(NavigationAction.Delete)).Outcome == OperationOutcome.Committed
            && Detail.Vm.Count == 0 && Activate(false), "detail delete and master activation");
        Check((await Nav.ExecuteWithResultAsync(NavigationAction.Delete)).Outcome == OperationOutcome.Committed
            && Master.Vm.ModelItems.All(row => !masterSaved(row)), "master delete");
    }

    private static void Check(bool success, string step)
    {
        if (!success) throw new InvalidOperationException(typeof(TMaster).Name + "/" + typeof(TDetail).Name + ": " + step);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Nav.ConfigureAfterDispatch(null);
        Nav.StateChanged -= StateChanged; Nav.ActionFinished -= Finished; Nav.Error -= Failed;
        _masterButton.Click -= ActivateMaster; _detailButton.Click -= ActivateDetail;
        // Both panes must be unbound before either navigator-owned adapter resets its source.
        Detail.DetachControls(); Master.DetachControls();
        Nav.Dispose();
        Detail.Dispose(); Master.Dispose();
        _linked.Dispose();
    }
}
