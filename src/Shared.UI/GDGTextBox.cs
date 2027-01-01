using System.ComponentModel;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>DEV security-aware textbox metadata, using the existing NT restrictive RAD binding.
/// Legacy flags and lists are descriptive metadata only; they never grant or revoke access.</summary>
[DefaultBindingProperty("Text"), ToolboxItem(true)]
public class GDGTextBox : TextBox
{
    private Action? _refreshSecurity;
    private Func<bool>? _bindingActive;
    private string _businessObjectName = "";
    private string _businessSystemName = "";

    [Category("Business Namespace"), DefaultValue("")]
    public string BusinessObjectName { get => _businessObjectName; set => _businessObjectName = value ?? ""; }

    [Category("Business Namespace"), DefaultValue("")]
    public string BusinessSystemName { get => _businessSystemName; set => _businessSystemName = value ?? ""; }

    [Category("Control Security"), DefaultValue(false)]
    public bool EnableVisibilityCheck { get; set; }
    [Category("Control Security"), DefaultValue(false)]
    public bool EnableEditabilityCheck { get; set; }

    [Category("Control Security"), DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
    public List<string> VisibilityAllowedUsers { get; } = [];
    [Category("Control Security"), DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
    public List<string> EditabilityAllowedUsers { get; } = [];

    /// <summary>Register with one active caller-owned direct RAD editor configured with a presentation policy.
    /// The repository, pending-edit guards and binding lifecycle remain authoritative.</summary>
    public void BindSecurityPolicy<T>(RadBinding<T> binding, string propertyName) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(binding);
        if (_bindingActive?.Invoke() == true) throw new InvalidOperationException("A security editor is already attached.");
        if (!binding.HasPresentationPolicy) throw new ArgumentException("A restrictive field presentation policy is required.", nameof(binding));
        binding.BindText(this, propertyName);
        _refreshSecurity = binding.RefreshState;
        _bindingActive = () => binding.IsActive;
    }

    public void ApplySecurityRules()
    {
        if (_bindingActive?.Invoke() == true) _refreshSecurity?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _refreshSecurity = null; _bindingActive = null; }
        base.Dispose(disposing);
    }
}
