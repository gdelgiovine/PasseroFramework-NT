using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

internal interface INavigatorController : IDisposable
{
    event EventHandler? StateChanged;
    event EventHandler<NavigatorResult>? ActionFinished;
    event EventHandler<NavigatorErrorEventArgs>? Error;
    bool HasPendingEditor { get; }
    bool HasErrors { get; }
    bool IsBusy { get; }
    bool CanExecute(NavigationAction action);
    void MarkEditorPending();
    void FlushEditors();
    Task<NavigatorResult> ExecuteWithResultAsync(NavigationAction action, CancellationToken ct = default);
    Task<NavigatorResult> SelectPositionAsync(int position, long revision, CancellationToken ct = default);
}

/// <summary>Immutable registration; the ViewModel and BindingSource remain caller-owned.</summary>
public sealed class DataNavigatorViewModel
{
    internal DataNavigatorViewModel(string name, string friendlyName, IViewModel vm,
        BindingSource? source, INavigatorController controller)
    {
        Name = name;
        FriendlyName = friendlyName;
        ViewModel = vm;
        BindingSource = source;
        Controller = controller;
    }

    public string Name { get; }
    public string FriendlyName { get; }
    public IViewModel ViewModel { get; }
    public BindingSource? BindingSource { get; }
    internal INavigatorController Controller { get; }
}

/// <summary>Multi-ViewModel navigator on a single owning UI context.
/// Each registration uses the existing typed command controller and its own editors.</summary>
public sealed class DataNavigator : System.ComponentModel.Component
{
    private readonly Dictionary<string, DataNavigatorViewModel> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Button, (EventHandler Handler, IDisposable State)> _buttons = new(ReferenceEqualityComparer.Instance);
    private readonly List<StateRegistration> _states = [];
    private DataNavigatorViewModel? _active;
    private bool _disposed, _publishing, _changing;
    private int _dispatchDepth;
    private Func<DataNavigatorViewModel, NavigatorResult, CancellationToken, Task>? _afterDispatch;
    private readonly Dictionary<NavigationAction, Func<DataNavigatorViewModel, NavigatorResult, CancellationToken, Task>> _commandCallbacks = new();

    public DataNavigator() => ViewModels = new ReadOnlyDictionary<string, DataNavigatorViewModel>(_entries);
    public IReadOnlyDictionary<string, DataNavigatorViewModel> ViewModels { get; }
    public DataNavigatorViewModel? ActiveDataNavigatorViewModel => _active;
    public IViewModel? ActiveViewModel => _active?.ViewModel;
    public string? ActiveViewModelKey => _active?.Name;
    public int Position => ActiveViewModel?.Position ?? -1;
    public int Count => ActiveViewModel?.Count ?? 0;
    public ViewModelState State => ActiveViewModel?.State ?? ViewModelState.Empty;
    public bool IsBusy => _dispatchDepth != 0 || _active?.Controller.IsBusy == true;
    public bool IsDirty => ActiveViewModel?.IsDirty == true;
    public bool HasErrors => _active?.Controller.HasErrors == true;
    public bool RequiresReconciliation => ActiveViewModel?.RequiresReconciliation == true;
    public bool HasPendingEditor => _active?.Controller.HasPendingEditor == true;
    public NavigatorResult? LastResult { get; private set; }
    public Exception? LastObserverError { get; private set; }
    public event EventHandler? ActiveViewModelChanged;
    public event EventHandler? StateChanged;
    public event EventHandler<NavigatorResult>? ActionFinished;
    public event EventHandler<NavigatorErrorEventArgs>? Error;

