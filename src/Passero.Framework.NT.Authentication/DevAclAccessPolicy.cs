// Adapted from DEV SecurityComposition.cs: ClaimsSecurityPrincipalProvider,
// ModelAuthorizationPolicy and JsonSecurityServiceFactory, against the NT F16 grant boundary.
namespace Passero.Framework.NT.Authentication;

public sealed class ClaimsSecurityPrincipalProvider(HostIdentity identity) : ISecurityPrincipalProvider
{
    public IEnumerable<string> GetEffectivePrincipalIds()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            WellKnownPrincipalIds.Everyone, AuthenticationBuiltinIds.AuthenticatedRole, "user:" + identity.SubjectId
        };
        foreach (var role in identity.Roles) ids.Add(Prefix("role:", role));
        foreach (var group in identity.Groups) ids.Add(Prefix("group:", group));
        if (ids.Contains(AuthenticationBuiltinIds.AdministratorRole)) ids.Add(WellKnownPrincipalIds.Administrators);
        return ids.ToArray();
    }
    private static string Prefix(string prefix, string value) =>
        value.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) ? value : prefix + value;
}

/// <summary>Port of DEV's reusable model authorization contract; absence of a service denies.</summary>
public sealed class ModelAuthorizationPolicy(Type modelType,Type? viewModelType,Func<ISecurityService?> getService)
{
    public Type ModelType { get; } = modelType ?? throw new ArgumentNullException(nameof(modelType));
    public Type? ViewModelType { get; } = viewModelType;
    public void Demand(AccessPermission permission) =>
        SecurityAuthorization.DemandRepositoryOperation(getService() ?? UnavailableSecurityService.Instance,
            ModelType,ViewModelType,permission);
    public bool Can(AccessPermission permission)
    {
        try { Demand(permission); return true; } catch (Exception) { return false; }
    }
}

public static class JsonSecurityServiceFactory
{
    private sealed class PrincipalAcl(JsonAccessControlListProvider provider,string? principal) : IAccessControlListProvider
    {
        public AccessControlList GetAccessControlList(SecurityScope scope,string resourceId) =>
            provider.GetAccessControlListForPrincipal(scope,resourceId,principal);
    }
    private sealed class AnonymousPrincipal : ISecurityPrincipalProvider
    {
        public IEnumerable<string> GetEffectivePrincipalIds() =>
            [WellKnownPrincipalIds.Everyone,AuthenticationBuiltinIds.AnonymousRole];
    }
    public static ISecurityService Create(HostIdentity identity,JsonAccessControlListProvider provider) =>
        new AccessControlSecurityService(new ClaimsSecurityPrincipalProvider(identity),
            new PrincipalAcl(provider,"user:"+identity.SubjectId));

    /// <summary>Optional public UI/resource hints only; no authenticated NT repository scope is created.</summary>
    public static ISecurityService CreateAnonymous(JsonAccessControlListProvider provider) =>
        new AccessControlSecurityService(new AnonymousPrincipal(),new PrincipalAcl(provider,null));
}

/// <summary>DEV ACL scope and resource mapped to a named UI/application permission.</summary>
public sealed record DevPermissionRule(string Permission, SecurityScope Scope, string ResourceId,
    AccessPermission Access = AccessPermission.Execute);

/// <summary>Explicit row/field filter remains mandatory even if the DEV ACL allows the operation.
/// Supply DEV resource identifiers if the NT type names differ during migration.</summary>
public sealed record DevDataRule(Type Model, DataOperation Operation, Func<HostIdentity,DataGrant?> Grant,
    string? ModelResourceId = null, string? RepositoryResourceId = null, string? ViewModelResourceId = null);

public sealed record DevSqlRule(Type Projection, string Permission, Func<HostIdentity,IReadOnlyList<SqlQuerySpec>> Queries);

/// <summary>One trusted issuer and optional tenant per ACL policy. No cross-issuer username linking.
/// DEV deny-overrides ACLs authorize; only explicit NT grants determine visible rows and members.</summary>
public sealed class DevAclAccessPolicy : IHostAccessPolicy
{
    private readonly JsonAccessControlListProvider acl;
    private readonly string issuer;
    private readonly string? tenantId;
    private readonly Dictionary<string,DevPermissionRule> permissions;
    private readonly Dictionary<(Type,DataOperation),DevDataRule> data;
    private readonly Dictionary<Type,DevSqlRule> sql;

