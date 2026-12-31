using System.ComponentModel;
using System.Runtime.ExceptionServices;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Single-ViewModel command controller for designer buttons or custom UI.
/// Use on the VM's owning context; the VM, controls and sources remain caller-owned.</summary>
public sealed class DataNavigator<T> : System.ComponentModel.Component, INavigatorController where T : class, new()
{
    private readonly ViewModel<T> _vm;
    private readonly Action _flushEditors;
    private readonly Action _discardEditors;
    private readonly BindingAdapter<T>? _binding;
    private readonly List<(Button Button, EventHandler Handler, IDisposable State)> _buttons = [];
    private readonly List<StateRegistration> _states = [];
    private T? _bound;
    private ValidationAdapter<T>? _validation;
    private bool _editorPending;
    private bool _running, _flushing, _canceling, _refreshing, _disposed, _notifying;
    public event EventHandler<NavigatorErrorEventArgs>? Error;
    public event EventHandler? StateChanged;
    public event EventHandler<NavigatorResult>? ActionFinished;
    public NavigatorResult? LastResult { get; private set; }
    public ExecutionResult? LastExecutionResult => LastResult?.ExecutionResult;
    public Exception? LastObserverError { get; private set; }
    public bool HasPendingEditor { get => _editorPending || _validation?.HasConversionErrors == true; private set => _editorPending = value; }
    public bool IsBusy => _running || _flushing || _vm.IsBusy;
    public int Position => _vm.Position;
    public int Count => _vm.Count;
    public ViewModelState State => _vm.State;
    public bool IsDirty => _vm.IsDirty;
    public bool HasErrors => _vm.HasErrors || _validation?.HasConversionErrors == true;
    public bool RequiresReconciliation => _vm.RequiresReconciliation;

