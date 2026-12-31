using System.ComponentModel;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Ready-to-use runtime toolbar on either presentation platform.
/// For designer-authored/localized layouts use DataNavigator with existing buttons.</summary>
public sealed class DataNavigatorBar<T> : UserControl where T : class, new()
{
    private readonly Label _status = new() { AutoSize = true };
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DataNavigator<T> Navigator { get; }
    private readonly NavigatorBarLayout _layout;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Exception? LastHostActionError => _layout.LastHostActionError;

    public void ConfigureHostActions(Action? find = null, Action? print = null, Action? close = null)
        => _layout.Configure(find, print, close);
    public bool TryInvokeHostAction(NavigatorHostAction action) => _layout.TryInvoke(action);

    /// <summary>Ordered, explicit button list. Omitted commands are hidden; null restores default order.</summary>
    public void ConfigureButtons(IEnumerable<NavigatorButtonOptions>? buttons, bool showStatus = true, bool compact = false)
        => _layout.ConfigureButtons(buttons, showStatus, compact);

    public void RegisterCustomAction(string id, string caption, Action handler)
        => _layout.RegisterCustomAction(id, caption, handler);
    public bool TryInvokeCustomAction(string id) => _layout.TryInvokeCustom(id);

    /// <summary>Wire in the owning form's KeyDown (opt-in). Only configured F-keys are consumed.</summary>
    public Task<bool> HandleShortcutAsync(KeyEventArgs e, CancellationToken ct = default)
        => _layout.HandleShortcutAsync(e, ct);


    public DataNavigatorBar(ViewModel<T> vm, BindingSource source) : this(new DataNavigator<T>(vm, source)) { }
    public DataNavigatorBar(ViewModel<T> vm, Action flushEditors, Action discardEditors)
        : this(new DataNavigator<T>(vm, flushEditors, discardEditors)) { }

    private DataNavigatorBar(DataNavigator<T> navigator)
    {
        Navigator = navigator;
        try
        {
            _layout = new NavigatorBarLayout(this, _status, Navigator.Connect, Navigator.CanExecute, Navigator.ExecuteWithResultAsync,
                () => !Navigator.IsBusy && !Navigator.IsDirty && !Navigator.HasPendingEditor &&
                    !Navigator.HasErrors && !Navigator.RequiresReconciliation, Navigator.FlushEditors);
            Navigator.StateChanged += UpdateStatus;
            UpdateStatus(this, EventArgs.Empty);
        }
        catch { navigator.Dispose(); throw; }
    }

