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
            Height = 48;
            var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoScroll = true };
            Controls.Add(panel);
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
                Navigator.Connect(button, action);
            }
            panel.Controls.Add(_status);
            Navigator.StateChanged += UpdateStatus;
            UpdateStatus(this, EventArgs.Empty);
        }
        catch { navigator.Dispose(); throw; }
    }

    private void UpdateStatus(object? sender, EventArgs e)
    {
        string position = Navigator.State == ViewModelState.Adding ? $"New / {Navigator.Count}"
            : Navigator.Position < 0 ? $"0 / {Navigator.Count}" : $"{Navigator.Position + 1} / {Navigator.Count}";
        _status.Text = Navigator.RequiresReconciliation ? position + " — reconciliation required"
            : Navigator.IsBusy ? position + " — working"
            : Navigator.HasErrors ? position + " — invalid"
            : Navigator.IsDirty || Navigator.HasPendingEditor ? position + " — unsaved" : position;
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
