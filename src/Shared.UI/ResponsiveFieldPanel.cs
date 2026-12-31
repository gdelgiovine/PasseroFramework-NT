using System.ComponentModel;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Native wrapping container for field groups. Widths are recalculated in platform
/// logical units, not multiplied by physical DPI on each resize. Child heights remain designer-owned.</summary>
[ToolboxItem(true)]
public sealed class ResponsiveFieldPanel : FlowLayoutPanel
{
    private int _minimumItemWidth = 240, _spacing = 8, _maximumColumns = 4;
    private bool _arranging;

    public ResponsiveFieldPanel()
    {
        AutoScroll = true;
        WrapContents = true;
        FlowDirection = FlowDirection.LeftToRight;
        SizeChanged += (_, _) => Reflow();
        ControlAdded += (_, _) => Reflow();
        ControlRemoved += (_, _) => Reflow();
    }

    [DefaultValue(240)]
    public int MinimumItemWidth
    {
        get => _minimumItemWidth;
        set { ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value); _minimumItemWidth = value; Reflow(); }
    }

    [DefaultValue(8)]
    public int Spacing
    {
        get => _spacing;
        set { ArgumentOutOfRangeException.ThrowIfNegative(value); _spacing = value; Reflow(); }
    }

    [DefaultValue(4)]
    public int MaximumColumns
    {
        get => _maximumColumns;
        set { ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value); _maximumColumns = value; Reflow(); }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ResponsiveLayoutPlan CurrentPlan { get; private set; } = new(1, 0, 8);

    /// <summary>Reflow after a host replaces field groups; native layout owns wrapping and scrolling.
    /// The panel owns child horizontal margins and widths; use a container per field group.</summary>
    public void Reflow()
    {
        if (_arranging || IsDisposed) return;
        _arranging = true;
        try
        {
            // Reserve the trailing margin and padding in addition to the inter-item gaps.
            int available = (int)Math.Max(0L, (long)ClientSize.Width - Padding.Horizontal - _spacing);
            CurrentPlan = ResponsiveLayout.Calculate(available, _minimumItemWidth, _spacing, _maximumColumns);
            SuspendLayout();
            try
            {
                foreach (Control child in Controls)
                {
                    child.Margin = new Padding(0, 0, _spacing, _spacing);
                    child.Width = Math.Max(1, CurrentPlan.ItemWidth);
                }
            }
            finally { ResumeLayout(true); }
        }
        finally { _arranging = false; }
    }
}