    private void UpdateStatus(object? sender, EventArgs e)
    {
        _status.Text = NavigatorBarLayout.Status(Navigator.State, Navigator.Position, Navigator.Count,
            Navigator.RequiresReconciliation, Navigator.IsBusy, Navigator.HasErrors, Navigator.IsDirty || Navigator.HasPendingEditor);
        _layout.RefreshHostActions();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Navigator.StateChanged -= UpdateStatus;
            _layout?.Deactivate();
            Navigator.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>One runtime toolbar for heterogeneous ViewModels; owns its navigator, not the ViewModels.</summary>
public sealed class DataNavigatorBar : UserControl
{
    private readonly Label _status = new() { AutoSize = true };
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DataNavigator Navigator { get; } = new();
    private readonly NavigatorBarLayout _layout;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Exception? LastHostActionError => _layout.LastHostActionError;

    public void ConfigureHostActions(Action? find = null, Action? print = null, Action? close = null)
        => _layout.Configure(find, print, close);
    public bool TryInvokeHostAction(NavigatorHostAction action) => _layout.TryInvoke(action);

    /// <summary>Ordered, explicit button list. Omitted commands are hidden; null restores default order.</summary>
    public void ConfigureButtons(IEnumerable<NavigatorButtonOptions>? buttons, bool showStatus = true, bool compact = false)
        => _layout.ConfigureButtons(buttons, showStatus, compact);

    public void RegisterCustomAction(string id, string caption, Action handler)
        => _layout.RegisterCustomAction(id, caption, handler);
    public bool TryInvokeCustomAction(string id) => _layout.TryInvokeCustom(id);

    /// <summary>Wire in the owning form's KeyDown (opt-in). Only configured F-keys are consumed.</summary>
    public Task<bool> HandleShortcutAsync(KeyEventArgs e, CancellationToken ct = default)
        => _layout.HandleShortcutAsync(e, ct);


    public DataNavigatorBar()
    {
        try
        {
            _layout = new NavigatorBarLayout(this, _status, Navigator.Connect, Navigator.CanExecute, Navigator.ExecuteWithResultAsync,
                () => Navigator.ActiveViewModel is not null && !Navigator.IsBusy && !Navigator.IsDirty &&
                    !Navigator.HasPendingEditor && !Navigator.HasErrors && !Navigator.RequiresReconciliation, Navigator.FlushEditors);
            Navigator.StateChanged += UpdateStatus;
            UpdateStatus(this, EventArgs.Empty);
        }
        catch { Navigator.Dispose(); throw; }
    }

    private void UpdateStatus(object? sender, EventArgs e)
    {
        var entry = Navigator.ActiveDataNavigatorViewModel;
        _status.Text = entry is null ? "No active ViewModel" : entry.FriendlyName + " — " +
            NavigatorBarLayout.Status(Navigator.State, Navigator.Position, Navigator.Count,
                Navigator.RequiresReconciliation, Navigator.IsBusy, Navigator.HasErrors,
                Navigator.IsDirty || Navigator.HasPendingEditor);
        _layout.RefreshHostActions();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Navigator.StateChanged -= UpdateStatus;
            _layout?.Deactivate();
            Navigator.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Optional presentation actions; the application owns query/report/close lifecycle.</summary>
public enum NavigatorHostAction { Find, Print, Close }

/// <summary>Use NavigationAction/NavigatorHostAction names or an explicitly registered custom id.
/// F1–F12 shortcuts (optionally with modifiers) are unique. Caption null retains the default caption.</summary>
public sealed record NavigatorButtonOptions(string Id, string? Caption = null, Keys Shortcut = Keys.None);

internal sealed class NavigatorBarLayout
{
    private readonly Label _status;
    private readonly UserControl _owner;
    private readonly FlowLayoutPanel _panel;
    private readonly Func<NavigationAction, bool> _canExecute;
    private readonly Func<NavigationAction, CancellationToken, Task<NavigatorResult>> _execute;
    private readonly Dictionary<string, Button> _buttons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _defaultCaptions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, NavigationAction> _commands = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Action> _customActions = new(StringComparer.Ordinal);
    private readonly Dictionary<Keys, string> _shortcuts = new();
    private readonly HashSet<string> _shown = new(StringComparer.Ordinal);
    private bool _customLayout;
    private readonly Func<bool> _canRun;
    private readonly Action _flush;
    private readonly Dictionary<NavigatorHostAction, Button> _hostButtons = new();
    private readonly Dictionary<NavigatorHostAction, Action?> _handlers = new();
    private bool _invoking, _disposed;
    internal Exception? LastHostActionError { get; private set; }

    internal NavigatorBarLayout(UserControl owner, Label status, Action<Button, NavigationAction> connect,
        Func<NavigationAction, bool> canExecute, Func<NavigationAction, CancellationToken, Task<NavigatorResult>> execute,
        Func<bool> canRun, Action flush)
    {
        _owner = owner; _status = status; _canRun = canRun; _flush = flush;
        _canExecute = canExecute; _execute = execute;
        owner.Height = 54;
        var panel = _panel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoScroll = true };
        owner.Controls.Add(panel);
        void Command(NavigationAction action, string text, string icon)
        {
            var button = CreateButton(text, icon);
            button.Name = "Navigator" + action;
            AddButton(action.ToString(), button);
            _commands.Add(action.ToString(), action);
            connect(button, action);
        }
        void Host(NavigatorHostAction action, string icon)
        {
            var button = CreateButton(action.ToString(), icon);
            button.Name = "Navigator" + action;
            button.Visible = button.Enabled = false;
            button.Click += (_, _) => TryInvoke(action);
            _hostButtons.Add(action, button);
            AddButton(action.ToString(), button);
        }

        // Match the Dev toolbar sequence while retaining NT-only recovery commands.
        Command(NavigationAction.First, "First", "icon-first");
        Command(NavigationAction.Previous, "Previous", "icon-left");
        status.Name = "NavigatorRecordStatus";
        panel.Controls.Add(status);
        Command(NavigationAction.Next, "Next", "icon-right");
        Command(NavigationAction.Last, "Last", "icon-last");
        Command(NavigationAction.Refresh, "Refresh", "icon-refresh");
        Command(NavigationAction.New, "New", "icon-new");
        Command(NavigationAction.Delete, "Delete", "tab-close");
        Host(NavigatorHostAction.Find, "icon-search");
        Host(NavigatorHostAction.Print, "icon-print");
        Command(NavigationAction.Undo, "Undo", "icon-undo");
        Command(NavigationAction.Save, "Save", "icon-save");
        Host(NavigatorHostAction.Close, "icon-exit");
        Command(NavigationAction.Edit, "Edit", "table-row-editing");
        Command(NavigationAction.CancelOperation, "Cancel operation", "tab-close");
        Command(NavigationAction.Reconcile, "Reconcile", "icon-refresh");
    }

    private void AddButton(string id, Button button)
    {
        _buttons.Add(id, button);
        _defaultCaptions.Add(id, button.Text);
        _shown.Add(id);
        _panel.Controls.Add(button);
    }

    internal void RegisterCustomAction(string id, string caption, Action handler)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(handler);
        if (_invoking) throw new InvalidOperationException("A host action is running.");
        if (_buttons.ContainsKey(id)) throw new ArgumentException("Duplicate navigator button id.", nameof(id));
        if (string.IsNullOrWhiteSpace(caption)) throw new ArgumentException("Caption required.", nameof(caption));
        var button = CreateButton(caption, "");
        button.Name = "NavigatorCustom" + id;
        button.Click += (_, _) => TryInvokeCustom(id);
        _customActions.Add(id, handler);
        AddButton(id, button);
        if (_customLayout) _shown.Remove(id);
        RefreshHostActions();
    }

    internal void ConfigureButtons(IEnumerable<NavigatorButtonOptions>? buttons, bool showStatus, bool compact)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_invoking) throw new InvalidOperationException("A host action is running.");
        var options = buttons?.ToArray() ?? _buttons.Keys.Select(id => new NavigatorButtonOptions(id)).ToArray();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var shortcuts = new Dictionary<Keys, string>();
        foreach (var option in options)
        {
            if (option is null || !_buttons.ContainsKey(option.Id) || !ids.Add(option.Id))
                throw new ArgumentException("Unknown or duplicate navigator button.", nameof(buttons));
            var key = option.Shortcut & ~(Keys.Shift | Keys.Control | Keys.Alt);
            if (option.Shortcut != Keys.None &&
                ((int)key < (int)Keys.F1 || (int)key > (int)Keys.F12 ||
                 !shortcuts.TryAdd(option.Shortcut, option.Id)))
                throw new ArgumentException("Use unique F1–F12 shortcuts.", nameof(buttons));
        }
        // Validate the entire configuration before changing the layout or shortcuts.
        _customLayout = buttons is not null;
        _shown.Clear(); _shown.UnionWith(ids);
        _shortcuts.Clear();
        foreach (var pair in shortcuts) _shortcuts.Add(pair.Key, pair.Value);
        _panel.Controls.Remove(_status);
        foreach (var button in _buttons.Values) _panel.Controls.Remove(button);
        foreach (var option in options)
        {
            var button = _buttons[option.Id];
            button.Text = option.Caption ?? _defaultCaptions[option.Id];
            _panel.Controls.Add(button);
            if (!_customLayout && option.Id == nameof(NavigationAction.Previous)) _panel.Controls.Add(_status);
        }
        if (_customLayout || !_shown.Contains(nameof(NavigationAction.Previous))) _panel.Controls.Add(_status);
        foreach (var (id, button) in _buttons)
        {
            if (!_shown.Contains(id)) _panel.Controls.Add(button);
            button.Visible = _shown.Contains(id);
        }
        _status.Visible = showStatus;
        _panel.WrapContents = !compact;
        _owner.Height = compact ? 38 : 54;
        RefreshHostActions();
    }

