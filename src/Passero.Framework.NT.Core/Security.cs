using System.Reflection;

namespace Passero.Framework.NT;

public enum DataOperation { Read, Insert, Update, Delete, SqlRead }

/// <summary>One mandatory integral equality predicate. Numeric scope keys avoid cross-provider collation ambiguity.</summary>
public sealed record RowScope(string Property, object Value)
{
    public override string ToString() => $"RowScope {{ Property = {Property}, Value = [redacted] }}";
}

/// <summary>Immutable grant. Null grant means deny. Unrestricted rows require an explicit choice.
/// Null Members grants every mapped member; otherwise full-row reads require all mapped members,
/// and writes require every actual application-assigned SET/INSERT member.</summary>
public sealed class DataGrant
{
    public DataGrant(bool allRows, IEnumerable<RowScope>? scope = null, IEnumerable<string>? members = null)
    {
        AllRows = allRows;
        Scope = Array.AsReadOnly((scope ?? []).ToArray());
        Members = members is null ? null : Array.AsReadOnly(members.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray());
        if (allRows == (Scope.Count != 0) || Scope.Count > 20)
            throw new ArgumentException("Specify either all rows or a nonempty mandatory scope.");
    }
    public bool AllRows { get; }
    public IReadOnlyList<RowScope> Scope { get; }
    public IReadOnlyList<string>? Members { get; }
    public static DataGrant All() => new(true);
}

public interface IDataAuthorizationPolicy
{
    DataGrant? GetGrant(PasseroSessionContext identity, Type model, DataOperation operation);
    /// <summary>Returns trusted, server-created query objects for this identity and result type.
    /// Their SQL must enforce row/member policies on all sources before joins/aggregation/paging.</summary>
    IReadOnlyList<SqlQuerySpec> GetApprovedSql(PasseroSessionContext identity, Type projection) => [];
}

public sealed class PasseroAuthorizationException() : UnauthorizedAccessException("The data operation is not authorized.");

/// <summary>Optional capability for command hints only; persistence independently enforces every operation.</summary>
public interface IRepositoryAuthorization
{
    bool CanAccess(DataOperation operation);
}

/// <summary>Optional field-level editor hints; not a substitute for repository authorization.</summary>
public interface IRepositoryMemberAuthorization : IRepositoryAuthorization
{
    bool CanWriteMember(DataOperation operation, string member);
}

/// <summary>Exposes the identity captured by an authorization-enabled factory for session consistency.</summary>
public interface IAuthorizationBoundFactory
{
    PasseroSessionContext? AuthorizationIdentity { get; }
}

/// <summary>Explicit trusted host configuration. Never construct from client-provided claims or SQL.</summary>
public sealed class DataAuthorization(PasseroSessionContext identity, IDataAuthorizationPolicy policy)
{
    public PasseroSessionContext Identity { get; } = identity ?? throw new ArgumentNullException(nameof(identity));
    public IDataAuthorizationPolicy Policy { get; } = policy ?? throw new ArgumentNullException(nameof(policy));

