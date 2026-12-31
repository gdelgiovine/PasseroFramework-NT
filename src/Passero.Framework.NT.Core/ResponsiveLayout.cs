namespace Passero.Framework.NT;

public sealed record ResponsiveLayoutPlan(int Columns, int ItemWidth, int Gap);

/// <summary>Calculates a wrapping layout without physical DPI assumptions or rounding drift.
/// The host supplies the available inner logical width and spacing in the same units.</summary>
public static class ResponsiveLayout
{
    public static ResponsiveLayoutPlan Calculate(int availableWidth, int minimumItemWidth, int gap, int maximumColumns = 4)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(availableWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumItemWidth);
        ArgumentOutOfRangeException.ThrowIfNegative(gap);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumColumns);
        // Long arithmetic prevents overflow for arbitrary host input.
        long columns = Math.Clamp(((long)availableWidth + gap) / ((long)minimumItemWidth + gap), 1, maximumColumns);
        long width = Math.Max(0, ((long)availableWidth - (columns - 1) * gap) / columns);
        return new((int)columns, (int)width, gap);
    }
}
