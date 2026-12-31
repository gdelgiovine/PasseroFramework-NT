using System.ComponentModel;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Toolbox component for a caller-owned designer BindingSource and runtime Model editor.
/// Construction never connects to a repository or loads data.</summary>
[ToolboxItem(true)]
public sealed class ModelComponent : System.ComponentModel.Component
{
    private BindingSource? _dataSource;
    private IDisposable? _binding;
    private bool _disposed;

    public ModelComponent() { }
    public ModelComponent(IContainer container)
    {
        ArgumentNullException.ThrowIfNull(container);
        container.Add(this);
    }

    [DefaultValue("")]
    public string Name { get; set; } = "";

    [DefaultValue(null)]
    public BindingSource? DataSource
    {
        get => _dataSource;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_binding is not null) throw new InvalidOperationException("Detach the runtime editor first.");
            _dataSource = value;
        }
    }

    public RadBinding<T> Attach<T>(ViewModel<T> viewModel, ValidationAdapter<T> validation) where T : class, new()
        => Attach(viewModel, validation, null);

    public RadBinding<T> Attach<T>(ViewModel<T> viewModel, ValidationAdapter<T> validation,
        IFieldPresentationPolicy? presentationPolicy) where T : class, new()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_binding is not null) throw new InvalidOperationException("An editor is already attached.");
        var binding = new RadBinding<T>(viewModel, validation, _dataSource, null, presentationPolicy);
        _binding = binding;
        return binding;
    }

    public void Detach()
    {
        _binding?.Dispose();
        _binding = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            Detach();
            _dataSource = null;
        }
        base.Dispose(disposing);
    }
}