    internal async Task<bool> HandleShortcutAsync(KeyEventArgs e, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (_disposed || e.Handled || !_shortcuts.TryGetValue(e.KeyData, out var id)) return false;
        e.Handled = true;
        if (_invoking || !_owner.Enabled || !_shown.Contains(id) || ct.IsCancellationRequested) return true;
        if (_commands.TryGetValue(id, out var action))
        {
            if (_canExecute(action)) await _execute(action, ct);
        }
        else if (_customActions.ContainsKey(id)) TryInvokeCustom(id);
        else if (Enum.TryParse<NavigatorHostAction>(id, out var host)) TryInvoke(host);
        return true;
    }

    private static Button CreateButton(string text, string icon)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 32 };
#if WISEJ
        if (icon.Length != 0) button.ImageSource = icon;
#endif
        return button;
    }

    internal void Configure(Action? find, Action? print, Action? close)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _handlers[NavigatorHostAction.Find] = find;
        _handlers[NavigatorHostAction.Print] = print;
        _handlers[NavigatorHostAction.Close] = close;
        RefreshHostActions();
    }

    internal void RefreshHostActions()
    {
        if (_disposed) return;
        foreach (var (action, button) in _hostButtons)
        {
            var configured = _handlers.TryGetValue(action, out var callback) && callback is not null;
            button.Visible = configured && _shown.Contains(action.ToString());
            button.Enabled = configured && !_invoking && _canRun();
        }
        foreach (var id in _customActions.Keys)
        {
            var button = _buttons[id];
            button.Visible = _shown.Contains(id);
            button.Enabled = !_invoking && _canRun();
        }
    }

    internal bool TryInvokeCustom(string id) =>
        _customActions.TryGetValue(id, out var handler) && TryInvokeCallback(handler);

    // Synchronous host action: no implicit save, discard, close or repository operation.
    internal bool TryInvoke(NavigatorHostAction action)
    {
        return _handlers.TryGetValue(action, out var handler) && handler is not null && TryInvokeCallback(handler);
    }

    private bool TryInvokeCallback(Action handler)
    {
        if (_disposed || _invoking || !_canRun()) return false;
        _invoking = true;
        LastHostActionError = null;
        try
        {
            RefreshHostActions();
            _flush();
            if (!_canRun()) return false;
            handler();
            return true;
        }
        catch (Exception ex)
        {
            LastHostActionError = ex;
            if (!_disposed) _status.Text = "Host action failed";
            return false;
        }
        finally
        {
            _invoking = false;
            RefreshHostActions();
        }
    }

    internal void Deactivate() { _disposed = true; _handlers.Clear(); _customActions.Clear(); _shortcuts.Clear(); }

    internal static string Status(ViewModelState state, int index, int count,
        bool reconciliation, bool busy, bool errors, bool dirty)
    {
        string position = state == ViewModelState.Adding ? $"New / {count}"
            : index < 0 ? $"0 / {count}" : $"{index + 1} / {count}";
        return reconciliation ? position + " — reconciliation required"
            : busy ? position + " — working"
            : errors ? position + " — invalid"
            : dirty ? position + " — unsaved" : position;
    }
}
