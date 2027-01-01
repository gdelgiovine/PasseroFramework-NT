namespace Passero.Framework.NT.Authentication;

public enum HostPrincipalKind { User, Role, Group }

/// <summary>Explicit, ordinal permission assignment. Optional tenant / issuer narrow the assignment.
/// No implicit administrator, wildcard, or client-provided permission grant.</summary>
public sealed record PermissionAssignment(HostPrincipalKind Kind, string Principal, string Permission,
    string? TenantId = null, string? Issuer = null);

public sealed class PermissionCatalog
{
    private readonly PermissionAssignment[] assignments;

    public PermissionCatalog(IEnumerable<PermissionAssignment> assignments)
    {
        ArgumentNullException.ThrowIfNull(assignments);
        this.assignments = assignments.ToArray();
        foreach (var item in this.assignments)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (!Enum.IsDefined(item.Kind)) throw new ArgumentOutOfRangeException(nameof(assignments));
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Principal);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Permission);
            if (item.TenantId is not null) ArgumentException.ThrowIfNullOrWhiteSpace(item.TenantId);
            if (item.Issuer is not null) ArgumentException.ThrowIfNullOrWhiteSpace(item.Issuer);
        }
    }

    public bool Allows(HostIdentity identity, string permission)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (string.IsNullOrWhiteSpace(permission)) return false;
        return assignments.Any(a => a.Permission == permission &&
            (a.TenantId is null || a.TenantId == identity.TenantId) &&
            (a.Issuer is null || a.Issuer == identity.Issuer) &&
            (a.Kind switch
            {
                HostPrincipalKind.User => a.Principal == identity.SubjectId,
                HostPrincipalKind.Role => identity.Roles.Contains(a.Principal,StringComparer.Ordinal),
                HostPrincipalKind.Group => identity.Groups.Contains(a.Principal,StringComparer.Ordinal),
                _ => false
            }));
    }
}

public interface IHostAccessPolicy
{
    bool AllowsPermission(HostIdentity identity, string permission);
    DataGrant? GetGrant(HostIdentity identity, Type model, DataOperation operation);
    IReadOnlyList<SqlQuerySpec> GetApprovedSql(HostIdentity identity, Type projection) => [];
}

/// <summary>One unambiguous grant for a mapped model and operation, only after an explicit permission.
/// The grant delegate must enforce any mandatory tenant / ownership row scope.</summary>
public sealed record HostDataRule(Type Model, DataOperation Operation, string Permission,
    Func<HostIdentity,DataGrant?> Grant);

/// <summary>Trusted host returns final, already scoped query objects, never caller supplied SQL.</summary>
public sealed record HostSqlRule(Type Projection, string Permission,
    Func<HostIdentity,IReadOnlyList<SqlQuerySpec>> ApprovedQueries);

public sealed class PermissionAccessPolicy : IHostAccessPolicy
{
    private readonly PermissionCatalog permissions;
    private readonly Dictionary<(Type,DataOperation),HostDataRule> data = [];
    private readonly Dictionary<Type,HostSqlRule> sql = [];

    public PermissionAccessPolicy(PermissionCatalog permissions, IEnumerable<HostDataRule> dataRules,
        IEnumerable<HostSqlRule>? sqlRules = null)
    {
        this.permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
        ArgumentNullException.ThrowIfNull(dataRules);
        foreach (var rule in dataRules)
        {
            ArgumentNullException.ThrowIfNull(rule);
            ArgumentNullException.ThrowIfNull(rule.Model);
            ArgumentNullException.ThrowIfNull(rule.Grant);
            ArgumentException.ThrowIfNullOrWhiteSpace(rule.Permission);
            if (!Enum.IsDefined(rule.Operation) || rule.Operation == DataOperation.SqlRead ||
                !data.TryAdd((rule.Model,rule.Operation),rule))
                throw new ArgumentException("Invalid or duplicate model operation rule.",nameof(dataRules));
        }
        foreach (var rule in sqlRules ?? [])
        {
            ArgumentNullException.ThrowIfNull(rule);
            ArgumentNullException.ThrowIfNull(rule.Projection);
            ArgumentNullException.ThrowIfNull(rule.ApprovedQueries);
            ArgumentException.ThrowIfNullOrWhiteSpace(rule.Permission);
            if (!sql.TryAdd(rule.Projection,rule))
                throw new ArgumentException("Duplicate SQL projection rule.",nameof(sqlRules));
        }
    }

    public bool AllowsPermission(HostIdentity identity, string permission) => permissions.Allows(identity,permission);

    public DataGrant? GetGrant(HostIdentity identity, Type model, DataOperation operation) =>
        data.TryGetValue((model,operation),out var rule) && AllowsPermission(identity,rule.Permission)
            ? rule.Grant(identity) : null;

    public IReadOnlyList<SqlQuerySpec> GetApprovedSql(HostIdentity identity, Type projection) =>
        sql.TryGetValue(projection,out var rule) && AllowsPermission(identity,rule.Permission)
            ? rule.ApprovedQueries(identity) ?? [] : [];
}
