using System.Security.Claims;

namespace Passero.Framework.NT.Authentication;

/// <summary>One immutable subject/tenant session with an absolute expiration and mandatory
/// trusted host revalidation. Dispose/revoke on logout, identity switch or window lifetime end.
/// The callback must be thread-safe and use server-owned identity state, not an ambient HTTP context.</summary>
public sealed class HostAuthorizationScope : IDataAuthorizationPolicy, IDisposable
{
    private readonly IHostAccessPolicy policy;
    private readonly Func<HostIdentity,bool> isCurrent;
    private readonly TimeProvider clock;
    private int revoked;

    private HostAuthorizationScope(HostIdentity identity, IHostAccessPolicy policy,
        DateTimeOffset expiresUtc, Func<HostIdentity,bool> isCurrent, TimeProvider clock)
    {
        Identity = identity;
        this.policy = policy;
        this.isCurrent = isCurrent;
        this.clock = clock;
        ExpiresUtc = expiresUtc;
        Context = new(Guid.NewGuid(),identity.SubjectId,identity.TenantId);
        Authorization = new(Context,this);
    }

    public HostIdentity Identity { get; }
    public PasseroSessionContext Context { get; }
    public DataAuthorization Authorization { get; }
    public DateTimeOffset ExpiresUtc { get; }

    public static HostAuthorizationScope Open(ClaimsPrincipal trustedPrincipal, IHostAccessPolicy policy,
        DateTimeOffset expiresUtc, Func<HostIdentity,bool> isCurrent,
        HostIdentityOptions? options = null, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(isCurrent);
        var scope = new HostAuthorizationScope(HostIdentity.FromAuthenticatedPrincipal(trustedPrincipal,options),
            policy,expiresUtc,isCurrent,clock ?? TimeProvider.System);
        if (!scope.IsActive) throw new PasseroAuthorizationException();
        return scope;
    }

    /// <summary>Failure, expiry or revocation permanently invalidates this scope. Open a new
    /// authenticated scope after sign-in or permission changes; no implicit reactivation.</summary>
    public bool IsActive
    {
        get
        {
            if (Volatile.Read(ref revoked) != 0) return false;
            try
            {
                if (clock.GetUtcNow() < ExpiresUtc && isCurrent(Identity) &&
                    clock.GetUtcNow() < ExpiresUtc && Volatile.Read(ref revoked) == 0) return true;
            }
            catch (Exception) { /* authorization boundary fails closed */ }
            Revoke();
            return false;
        }
    }

    public void Revoke() => Interlocked.Exchange(ref revoked,1);
    public void Dispose() => Revoke();

    public bool Can(string permission)
    {
        if (!IsActive) return false;
        try { return policy.AllowsPermission(Identity,permission) && IsActive; }
        catch (Exception) { return false; }
    }

    public void Demand(string permission)
    {
        if (!Can(permission)) throw new PasseroAuthorizationException();
    }

    DataGrant? IDataAuthorizationPolicy.GetGrant(PasseroSessionContext identity, Type model, DataOperation operation)
    {
        if (identity != Context || !IsActive) return null;
        try
        {
            var grant = policy.GetGrant(Identity,model,operation);
            return IsActive ? grant : null;
        }
        catch (Exception) { return null; }
    }

    IReadOnlyList<SqlQuerySpec> IDataAuthorizationPolicy.GetApprovedSql(PasseroSessionContext identity, Type projection)
    {
        if (identity != Context || !IsActive) return [];
        try
        {
            var queries = policy.GetApprovedSql(Identity,projection)?.ToArray() ?? [];
            return IsActive ? Array.AsReadOnly(queries) : [];
        }
        catch (Exception) { return []; }
    }

    /// <summary>The host owns the factory and this scope; the returned session owns its editors/repositories.
    /// Use a fresh authorization-bound factory. Revocation does not automatically close UI or erase delivered data.</summary>
    public PasseroSession CreateSession(Func<DataAuthorization,IRepositoryFactory> createFactory)
    {
        ArgumentNullException.ThrowIfNull(createFactory);
        if (!IsActive) throw new PasseroAuthorizationException();
        var factory = createFactory(Authorization);
        if (factory is not IAuthorizationBoundFactory bound || bound.AuthorizationIdentity != Context || !IsActive)
            throw new PasseroAuthorizationException();
        return new(Context,factory);
    }
}
