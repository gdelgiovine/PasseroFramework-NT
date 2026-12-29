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

    public DataNavigatorBar(ViewModel<T> vm, BindingSource source) : this(new DataNavigator<T>(vm, source)) { }
    public DataNavigatorBar(ViewModel<T> vm, Action flushEditors, Action discardEditors)
        : this(new DataNavigator<T>(vm, flushEditors, discardEditors)) { }

    private DataNavigatorBar(DataNavigator<T> navigator)
    {
        Navigator = navigator;
        try
        {
            _layout = new NavigatorBarLayout(this, _status, Navigator.Connect,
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

    public DataNavigatorBar()
    {
        try
        {
            _layout = new NavigatorBarLayout(this, _status, Navigator.Connect,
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

internal sealed class NavigatorBarLayout
{
    private readonly Label _status;
    private readonly Func<bool> _canRun;
    private readonly Action _flush;
    private readonly Dictionary<NavigatorHostAction, Button> _hostButtons = new();
    private readonly Dictionary<NavigatorHostAction, Action?> _handlers = new();
    private bool _invoking, _disposed;
    internal Exception? LastHostActionError { get; private set; }

    internal NavigatorBarLayout(UserControl owner, Label status, Action<Button, NavigationAction> connect,
        Func<bool> canRun, Action flush)
    {
        _status = status; _canRun = canRun; _flush = flush;
        owner.Height = 54;
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoScroll = true };
        owner.Controls.Add(panel);
        void Command(NavigationAction action, string text, string icon)
        {
            var button = CreateButton(text, icon);
            button.Name = "Navigator" + action;
            panel.Controls.Add(button);
            connect(button, action);
        }
        void Host(NavigatorHostAction action, string icon)
        {
            var button = CreateButton(action.ToString(), icon);
            button.Name = "Navigator" + action;
            button.Visible = button.Enabled = false;
            button.Click += (_, _) => TryInvoke(action);
            _hostButtons.Add(action, button);
            panel.Controls.Add(button);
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

    private static Button CreateButton(string text, string icon)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 32 };
#if WISEJ
        button.ImageSource = icon;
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
            button.Visible = configured;
            button.Enabled = configured && !_invoking && _canRun();
        }
    }

    // Synchronous host action: no implicit save, discard, close or repository operation.
    internal bool TryInvoke(NavigatorHostAction action)
    {
        if (_disposed || _invoking || !_handlers.TryGetValue(action, out var handler) ||
            handler is null || !_canRun()) return false;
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

    internal void Deactivate() { _disposed = true; _handlers.Clear(); }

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
