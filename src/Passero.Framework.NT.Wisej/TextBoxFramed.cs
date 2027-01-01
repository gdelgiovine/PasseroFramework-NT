using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using Wisej.Web;

namespace Passero.Framework.NT.Wisej;

/// <summary>DEV-compatible single-line text editor with character and group separators.</summary>
[DefaultBindingProperty("Text")]
[ToolboxItem(true)]
public class TextBoxFramed : TextBox
{
    private readonly Font _defaultFrameFont;
    private bool _initialized;
    private bool _fitting;
    private double _cellWidth = 10;
    private int _verticalLineHeight = 100;
    private Color _penColor = Color.LightGray;
    private float _penSize = 1f;
    private DashStyle _penStyle = DashStyle.Solid;
    private int _verticalLineStep = 1;
    private bool _autoFitWidth = true;
    private int _toolSlotWidth = 40;

    public TextBoxFramed()
    {
        _defaultFrameFont = new Font("Courier New", 12);
        Font = _defaultFrameFont;
        base.MaxLength = 10;
        Paint += (_, e) => DrawFrame(e.Graphics);
        FontChanged += (_, _) => RefreshFrameLayout();
        TextAlignChanged += (_, _) => Invalidate();
        TextChanged += (_, _) => Invalidate();
        Resize += (_, _) => Invalidate();
        _initialized = true;
        RefreshFrameLayout();
    }

    [Category("Custom Appearance")]
    [Description("Height of separators, from 0 to 100 percent.")]
    [DefaultValue(100)]
    public int VerticalLineHeight
    {
        get => _verticalLineHeight;
        set
        {
            if (value is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(value));
            if (_verticalLineHeight == value) return;
            _verticalLineHeight = value;
            Invalidate();
        }
    }

    [Category("Custom Appearance")]
    [Description("Separator color.")]
    [DefaultValue(typeof(Color), "LightGray")]
    public Color PenColor
    {
        get => _penColor;
        set
        {
            if (_penColor == value) return;
            _penColor = value;
            Invalidate();
        }
    }

    [Category("Custom Appearance")]
    [Description("Separator thickness.")]
    [DefaultValue(1f)]
    public float PenSize
    {
        get => _penSize;
        set
        {
            if (!float.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (_penSize == value) return;
            _penSize = value;
            Invalidate();
        }
    }

    [Category("Custom Appearance")]
    [Description("Style of major separators.")]
    [DefaultValue(DashStyle.Solid)]
    public DashStyle PenStyle
    {
        get => _penStyle;
        set
        {
            if (value is not (DashStyle.Solid or DashStyle.Dash or DashStyle.Dot or DashStyle.DashDot or DashStyle.DashDotDot)) throw new ArgumentOutOfRangeException(nameof(value));
            if (_penStyle == value) return;
            _penStyle = value;
            Invalidate();
        }
    }

    [Category("Custom Appearance")]
    [Description("Characters per group; intermediate separators are dotted.")]
    [DefaultValue(1)]
    public int VerticalLineStep
    {
        get => _verticalLineStep;
        set
        {
            if (value < 1) throw new ArgumentOutOfRangeException(nameof(value));
            if (_verticalLineStep == value) return;
            _verticalLineStep = value;
            Invalidate();
        }
    }

    [DefaultValue(10)]
    public override int MaxLength
    {
        get => base.MaxLength;
        set
        {
            if (value < 1) throw new ArgumentOutOfRangeException(nameof(value));
            if (base.MaxLength == value) return;
            base.MaxLength = value;
            if (_initialized) RefreshFrameLayout();
        }
    }

    [Category("Layout")]
    [Description("Automatically fit the control width to MaxLength and the current font.")]
    [DefaultValue(true)]
    public bool AutoFitWidth
    {
        get => _autoFitWidth;
        set
        {
            if (_autoFitWidth == value) return;
            _autoFitWidth = value;
            RefreshFrameLayout();
        }
    }

    [Category("Layout")]
    [Description("Estimated client width reserved per visible Wisej tool.")]
    [DefaultValue(40)]
    public int ToolSlotWidth
    {
        get => _toolSlotWidth;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (_toolSlotWidth == value) return;
            _toolSlotWidth = value;
            RefreshFrameLayout();
        }
    }

    /// <summary>Recalculate character metrics and layout after font or tool configuration changes.</summary>
    public void RefreshFrameLayout()
    {
        if (!_initialized || _fitting || IsDisposed) return;
        _fitting = true;
        try
        {
            _cellWidth = MeasureCell();
            var (left, right) = Insets();
            if (AutoFitWidth)
            {
                int width = TextBoxFrameGeometry.FitWidth(MaxLength, _cellWidth, left, right);
                if (Width != width) Width = width;
            }
            Invalidate();
        }
        finally { _fitting = false; }
    }

    private double MeasureCell()
    {
        // Constant-size sample, independent of MaxLength. Monospaced fonts are recommended.
        const string sample = "MMMMMMMMMMMMMMMMMMMMMMMMMMMMMMMM";
        double width = 0;
        try
        {
            width = global::Wisej.Base.TextUtils.MeasureText(sample, Font).Width / (double)sample.Length;
        }
        catch (Exception ex) when (ex is PlatformNotSupportedException or InvalidOperationException
            or ArgumentException or System.Runtime.InteropServices.ExternalException)
        {
            // Designers and hosts without a measuring surface can still create the control.
        }
        return double.IsFinite(width) && width >= 1 ? width : Math.Max(1, Font.SizeInPoints * 0.8);
    }

    private (double Left, double Right) Insets()
    {
        double left = 3d + Padding.Left, right = 3d + Padding.Right;
        // Recompute each time: do not accumulate counts across calls as in DEV.
        foreach (ComponentTool tool in Tools)
        {
            if (!tool.Visible) continue;
            if (tool.Position == LeftRightAlignment.Left) left += ToolSlotWidth;
            else right += ToolSlotWidth;
        }
        return (left, right);
    }

    private void DrawFrame(Graphics graphics)
    {
        if (!_initialized || Multiline || VerticalLineHeight == 0) return;
        var bounds = ClientRectangle;
        var (left, right) = Insets();
        var alignment = TextAlign switch
        {
            HorizontalAlignment.Right => FrameAlignment.Right,
            HorizontalAlignment.Center => FrameAlignment.Center,
            _ => FrameAlignment.Left
        };
        var separators = TextBoxFrameGeometry.Separators(MaxLength, VerticalLineStep, VerticalLineHeight,
            _cellWidth, bounds.Left + left, bounds.Right - right - 1, bounds.Top, bounds.Bottom - 1, alignment);
        TextBoxFrameGeometry.Paint(graphics, separators, PenColor,
            Math.Min(PenSize, Math.Max(1, bounds.Height)), PenStyle);
    }

    protected override void Dispose(bool disposing)
    {
        _initialized = false;
        base.Dispose(disposing);
        if (disposing) _defaultFrameFont?.Dispose();
    }
}
