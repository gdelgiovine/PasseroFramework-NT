using System.Security.Claims;

#if WISEJ
using PlatformEditSession = Passero.Framework.NT.Wisej.WisejEditSession;
namespace Passero.Framework.NT.Wisej;
#else
using PlatformEditSession = Passero.Framework.NT.WinFormsNT.WinFormsNtEditSession;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>One edit-window scope. All operations run on the owning
/// presentation context. The caller supplies the authenticated server principal, policy,
/// and an authorization-bound factory. No static or ambient user state.</summary>
#if WISEJ
public sealed class WisejEditSession : IAsyncDisposable
#else
public sealed class WinFormsNtEditSession : IAsyncDisposable
#endif
{
    private readonly List<IDisposable> _ui = [];
    private readonly CancellationTokenSource _closing = new();
    private Task? _active;
    private Task? _close;
    public PasseroSession Session { get; }
    public bool IsClosing => _close is not null;
    public bool IsRunning => _active is not null;
#if WISEJ
    private WisejEditSession(PasseroSession session) => Session = session;
#else
    private WinFormsNtEditSession(PasseroSession session) => Session = session;
#endif

    public static PlatformEditSession OpenAuthenticated(ClaimsPrincipal principal, IDataAuthorizationPolicy policy,
        Func<DataAuthorization, IRepositoryFactory> createFactory,
        string subjectClaimType = ClaimTypes.NameIdentifier, string? tenantClaimType = null)
    {
        ArgumentNullException.ThrowIfNull(principal);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(createFactory);
        ArgumentException.ThrowIfNullOrWhiteSpace(subjectClaimType);
        var identities = principal.Identities.Where(i => i.IsAuthenticated).ToArray();
        if (identities.Length != 1) throw new PasseroAuthorizationException();
        var identity = identities[0];
        var subject = UniqueClaim(identity, subjectClaimType);
        var tenant = tenantClaimType is null ? null : UniqueClaim(identity, tenantClaimType);
        var context = new PasseroSessionContext(Guid.NewGuid(), subject, tenant);
        return OpenAuthorized(new DataAuthorization(context, policy), createFactory);
    }

    /// <summary>Open a window using an existing trusted host authorization (including revocable scopes).
    /// The caller retains ownership of the authorization lifetime and factory.</summary>
    public static PlatformEditSession OpenAuthorized(DataAuthorization authorization,
        Func<DataAuthorization, IRepositoryFactory> createFactory)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        ArgumentNullException.ThrowIfNull(createFactory);
        var context = authorization.Identity;
        if (string.IsNullOrWhiteSpace(context.SubjectId)) throw new PasseroAuthorizationException();
        var factory = createFactory(authorization);
        if (factory is not IAuthorizationBoundFactory bound || bound.AuthorizationIdentity != context)
            throw new PasseroAuthorizationException();
        // Factory remains host-owned, the session owns its created repositories.
        return new(new PasseroSession(context, factory));
    }

    private static string UniqueClaim(ClaimsIdentity identity, string type)
    {
        var claims = identity.FindAll(type).Select(c => c.Value).Distinct(StringComparer.Ordinal).ToArray();
        if (claims.Length != 1 || string.IsNullOrWhiteSpace(claims[0])) throw new PasseroAuthorizationException();
        return claims[0];
    }

    /// <summary>Transfer ownership of an adapter (not its borrowed controls or ViewModel).
    /// Register dependencies first so the navigator detaches before validation and sources.</summary>
    public T Own<T>(T adapter) where T : class, IDisposable
    {
        ObjectDisposedException.ThrowIf(IsClosing, this);
        ArgumentNullException.ThrowIfNull(adapter);
        if (_ui.Any(x => ReferenceEquals(x, adapter))) throw new ArgumentException("Already owned.", nameof(adapter));
        _ui.Add(adapter);
        return adapter;
    }

    /// <summary>Serialize window actions and link report/query work to the edit-window lifetime.
    /// Await the returned task; do not close or reenter the scope inside an action.</summary>
    public async Task RunAsync(Func<CancellationToken, Task> action)
    {
        ObjectDisposedException.ThrowIf(IsClosing, this);
        ArgumentNullException.ThrowIfNull(action);
        if (_active is not null) throw new InvalidOperationException("The edit window is busy.");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _active = completion.Task;
        try { await action(_closing.Token); }
        finally { _active = null; completion.TrySetResult(); }
    }

    /// <summary>Cancel/await tracked work, detach UI adapters in reverse order,
    /// then asynchronously close the Core edit scope. Never implicitly save.</summary>
    public ValueTask DisposeAsync()
    {
        if (_close is not null) return new(_close);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _close = completion.Task;
        _ = CloseAsync(completion);
        return new(_close);
    }

    private async Task CloseAsync(TaskCompletionSource completion)
    {
        var errors = new List<Exception>();
        try { _closing.Cancel(); } catch (Exception ex) { errors.Add(ex); }
        if (_active is { } pending) await pending;
        for (int i = _ui.Count - 1; i >= 0; i--)
            try { _ui[i].Dispose(); } catch (Exception ex) { errors.Add(ex); }
        _ui.Clear();
        try { await Session.DisposeAsync(); } catch (Exception ex) { errors.Add(ex); }
        _closing.Dispose();
        if (errors.Count == 0) completion.TrySetResult();
        #if WISEJ
        else completion.TrySetException(new AggregateException("The Wisej edit window could not close cleanly.", errors));
#else
        else completion.TrySetException(new AggregateException("The WinForms-NT edit window could not close cleanly.", errors));
#endif
    }
}