    internal DataGrant Grant<T>(DataOperation operation) where T : class, new()
    {
        var grant = Policy.GetGrant(Identity, typeof(T), operation) ?? throw new PasseroAuthorizationException();
        var map = EntityMap<T>.Instance;
        if (grant.Members is { } members && members.Any(m => !map.Properties.Any(p => p.Name == m)))
            throw new PasseroAuthorizationException();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var filter in grant.Scope)
        {
            if (filter is null || !names.Add(filter.Property)) throw new PasseroAuthorizationException();
            var property = map.Properties.FirstOrDefault(p => p.Name == filter.Property);
            if (property is null || property == map.Identity || property == map.Version || map.Computed.Contains(property) ||
                filter.Value is not (int or long or short or byte) ||
                (Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType) != filter.Value.GetType())
                throw new PasseroAuthorizationException();
        }
        if (operation == DataOperation.Read && grant.Members is { } read && map.Properties.Any(p => !read.Contains(p.Name)))
            throw new PasseroAuthorizationException();
        return grant;
    }

    internal bool CanAccess<T>(DataOperation operation) where T : class, new()
    {
        try
        {
            if (operation == DataOperation.SqlRead)
                return Policy.GetApprovedSql(Identity, typeof(T)).Count > 0;
            _ = Grant<T>(operation);
            if (operation != DataOperation.Read) _ = Grant<T>(DataOperation.Read);
            return true;
        }
        catch (Exception) { return false; } // advisory only; actual operations fail closed
    }

    internal bool CanWriteMember<T>(DataOperation operation, string member) where T : class, new()
    {
        if (operation is not (DataOperation.Insert or DataOperation.Update)) return false;
        try
        {
            _ = Grant<T>(DataOperation.Read);
            var grant = Grant<T>(operation);
            var map = EntityMap<T>.Instance;
            if (!map.Insertable.Any(p => p.Name == member))
                return false;
            return grant.Members is null || grant.Members.Contains(member, StringComparer.Ordinal);
        }
        catch (Exception) { return false; }
    }

    internal void AuthorizeSql<T>(SqlQuerySpec query) where T : class, new()
    {
        if (!Policy.GetApprovedSql(Identity, typeof(T)).Any(q => ReferenceEquals(q, query)) ||
            query.Parameters.Any(p => p.Value is not (null or string or bool or byte or short or int or long or float or double or decimal or Guid or DateTime or DateTimeOffset or DateOnly or TimeOnly or byte[])))
            throw new PasseroAuthorizationException();
    }

    internal QuerySpec Restrict<T>(QuerySpec query) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(query);
        var grant = Grant<T>(DataOperation.Read);
        if (grant.AllRows) return query;
        var mandatory = Criterion.All(grant.Scope.Select(s => Criterion.Where(s.Property, s.Value)).ToArray());
        // QueryCompiler combines Filters, Criteria and keyset using AND. Never add a
        // mandatory filter to the caller's possibly-OR filter list.
        return query with { Criteria = query.Criteria is null ? mandatory : Criterion.All(query.Criteria, mandatory) };
    }

    internal WriteAuthorization<T> AuthorizeWrite<T>(Change<T> change) where T : class, new() =>
        new(this, change);
}

internal sealed class WriteAuthorization<T> where T : class, new()
{
    private readonly DataAuthorization _authorization;
    private readonly DataOperation _operation;
    private readonly DataGrant _read, _write;
    private readonly EntityMap<T> _map = EntityMap<T>.Instance;
    public IReadOnlyList<RowScope> Scope { get; }
    internal WriteAuthorization(DataAuthorization authorization, Change<T> change)
    {
        _authorization = authorization;
        _operation = change.Kind switch
        {
            ChangeKind.Insert => DataOperation.Insert, ChangeKind.Update => DataOperation.Update,
            ChangeKind.Delete => DataOperation.Delete, _ => throw new PasseroAuthorizationException()
        };
        _read = authorization.Grant<T>(DataOperation.Read);
        _write = authorization.Grant<T>(_operation);
        Scope = _read.Scope.Concat(_write.Scope).ToArray();
        var assigned = change.Kind switch
        {
            ChangeKind.Insert => _map.Insertable,
            ChangeKind.Update => _map.UpdateProperties(change),
            _ => Array.Empty<PropertyInfo>()
        };
        if (_write.Members is { } members && assigned.Any(p => p != _map.Version && !members.Contains(p.Name)))
            throw new PasseroAuthorizationException();
        if (change.Kind != ChangeKind.Insert) CheckRow(change.Original ?? change.Item);
        if (change.Kind != ChangeKind.Delete) CheckRow(change.Item);
    }
    public void CheckRow(T item)
    {
        if (Scope.Any(s => !Equals(_map.GetValue(_map.Property(s.Property), item), s.Value)))
            throw new PasseroAuthorizationException();
    }
    private static bool Same(DataGrant a, DataGrant b) => a.AllRows == b.AllRows &&
        a.Scope.Count == b.Scope.Count && a.Scope.All(s => b.Scope.Contains(s)) &&
        ((a.Members is null && b.Members is null) || (a.Members is not null && b.Members is not null && a.Members.SequenceEqual(b.Members)));
    // Revalidate after the trusted interceptor's BeforeCommit hook, before the
    // transaction commit boundary. Policy changes cause rollback, not ambiguous commit.
    public void Recheck()
    {
        if (!Same(_read, _authorization.Grant<T>(DataOperation.Read)) ||
            !Same(_write, _authorization.Grant<T>(_operation)))
            throw new PasseroAuthorizationException();
    }
}

internal sealed class AuthorizationChecks
{
    private readonly List<Action> _checks = [];
    public void Add(Action check) => _checks.Add(check);
    public void Recheck() { foreach (var check in _checks) check(); }
}
