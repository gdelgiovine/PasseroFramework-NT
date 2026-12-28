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
    public DataNavigator<T> Navigator { get; }

    public DataNavigatorBar(ViewModel<T> vm, BindingSource source) : this(new DataNavigator<T>(vm, source)) { }
    public DataNavigatorBar(ViewModel<T> vm, Action flushEditors, Action discardEditors)
        : this(new DataNavigator<T>(vm, flushEditors, discardEditors)) { }

    private DataNavigatorBar(DataNavigator<T> navigator)
    {
        Navigator = navigator;
        try
        {
            NavigatorBarLayout.Build(this, _status, Navigator.Connect);
            Navigator.StateChanged += UpdateStatus;
            UpdateStatus(this, EventArgs.Empty);
        }
        catch { navigator.Dispose(); throw; }
    }

    private void UpdateStatus(object? sender, EventArgs e)
    {
        _status.Text = NavigatorBarLayout.Status(Navigator.State, Navigator.Position, Navigator.Count,
            Navigator.RequiresReconciliation, Navigator.IsBusy, Navigator.HasErrors, Navigator.IsDirty || Navigator.HasPendingEditor);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Navigator.StateChanged -= UpdateStatus;
            Navigator.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>One runtime toolbar for heterogeneous ViewModels; owns its navigator, not the ViewModels.</summary>
public sealed class DataNavigatorBar : UserControl
{
    private readonly Label _status = new() { AutoSize = true };
    public DataNavigator Navigator { get; } = new();

    public DataNavigatorBar()
    {
        try
        {
            NavigatorBarLayout.Build(this, _status, Navigator.Connect);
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
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Navigator.StateChanged -= UpdateStatus;
            Navigator.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal static class NavigatorBarLayout
{
    internal static void Build(UserControl owner, Label status, Action<Button, NavigationAction> connect)
    {
        owner.Height = 48;
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoScroll = true };
        owner.Controls.Add(panel);
        foreach (var (action, text) in new (NavigationAction, string)[]
        {
            (NavigationAction.First, "First"), (NavigationAction.Previous, "Previous"),
            (NavigationAction.Next, "Next"), (NavigationAction.Last, "Last"),
            (NavigationAction.New, "New"), (NavigationAction.Edit, "Edit"),
            (NavigationAction.Save, "Save"), (NavigationAction.Delete, "Delete"),
            (NavigationAction.Undo, "Undo"), (NavigationAction.Refresh, "Refresh"),
            (NavigationAction.CancelOperation, "Cancel operation"), (NavigationAction.Reconcile, "Reconcile")
        })
        {
            var button = new Button { Text = text, AutoSize = true, Height = 32 };
            panel.Controls.Add(button);
            connect(button, action);
        }
        panel.Controls.Add(status);
    }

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
