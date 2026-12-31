namespace Passero.Framework.NT;

public partial class ViewModel<T> where T : class, new()
{
    /// <summary>The exact metadata selected for this editor, including generated metadata.</summary>
    public IEntityMetadata<T> Metadata => _map;

    /// <summary>Advisory editor permission; persistence still independently enforces row and member grants.</summary>
    public bool CanEditMember(string member, bool allowExistingKeyEdit = false)
    {
        var field = _map.Member(member);
        if (IsDisposed || IsBusy || !HasCurrent || IsReadOnlyQuery || RequiresReconciliation ||
            field.IsIdentity || field.IsComputed || field.IsConcurrencyToken ||
            (field.IsKey && !AddNewState && !allowExistingKeyEdit))
            return false;
        var operation = AddNewState ? DataOperation.Insert : DataOperation.Update;
        return CanAccess(operation) &&
            (Repository is not IRepositoryMemberAuthorization policy || policy.CanWriteMember(operation, member));
    }
}
