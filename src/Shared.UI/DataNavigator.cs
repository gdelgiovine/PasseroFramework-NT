using System.ComponentModel;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Connects a UI BindingSource to the detached ViewModel edit buffer.</summary>
public sealed class BindingAdapter<T> : IDisposable where T : class, new()
{
    private readonly ViewModel<T> _vm;
    private readonly BindingSource _source;
    private T? _bound;
    private bool _initialized;
    public BindingAdapter(ViewModel<T> vm, BindingSource source)
    {
        _vm = vm;
        _source = source;
        _vm.PropertyChanged += Changed;
        Refresh();
    }
    public void EndEdit() { _source.EndEdit(); _vm.NotifyEdited(); }
    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel<T>.ModelItem)) Refresh();
    }
    private void Refresh()
    {
        if (_initialized && ReferenceEquals(_bound, _vm.ModelItem)) return;
        _initialized = true;
        _bound = _vm.ModelItem;
        // New list, never the existing list/currency manager. AddNew cannot show an old row.
        _source.DataSource = _bound is null ? new BindingList<T>() : new BindingList<T>(new List<T> { _bound });
        _source.ResetBindings(false);
    }
    public void Dispose()
    {
        _vm.PropertyChanged -= Changed;
        _source.DataSource = null;
    }
}

/// <summary>Platform-specific component, with the same API on both UI targets.</summary>
public sealed class DataNavigator<T> : System.ComponentModel.Component where T : class, new()
{
    private readonly ViewModel<T> _vm;
    private readonly BindingAdapter<T> _binding;
    private readonly List<(Button Button, EventHandler Handler)> _handlers = [];
    private bool _running;
    public event EventHandler<NavigatorErrorEventArgs>? Error;
    public DataNavigator(ViewModel<T> vm, BindingSource source)
    {
        _vm = vm;
        _binding = new(vm, source);
        _vm.PropertyChanged += StateChanged;
    }
    public void Connect(Button button, NavigationAction action)
    {
        ArgumentNullException.ThrowIfNull(button);
        if (_handlers.Any(h => ReferenceEquals(h.Button, button))) throw new InvalidOperationException("Button already connected.");
        EventHandler handler = async (_, _) => await ExecuteAsync(action);
        button.Click += handler;
        _handlers.Add((button, handler));
        button.Enabled = !_vm.IsBusy && !_running;
    }
    private void StateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel<T>.IsBusy)) RefreshButtons();
    }
    private void RefreshButtons()
    {
        foreach (var (button, _) in _handlers) button.Enabled = !_vm.IsBusy && !_running;
    }
    public async Task ExecuteAsync(NavigationAction action)
    {
        if (_running || _vm.IsBusy) return;
        _running = true;
        try
        {
            RefreshButtons();
            if (action != NavigationAction.Undo) _binding.EndEdit();
            switch (action)
            {
                case NavigationAction.First: _vm.MoveFirst(); break;
                case NavigationAction.Previous: _vm.MovePrevious(); break;
                case NavigationAction.Next: _vm.MoveNext(); break;
                case NavigationAction.Last: _vm.MoveLast(); break;
                case NavigationAction.New: _vm.AddNew(); break;
                case NavigationAction.Save: await _vm.SaveAsync(); break;
                case NavigationAction.Delete: await _vm.DeleteAsync(); break;
                case NavigationAction.Undo: _vm.Undo(); break;
                case NavigationAction.Refresh: await _vm.LoadAsync(); break;
                default: throw new ArgumentOutOfRangeException(nameof(action));
            }
        }
        catch (Exception ex)
        {
            if (Error is null) throw;
            Error.Invoke(this, new(ex));
        }
        finally { _running = false; RefreshButtons(); }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _vm.PropertyChanged -= StateChanged;
            foreach (var (button, handler) in _handlers) button.Click -= handler;
            _handlers.Clear();
            _binding.Dispose();
        }
        base.Dispose(disposing);
    }
}
public enum NavigationAction { First, Previous, Next, Last, New, Save, Delete, Undo, Refresh }
public sealed class NavigatorErrorEventArgs(Exception exception) : EventArgs
{
    public Exception Exception { get; } = exception;
}