    public DataNavigator(ViewModel<T> vm, BindingSource source)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _binding = new(vm, source);
        _flushEditors = _binding.EndEdit;
        _discardEditors = () => source.ResetBindings(false);
        Subscribe();
    }

    /// <summary>Use F09 DirectBindingAdapter.ReadControls/WriteControls or custom editor callbacks.</summary>
    public DataNavigator(ViewModel<T> vm, Action flushEditors, Action discardEditors)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _flushEditors = flushEditors ?? throw new ArgumentNullException(nameof(flushEditors));
        _discardEditors = discardEditors ?? throw new ArgumentNullException(nameof(discardEditors));
        ObjectDisposedException.ThrowIf(vm.IsDisposed, vm);
        Subscribe();
    }

    /// <summary>Attach one caller-owned F15 adapter for this ViewModel.</summary>
    public void AttachValidation(ValidationAdapter<T> validation)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(validation);
        if (_running || _flushing || _notifying || _refreshing || _validation is not null)
            throw new InvalidOperationException("Validation cannot be attached in the current navigator state.");
        validation.CheckOwner(_vm);
        _validation = validation;
        validation.Changed += ValidationChanged;
        ValidationChanged(validation, EventArgs.Empty);
    }

    private void ValidationChanged(object? sender, EventArgs e)
    {
        if (_validation?.HasConversionErrors == true) HasPendingEditor = true;
        RefreshState();
    }

    private void Subscribe()
    {
        _bound = _vm.ModelItem;
        _vm.CommandsChanged += CommandsChanged;
        _vm.PropertyChanged += ModelChanged;
    }

    private void EnsureActive() => ObjectDisposedException.ThrowIf(_disposed, this);
    private void CommandsChanged(object? sender, EventArgs e) => RefreshState();
    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel<T>.ModelItem) && !ReferenceEquals(_bound, _vm.ModelItem))
        {
            _bound = _vm.ModelItem;
            HasPendingEditor = false;
        }
        // Reconciliation can change on failure; current state is published by CommandsChanged.
        if (e.PropertyName == nameof(ViewModel<T>.RequiresReconciliation)) RefreshState();
    }

    private bool CanWriteCurrent() => _vm.HasCurrent && !_vm.IsReadOnlyQuery &&
        !_vm.RequiresReconciliation && _vm.CanAccess(_vm.AddNewState ? DataOperation.Insert : DataOperation.Update);

    private static ViewModelCommand Map(NavigationAction action) => action switch
    {
        NavigationAction.First => ViewModelCommand.First,
        NavigationAction.Previous => ViewModelCommand.Previous,
        NavigationAction.Next => ViewModelCommand.Next,
        NavigationAction.Last => ViewModelCommand.Last,
        NavigationAction.New => ViewModelCommand.AddNew,
        NavigationAction.Save => ViewModelCommand.Save,
        NavigationAction.Delete => ViewModelCommand.Delete,
        NavigationAction.Undo => ViewModelCommand.Undo,
        NavigationAction.Refresh => ViewModelCommand.Reload,
        NavigationAction.Edit => ViewModelCommand.Edit,
        NavigationAction.CancelOperation => ViewModelCommand.CancelOperation,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    private bool Evaluate(NavigationAction action, bool ignoreRunning = false)
    {
        if (_disposed || _vm.IsDisposed) return false;
        if (action == NavigationAction.CancelOperation)
            return !_canceling && _vm.CanExecute(ViewModelCommand.CancelOperation);
        if ((!ignoreRunning && (_running || _flushing)) || _vm.IsBusy) return false;
        if (action == NavigationAction.Reconcile)
            return _vm.RequiresReconciliation && _vm.CanAccess(_vm.IsReadOnlyQuery ? DataOperation.SqlRead : DataOperation.Read);
        if (_vm.RequiresReconciliation) return false;
        if (HasPendingEditor)
        {
            // Deferred or invalid UI input has not reached the POCO. Save may flush
            // and revalidate it; Undo can discard it even if the VM itself is clean.
            if (action == NavigationAction.Undo) return true;
            if (action == NavigationAction.Save) return CanWriteCurrent();
            if (!_vm.IsCollectionEditing || _validation?.HasConversionErrors == true) return false;
            // In collection mode navigation stages edits instead of discarding them.
            // Dispatch still flushes and checks conversion errors before moving.
            if (action == NavigationAction.SelectPosition) return _vm.Count > 0;
            return action != NavigationAction.Refresh && _vm.CanExecute(Map(action));
        }
        if (action == NavigationAction.SelectPosition) return _vm.Count > 0 && (_vm.IsCollectionEditing || !_vm.IsDirty);
        return _vm.CanExecute(Map(action));
    }

    public bool CanExecute(NavigationAction action)
    {
        try { return Evaluate(action); }
        catch (Exception ex) { LastObserverError = ex; return false; } // presentation fails closed
    }

    /// <summary>Host calls this on deferred editor input (not on programmatic model-to-control updates).</summary>
    public void MarkEditorPending()
    {
        EnsureActive();
        if (_refreshing || _notifying || IsBusy || _vm.IsDisposed || !CanWriteCurrent()) return;
        HasPendingEditor = true;
        RefreshState();
    }

    /// <summary>Flush control values and notify the VM, useful on editor change or validation.
    /// On conversion failure the pending flag remains set so Undo is still available.</summary>
    public void FlushEditors()
    {
        EnsureActive();
        if (_refreshing || _notifying || IsBusy || _vm.IsDisposed)
            throw new InvalidOperationException("The navigator is unavailable.");
        try { FlushCore(); }
        finally { RefreshState(); }
    }

    private void FlushCore()
    {
        if (!CanWriteCurrent())
        {
            if (HasPendingEditor) throw new InvalidOperationException("There is no writable edit buffer.");
            return;
        }
        HasPendingEditor = true;
        _flushing = true;
        try { _flushEditors(); _validation?.EnsureNoConversionErrors(); HasPendingEditor = false; }
        finally { _flushing = false; }
    }

    public void Connect(Button button, NavigationAction action)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(button);
        if (action == NavigationAction.SelectPosition) throw new ArgumentException("Use SelectPositionAsync with a displayed revision.", nameof(action));
        if (_buttons.Any(h => ReferenceEquals(h.Button, button))) throw new InvalidOperationException("Button already connected.");
        EventHandler handler = async (_, _) => { await ExecuteWithResultAsync(action); };
        var registration = BindState(action, enabled => button.Enabled = enabled);
        button.Click += handler;
        _buttons.Add((button, handler, registration));
    }

    public bool Disconnect(Button button)
    {
        EnsureActive();
        var index = _buttons.FindIndex(h => ReferenceEquals(h.Button, button));
        if (index < 0) return false;
        var entry = _buttons[index];
        _buttons.RemoveAt(index);
        entry.Button.Click -= entry.Handler;
        entry.State.Dispose();
        return true;
    }

    /// <summary>Bind command availability without requiring a Button (menus, toolbar items, custom controls).</summary>
    public IDisposable BindState(NavigationAction action, Action<bool> setEnabled)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(setEnabled);
        if (!Enum.IsDefined(action)) throw new ArgumentOutOfRangeException(nameof(action));
        var entry = new StateRegistration(this, action, setEnabled);
        _states.Add(entry);
        RefreshState();
        return entry;
    }

    public void RefreshState()
    {
        if (_disposed || _refreshing) return;
        _refreshing = true;
        try
        {
            foreach (var registration in _states.ToArray())
                if (registration.Active) Observe(() => registration.SetEnabled(CanExecute(registration.Action)));
            Publish(StateChanged, h => h(this, EventArgs.Empty));
        }
        finally { _refreshing = false; }
    }

    /// <summary>Legacy API: report errors through Error; if no subscriber, propagate the exception.</summary>
    public async Task ExecuteAsync(NavigationAction action)
    {
        var result = await ExecuteWithResultAsync(action);
        if (result.Error is { } error && Error is null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    /// <summary>Non-throwing command result for UI dispatch. Rejected actions do not run a VM transition.</summary>
    public Task<NavigatorResult> ExecuteWithResultAsync(NavigationAction action, CancellationToken ct = default)
        => DispatchAsync(action, null, null, ct);

    /// <summary>Explicit grid selection in the committed ViewModel order (no local sort/filter).</summary>
    public Task<NavigatorResult> SelectPositionAsync(int position, long revision, CancellationToken ct = default)
        => DispatchAsync(NavigationAction.SelectPosition, position, revision, ct);

    public async Task<ExecutionResult> ExecuteWithExecutionResultAsync(NavigationAction action, CancellationToken ct = default) =>
        (await ExecuteWithResultAsync(action, ct)).ExecutionResult;

    public async Task<ExecutionResult> SelectPositionWithExecutionResultAsync(int position, long revision, CancellationToken ct = default) =>
        (await SelectPositionAsync(position, revision, ct)).ExecutionResult;

    private async Task<NavigatorResult> DispatchAsync(NavigationAction action, int? position, long? revision, CancellationToken ct)
    {
        // Observers cannot recursively initiate transitions. Cancellation is a separate
        // user action and may execute while the main asynchronous command is running.
        if (_disposed || _refreshing || _notifying || (action != NavigationAction.CancelOperation && IsBusy))
            return new(action, NavigatorDisposition.Unavailable, OperationOutcome.None);
        if (action == NavigationAction.CancelOperation)
        {
            if (_canceling) return new(action, NavigatorDisposition.Unavailable, OperationOutcome.None);
            NavigatorResult cancelResult;
            _canceling = true;
            try
            {
                ct.ThrowIfCancellationRequested();
                if (!_vm.CanExecute(ViewModelCommand.CancelOperation))
                    cancelResult = new(action, NavigatorDisposition.Unavailable, OperationOutcome.None);
                else
                {
                    _vm.CancelOperation();
                    cancelResult = new(action, NavigatorDisposition.CancellationRequested, OperationOutcome.None);
                }
            }
            catch (Exception ex) { cancelResult = Failure(action, ex, null); }
            finally { _canceling = false; RefreshState(); }
            return Finish(cancelResult);
        }

        _running = true;
        NavigatorResult result;
        TransitionFinishedEventArgs? transition = null;
        void ObserveTransition(object? sender, TransitionFinishedEventArgs args) => transition = args;
        try
        {
            RefreshState();
            ct.ThrowIfCancellationRequested();
            // Dirty/validation/permission constraints are checked after editor flush,
            // not inferred from a button's possibly stale Enabled property.
            if (!Enum.IsDefined(action)) throw new ArgumentOutOfRangeException(nameof(action));
            if (action == NavigationAction.SelectPosition)
            {
                if (position is null || revision != _vm.RowsRevision)
                    throw new InvalidOperationException("The displayed row revision is stale or missing.");
                ArgumentOutOfRangeException.ThrowIfNegative(position.Value);
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position.Value, _vm.Count);
            }
            if (_vm.IsDisposed || (_vm.RequiresReconciliation && action != NavigationAction.Reconcile))
                result = new(action, NavigatorDisposition.Unavailable, OperationOutcome.None);
            else
            {
                if (action is not (NavigationAction.Undo or NavigationAction.Reconcile)) FlushCore();
                if (!Evaluate(action, ignoreRunning: true))
                    result = new(action, NavigatorDisposition.Unavailable, OperationOutcome.None);
                else if (action == NavigationAction.Undo && !_vm.CanExecute(ViewModelCommand.Undo))
                {
                    // Clean VM with unflushed editor text: no fake persistence/lifecycle event.
                    _discardEditors();
                    _validation?.ClearConversionErrors();
                    HasPendingEditor = false;
                    result = new(action, NavigatorDisposition.EditorDiscarded, OperationOutcome.NoOp);
                }
                else
                {
                    _vm.TransitionFinished += ObserveTransition;
                    if (action == NavigationAction.Reconcile) await _vm.ReconcileAsync(ct);
                    else if (action == NavigationAction.SelectPosition)
                    {
                        if (revision != _vm.RowsRevision) throw new InvalidOperationException("The displayed row revision is stale.");
                        if (position != _vm.Position) _vm.MoveAt(position!.Value);
                    }
                    else await _vm.ExecuteAsync(Map(action), ct);
                    var outcome = transition?.Outcome ?? OperationOutcome.NoOp;
                    if ((action is NavigationAction.Undo or NavigationAction.Reconcile) &&
                        outcome == OperationOutcome.Succeeded) HasPendingEditor = false;
                    result = new(action, NavigatorDisposition.Executed, outcome) { UnifiedResult = transition?.ExecutionResult };
                }
            }
        }
        catch (Exception ex) { result = Failure(action, ex, transition); }
        finally
        {
            _vm.TransitionFinished -= ObserveTransition;
            _running = false;
            RefreshState();
        }
        return Finish(result);
    }

    private static NavigatorResult Failure(NavigationAction action, Exception ex, TransitionFinishedEventArgs? transition)
        => new(action, NavigatorDisposition.Failed,
            transition?.Outcome ?? (ex is OperationCanceledException ? OperationOutcome.Canceled : OperationOutcome.Failed), ex)
        { UnifiedResult = transition?.ExecutionResult };

    private NavigatorResult Finish(NavigatorResult result)
    {
        LastResult = result;
        if (_disposed) return result;
        if (result.Error is { } ex && result.Outcome != OperationOutcome.Canceled)
            Publish(Error, h => h(this, new(ex)));
        Publish(ActionFinished, h => h(this, result));
        return result;
    }

    private void Observe(Action callback)
    {
        try { callback(); }
        catch (Exception ex) { LastObserverError = ex; }
    }

    private void Publish<THandler>(THandler? handlers, Action<THandler> invoke) where THandler : Delegate
    {
        if (handlers is null) return;
        var previous = _notifying;
        _notifying = true;
        try { foreach (var handler in handlers.GetInvocationList()) Observe(() => invoke((THandler)handler)); }
        finally { _notifying = previous; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _vm.CommandsChanged -= CommandsChanged;
            _vm.PropertyChanged -= ModelChanged;
            foreach (var entry in _buttons) entry.Button.Click -= entry.Handler;
            _buttons.Clear();
            foreach (var registration in _states.ToArray()) registration.Dispose();
            _states.Clear();
            if (_validation is not null) _validation.Changed -= ValidationChanged;
            _validation = null;
            _binding?.Dispose();
            StateChanged = null; ActionFinished = null; Error = null;
        }
        base.Dispose(disposing);
    }

    private sealed class StateRegistration(DataNavigator<T> owner, NavigationAction action, Action<bool> setter) : IDisposable
    {
        public NavigationAction Action { get; } = action;
        public Action<bool> SetEnabled { get; } = setter;
        public bool Active { get; private set; } = true;
        public void Dispose()
        {
            if (!Active) return;
            Active = false;
            owner._states.Remove(this);
        }
    }
}