    public DevAclAccessPolicy(JsonAccessControlListProvider acl, string issuer,
        IEnumerable<DevPermissionRule> permissions, IEnumerable<DevDataRule> dataRules,
        IEnumerable<DevSqlRule>? sqlRules = null, string? tenantId = null)
    {
        this.acl = acl ?? throw new ArgumentNullException(nameof(acl));
        ArgumentException.ThrowIfNullOrWhiteSpace(issuer);
        this.issuer = issuer;
        this.tenantId = tenantId;
        this.permissions = permissions.ToDictionary(x => x.Permission,StringComparer.Ordinal);
        data = dataRules.ToDictionary(x => (x.Model,x.Operation));
        sql = (sqlRules ?? []).ToDictionary(x => x.Projection);
        foreach (var rule in this.permissions.Values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(rule.Permission);
            ArgumentException.ThrowIfNullOrWhiteSpace(rule.ResourceId);
            if (!Enum.IsDefined(rule.Scope) || rule.Access == AccessPermission.None ||
                (rule.Access & ~AccessPermission.FullControl) != 0) throw new ArgumentException("Invalid DEV permission.");
        }
        foreach (var rule in data.Values)
        {
            ArgumentNullException.ThrowIfNull(rule.Model);
            ArgumentNullException.ThrowIfNull(rule.Grant);
            if (!Enum.IsDefined(rule.Operation) || rule.Operation == DataOperation.SqlRead)
                throw new ArgumentException("Invalid DEV data operation.");
        }
        foreach (var rule in sql.Values)
        {
            ArgumentNullException.ThrowIfNull(rule.Projection);
            ArgumentNullException.ThrowIfNull(rule.Queries);
            if (!this.permissions.ContainsKey(rule.Permission)) throw new ArgumentException("Unknown SQL permission.");
        }
    }

    private bool InScope(HostIdentity identity) => identity.Issuer == issuer &&
        (tenantId is null || tenantId == identity.TenantId);

    private bool Allows(HostIdentity identity, SecurityScope scope, string resource, AccessPermission access)
    {
        if (!InScope(identity)) return false;
        return JsonSecurityServiceFactory.Create(identity,acl).IsAllowed(scope,resource,access);
    }

    public bool AllowsPermission(HostIdentity identity, string permission) =>
        permissions.TryGetValue(permission,out var rule) && Allows(identity,rule.Scope,rule.ResourceId,rule.Access);

    public DataGrant? GetGrant(HostIdentity identity, Type model, DataOperation operation)
    {
        if (!data.TryGetValue((model,operation),out var rule)) return null;
        var access = operation switch {
            DataOperation.Read => AccessPermission.Read, DataOperation.Insert => AccessPermission.Insert,
            DataOperation.Update => AccessPermission.Write, DataOperation.Delete => AccessPermission.Delete,
            _ => AccessPermission.None };
        var resource = SecurityAuthorization.GetResourceId(model);
        return access != AccessPermission.None &&
            Allows(identity,SecurityScope.Model,rule.ModelResourceId ?? resource,access) &&
            Allows(identity,SecurityScope.Repository,rule.RepositoryResourceId ?? resource,access) &&
            (rule.ViewModelResourceId == null || Allows(identity,SecurityScope.ViewModel,rule.ViewModelResourceId,access))
            ? rule.Grant(identity) : null;
    }

    public IReadOnlyList<SqlQuerySpec> GetApprovedSql(HostIdentity identity, Type projection) =>
        sql.TryGetValue(projection,out var rule) && AllowsPermission(identity,rule.Permission)
            ? rule.Queries(identity) ?? [] : [];
}

/// <summary>Administration facade; UI must never receive the raw trusted store.
/// Every read and mutation is permission-checked even if the UI is bypassed.</summary>
public sealed class AuthorizedAuthenticationUserStore(IAuthenticationUserStore store, HostAuthorizationScope scope,
    string permission = "security.admin")
{
    private void Demand() => scope.Demand(permission);
    public IReadOnlyList<AuthenticationUserInfo> GetUsers() { Demand(); return store.GetUsers(); }
    public AuthenticationUserInfo? GetUser(string id) { Demand(); return store.GetUser(id); }
    public IReadOnlyList<SecurityRoleDefinition> GetRoles() { Demand(); return store.GetRoles(); }
    public IReadOnlyList<SecurityGroupDefinition> GetGroups() { Demand(); return store.GetGroups(); }
    public void SaveUser(AuthenticationUserInfo user) { Demand(); store.SaveUser(user); }
    public void SetUserStatus(string id,bool enabled,bool locked) { Demand(); store.SetUserStatus(id,enabled,locked); }
    public void SetUserRoles(string id,IEnumerable<string> roles) { Demand(); store.SetUserRoles(id,roles); }
    public void SetUserGroups(string id,IEnumerable<string> groups) { Demand(); store.SetUserGroups(id,groups); }
    public void SetUserPassword(string id,string password) { Demand(); store.SetUserPassword(id,password); }
    public bool DeleteUser(string id) { Demand(); return store.DeleteUser(id); }
    public void SaveRole(SecurityRoleDefinition role) { Demand(); store.SaveRole(role); }
    public bool DeleteRole(string id) { Demand(); return store.DeleteRole(id); }
    public void SaveGroup(SecurityGroupDefinition group) { Demand(); store.SaveGroup(group); }
    public bool DeleteGroup(string id) { Demand(); return store.DeleteGroup(id); }
}