    public DataNavigatorViewModel AddViewModel<T>(ViewModel<T> viewModel, BindingSource source,
        string friendlyName = "", string? name = null,
        [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(source);
        return Register(viewModel, source, friendlyName, name ?? expression,
            () => new DataNavigator<T>(viewModel, source));
    }

    public DataNavigatorViewModel AddViewModel<T>(ViewModel<T> viewModel, Action flushEditors, Action discardEditors,
        string friendlyName = "", string? name = null,
        [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new()
        => Register(viewModel, null, friendlyName, name ?? expression,
            () => new DataNavigator<T>(viewModel, flushEditors, discardEditors));

    public DataNavigatorViewModel AddValidatedViewModel<T>(ViewModel<T> viewModel, BindingSource source,
        ValidationAdapter<T> validation, string friendlyName = "", string? name = null,
        [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(validation);
        validation.CheckOwner(viewModel);
        return Register(viewModel, source, friendlyName, name ?? expression,
            () => Attach(new DataNavigator<T>(viewModel, source), validation));
    }

    public DataNavigatorViewModel AddValidatedViewModel<T>(ViewModel<T> viewModel, Action flushEditors, Action discardEditors,
        ValidationAdapter<T> validation, string friendlyName = "", string? name = null,
        [CallerArgumentExpression(nameof(viewModel))] string? expression = null) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(validation);
        validation.CheckOwner(viewModel);
        return Register(viewModel, null, friendlyName, name ?? expression,
            () => Attach(new DataNavigator<T>(viewModel, flushEditors, discardEditors), validation));
    }

    private static DataNavigator<T> Attach<T>(DataNavigator<T> controller, ValidationAdapter<T> validation) where T : class, new()
    {
        try { controller.AttachValidation(validation); return controller; }
        catch { controller.Dispose(); throw; }
    }

    private DataNavigatorViewModel Register(IViewModel vm, BindingSource? source, string friendlyName,
        string? name, Func<INavigatorController> create)
    {
        EnsureMutable();
        ArgumentNullException.ThrowIfNull(vm);
        ObjectDisposedException.ThrowIf(vm.IsDisposed, vm);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.StartsWith("this.", StringComparison.Ordinal)) name = name[5..];
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (_entries.ContainsKey(name) || _entries.Values.Any(e => ReferenceEquals(e.ViewModel, vm)))
            throw new ArgumentException("ViewModel name or instance already registered.", nameof(name));
        if (source is not null && _entries.Values.Any(e => ReferenceEquals(e.BindingSource, source)))
            throw new ArgumentException("Each ViewModel requires a dedicated BindingSource.", nameof(source));
        _changing = true;
        try
        {
            var controller = create();
            if (_disposed)
            {
                controller.Dispose();
                throw new ObjectDisposedException(nameof(DataNavigator));
            }
            var entry = new DataNavigatorViewModel(name, string.IsNullOrWhiteSpace(friendlyName) ? name : friendlyName,
                vm, source, controller);
            _entries.Add(name, entry);
            return entry;
        }
        finally { _changing = false; RefreshState(); }
    }

    public bool ActiveViewModelIs(IViewModel? viewModel) => viewModel is not null && ReferenceEquals(ActiveViewModel, viewModel);

    public bool SetActiveViewModel(IViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (!CanSwitch()) return false;
        var entry = _entries.Values.FirstOrDefault(e => ReferenceEquals(e.ViewModel, viewModel));
        return entry is not null && Activate(entry);
    }

    public bool SetActiveViewModel(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!CanSwitch()) return false;
        return _entries.TryGetValue(name, out var entry) && Activate(entry);
    }

    public bool ClearActiveViewModel()
    {
        return CanSwitch() && Activate(null);
    }

    private bool CanSwitch()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return !_publishing && !_changing && _dispatchDepth == 0;
    }

    private bool Activate(DataNavigatorViewModel? next)
    {
        if (next?.ViewModel.IsDisposed == true || next?.Controller.IsBusy == true) return false;
        if (ReferenceEquals(_active, next)) return true;
        if (!CanLeave(_active)) return false;
        _changing = true;
        try
        {
            // Flush deferred platform state before leaving; do not save or discard implicitly.
            if (_active is { } old && !old.ViewModel.IsDisposed)
            {
                old.Controller.FlushEditors();
                if (_disposed || !CanLeave(old)) return false;
            }
            Detach();
            _active = next;
            Attach();
            LastResult = null;
            Publish(ActiveViewModelChanged, h => h(this, EventArgs.Empty));
            return true;
        }
        finally { _changing = false; RefreshState(); }
    }

    private static bool CanLeave(DataNavigatorViewModel? entry) =>
        entry is null || (!entry.Controller.IsBusy && (entry.ViewModel.IsDisposed ||
            (!entry.ViewModel.IsDirty && !entry.ViewModel.RequiresReconciliation && !entry.Controller.HasPendingEditor)));