// Append only, preserving original enum numeric values.
public enum NavigationAction { First, Previous, Next, Last, New, Save, Delete, Undo, Refresh, Edit, CancelOperation, Reconcile, SelectPosition }
public enum NavigatorDisposition { Unavailable, Executed, CancellationRequested, EditorDiscarded, Failed }
public sealed record NavigatorResult(NavigationAction Action, NavigatorDisposition Disposition,
    OperationOutcome Outcome, Exception? Error = null)
{
    public ExecutionResult? UnifiedResult { get; init; }
    public ExecutionResult ExecutionResult => UnifiedResult ?? (Disposition switch
    {
        NavigatorDisposition.Unavailable => Passero.Framework.NT.ExecutionResult.FromOutcome(
            "Navigator." + Action, OperationOutcome.None, errorKind: ExecutionErrorKind.Unavailable),
        NavigatorDisposition.CancellationRequested => Passero.Framework.NT.ExecutionResult.FromOutcome(
            "Navigator." + Action, OperationOutcome.NoOp),
        _ => Passero.Framework.NT.ExecutionResult.FromOutcome("Navigator." + Action, Outcome, Error,
            (Error as RollbackFailedException)?.CleanupError)
    });
}
public sealed class NavigatorErrorEventArgs(Exception exception) : EventArgs
{
    public Exception Exception { get; } = exception;
}

