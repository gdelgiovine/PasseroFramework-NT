namespace Passero.Framework.NT;

public enum RowsChangeKind { Reset, Insert, Replace, Remove }

/// <summary>Positional delta of committed rows, not of the editable current buffer.
/// Reset invalidates all positions; insert/replace use new positions, remove uses the old position.
/// No row objects are exposed. Re-read the necessary window using GetModelItems.</summary>
public sealed class RowsChangedEventArgs : EventArgs
{
    internal RowsChangedEventArgs(RowsChangeKind kind, long revision, int count, int[] ownedPositions)
    {
        Kind = kind;
        Revision = revision;
        Count = count;
        // The internal publisher transfers ownership of a fresh array.
        Positions = Array.AsReadOnly(ownedPositions);
    }
    public RowsChangeKind Kind { get; }
    public long Revision { get; }
    public int Count { get; }
    public IReadOnlyList<int> Positions { get; }
}