    public bool RemoveViewModel(string name)
    {
        EnsureMutable();
        if (!_entries.TryGetValue(name, out var entry) || !CanLeave(entry)) return false;
        if (ReferenceEquals(_active, entry) && !Activate(null)) return false;
        _changing = true;
        try { _entries.Remove(name); entry.Controller.Dispose(); }
        finally { _changing = false; RefreshState(); }
        return true;
    }

    private void Attach()
    {
        if (_active is not { } entry) return;
        entry.Controller.StateChanged += OnStateChanged;
        entry.Controller.ActionFinished += OnActionFinished;
        entry.Controller.Error += OnError;
    }

    private void Detach()
    {
        if (_active is not { } entry) return;
        entry.Controller.StateChanged -= OnStateChanged;
        entry.Controller.ActionFinished -= OnActionFinished;
        entry.Controller.Error -= OnError;
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, _active?.Controller)) RefreshState();
    }
    private void OnActionFinished(object? sender, NavigatorResult result)
    {
        if (_disposed || !ReferenceEquals(sender, _active?.Controller)) return;
        LastResult = result;
        Publish(ActionFinished, h => h(this, result));
    }
    private void OnError(object? sender, NavigatorErrorEventArgs e)
    {
        if (ReferenceEquals(sender, _active?.Controller)) Publish(Error, h => h(this, e));
    }

    public bool CanExecute(NavigationAction action) => !_disposed && !_changing &&
        (_dispatchDepth == 0 || action == NavigationAction.CancelOperation) &&
        _active?.Controller.CanExecute(action) == true;

    public void MarkEditorPending()
    {
        EnsureMutable();
        _active?.Controller.MarkEditorPending();
    }
    /// <summary>Use when an editor event carries its own registration identity.</summary>
    public bool MarkEditorPending(DataNavigatorViewModel displayedViewModel)
    {
        ArgumentNullException.ThrowIfNull(displayedViewModel);
        if (!ReferenceEquals(_active, displayedViewModel) || !CanSwitch()) return false;
        displayedViewModel.Controller.MarkEditorPending();
        return displayedViewModel.Controller.HasPendingEditor;
    }

    public void FlushEditors()
    {
        EnsureMutable();
        if (_active is null) throw new InvalidOperationException("No active ViewModel.");
        _changing = true;
        try { _active.Controller.FlushEditors(); }
        finally { _changing = false; RefreshState(); }
    }

    public async Task ExecuteAsync(NavigationAction action)
    {
        var result = await ExecuteWithResultAsync(action);
        if (result.Error is { } error && Error is null) ExceptionDispatchInfo.Capture(error).Throw();
    }
    public Task<NavigatorResult> ExecuteWithResultAsync(NavigationAction action, CancellationToken ct = default)
        => Dispatch(action, c => c.ExecuteWithResultAsync(action, ct), ct);

    /// <summary>Reject events from another ViewModel even if the row revisions coincide.</summary>
    public Task<NavigatorResult> SelectPositionAsync(DataNavigatorViewModel displayedViewModel, int position,
        long revision, CancellationToken ct = default)
        => ReferenceEquals(_active, displayedViewModel)
            ? Dispatch(NavigationAction.SelectPosition, c => c.SelectPositionAsync(position, revision, ct), ct)
            : Task.FromResult(new NavigatorResult(NavigationAction.SelectPosition, NavigatorDisposition.Unavailable, OperationOutcome.None));

    /// <summary>Optional awaited presentation follow-up. Commands and activation stay blocked until it completes.
    /// A follow-up failure is reported separately and never changes the persistence outcome.</summary>
    public void ConfigureAfterDispatch(Func<DataNavigatorViewModel, NavigatorResult, CancellationToken, Task>? callback)
    {
        EnsureMutable();
        _afterDispatch = callback;
    }

    /// <summary>Register an awaited follow-up for one standard command. No callback runs for cancellation requests.
    /// The global follow-up, if any, runs first. Observer failures do not change the command result.</summary>
    public void ConfigureAfterDispatch(NavigationAction action,
        Func<DataNavigatorViewModel, NavigatorResult, CancellationToken, Task>? callback)
    {
        EnsureMutable();
        if (!Enum.IsDefined(action) || action == NavigationAction.CancelOperation)
            throw new ArgumentOutOfRangeException(nameof(action));
        if (callback is null) _commandCallbacks.Remove(action);
        else _commandCallbacks[action] = callback;
    }

    private async Task<NavigatorResult> Dispatch(NavigationAction action, Func<INavigatorController, Task<NavigatorResult>> run, CancellationToken ct)
    {
        if (_disposed || _publishing || _changing || _active is not { } entry ||
            (_dispatchDepth != 0 && action != NavigationAction.CancelOperation))
            return new(action, NavigatorDisposition.Unavailable, OperationOutcome.None);
        _dispatchDepth++;
        try
        {
            var result = await run(entry.Controller);
            if (!_disposed && action != NavigationAction.CancelOperation)
            {
                async Task Notify(Func<DataNavigatorViewModel, NavigatorResult, CancellationToken, Task> followUp)
                {
                    try { await followUp(entry, result, ct); }
                    catch (Exception ex)
                    {
                        LastObserverError = ex;
                        if (!_disposed) Publish(Error, h => h(this, new(ex)));
                    }
                }
                if (_afterDispatch is { } followUp) await Notify(followUp);
                if (!_disposed && _commandCallbacks.TryGetValue(action, out var commandFollowUp))
                    await Notify(commandFollowUp);
            }
            return result;
        }
        finally { _dispatchDepth--; RefreshState(); }
    }

    public void Connect(Button button, NavigationAction action)
    {
        EnsureMutable();
        ArgumentNullException.ThrowIfNull(button);
        if (action == NavigationAction.SelectPosition) throw new ArgumentException("Use SelectPositionAsync.", nameof(action));
        if (_buttons.ContainsKey(button)) throw new InvalidOperationException("Button already connected.");
        EventHandler handler = async (_, _) => { await ExecuteWithResultAsync(action); };
        var registration = BindState(action, enabled => button.Enabled = enabled);
        button.Click += handler;
        _buttons.Add(button, (handler, registration));
    }
    public bool Disconnect(Button button)
    {
        EnsureMutable();
        if (!_buttons.Remove(button, out var entry)) return false;
        button.Click -= entry.Handler;
        entry.State.Dispose();
        return true;
    }
    public IDisposable BindState(NavigationAction action, Action<bool> setEnabled)
    {
        EnsureMutable();
        ArgumentNullException.ThrowIfNull(setEnabled);
        if (!Enum.IsDefined(action)) throw new ArgumentOutOfRangeException(nameof(action));
        var entry = new StateRegistration(this, action, setEnabled);
        _states.Add(entry);
        RefreshState();
        return entry;
    }
    public void RefreshState()
    {
        if (_disposed || _publishing || _changing) return;
        _publishing = true;
        try
        {
            foreach (var registration in _states.ToArray())
                if (registration.Active) Observe(() => registration.Setter(CanExecute(registration.Action)));
            Publish(StateChanged, h => h(this, EventArgs.Empty));
        }
        finally { _publishing = false; }
    }

    private void EnsureMutable()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_publishing || _changing || _dispatchDepth != 0)
            throw new InvalidOperationException("Navigator is dispatching or publishing.");
    }
    private void Observe(Action callback)
    {
        try { callback(); }
        catch (Exception ex) { LastObserverError = ex; }
    }
    private void Publish<THandler>(THandler? handlers, Action<THandler> invoke) where THandler : Delegate
    {
        if (_disposed || handlers is null) return;
        var previous = _publishing;
        _publishing = true;
        try { foreach (var handler in handlers.GetInvocationList()) Observe(() => invoke((THandler)handler)); }
        finally { _publishing = previous; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            Detach();
            _active = null;
            foreach (var (button, entry) in _buttons) button.Click -= entry.Handler;
            _buttons.Clear();
            foreach (var state in _states.ToArray()) state.Dispose();
            foreach (var entry in _entries.Values) entry.Controller.Dispose();
            _entries.Clear();
            _afterDispatch = null;
            _commandCallbacks.Clear();
            StateChanged = null; ActiveViewModelChanged = null; ActionFinished = null; Error = null;
        }
        base.Dispose(disposing);
    }

    private sealed class StateRegistration(DataNavigator owner, NavigationAction action, Action<bool> setter) : IDisposable
    {
        public NavigationAction Action { get; } = action;
        public Action<bool> Setter { get; } = setter;
        public bool Active { get; private set; } = true;
        public void Dispose()
        {
            if (!Active) return;
            Active = false;
            owner._states.Remove(this);
        }
    }
}
