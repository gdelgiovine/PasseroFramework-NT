using System.Drawing;
using System.Drawing.Drawing2D;

#if WISEJ
namespace Passero.Framework.NT.Wisej;
#else
namespace Passero.Framework.NT.WinFormsNT;
#endif

internal enum FrameAlignment { Left, Center, Right }

internal readonly record struct FrameSeparator(float X, float Top, float Bottom, bool Major);

internal static class TextBoxFrameGeometry
{
    internal static int FitWidth(int length, double pitch, double left, double right) =>
        (int)Math.Clamp(Math.Ceiling(length * pitch + left + right + 1), 1, 32767);

    // Enumerate only visible separators; no allocation proportional to MaxLength.
    internal static IEnumerable<FrameSeparator> Separators(int length, int step, int height,
        double pitch, double left, double right, double top, double bottom, FrameAlignment alignment)
    {
        if (height == 0 || right < left || bottom <= top || pitch < 1 || !double.IsFinite(pitch))
            yield break;

        double span = length * pitch;
        double origin = alignment switch
        {
            FrameAlignment.Right => right,
            FrameAlignment.Center => left + (right - left - span) / 2,
            _ => left
        };
        bool reverse = alignment == FrameAlignment.Right;
        double low = reverse ? (origin - right) / pitch : (left - origin) / pitch;
        double high = reverse ? (origin - left) / pitch : (right - origin) / pitch;
        long first = Math.Max(0L, (long)Math.Ceiling(low));
        long last = Math.Min((long)length, (long)Math.Floor(high));
        float y = (float)(bottom - (bottom - top) * height / 100d);
        for (long i = first; i <= last; i++)
            yield return new FrameSeparator((float)(origin + (reverse ? -i : i) * pitch),
                y, (float)bottom, i == 0 || i == length || i % step == 0);
    }

    internal static void Paint(Graphics graphics, IEnumerable<FrameSeparator> separators,
        Color color, float size, DashStyle style)
    {
        using var major = new Pen(color, size) { DashStyle = style };
        using var minor = new Pen(color, size) { DashStyle = DashStyle.Dot };
        foreach (var line in separators)
            graphics.DrawLine(line.Major ? major : minor, line.X, line.Top, line.X, line.Bottom);
    }
}
