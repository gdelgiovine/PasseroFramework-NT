namespace Passero.Framework.NT;

/// <summary>Non-generic identity and state for heterogeneous presentation controllers.</summary>
public interface IViewModel
{
    int Position { get; }
    int Count { get; }
    long RowsRevision { get; }
    ViewModelState State { get; }
    bool IsBusy { get; }
    bool IsDirty { get; }
    bool HasErrors { get; }
    bool RequiresReconciliation { get; }
    bool IsDisposed { get; }
    ExecutionResult? LastExecutionResult => null;
}
