using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace Passero.Framework.NT.Authentication.AspNetCore;

/// <summary>Authenticates a named, host-configured scheme (cookie, bearer, Windows, etc.).
/// No fallback to another scheme or HttpContext.User. No token parsing or credential storage.</summary>
public static class AuthenticatedRequest
{
    public static async Task<HostAuthorizationScope> OpenAsync(HttpContext context, string scheme,
        IHostAccessPolicy policy, DateTimeOffset sessionLimitUtc, Func<HostIdentity,bool> isCurrent,
        HostIdentityOptions? options = null, TimeProvider? clock = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(scheme);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(isCurrent);
        cancellationToken.ThrowIfCancellationRequested();
        context.RequestAborted.ThrowIfCancellationRequested();
        var result = await context.AuthenticateAsync(scheme);
        cancellationToken.ThrowIfCancellationRequested();
        context.RequestAborted.ThrowIfCancellationRequested();
        if (!result.Succeeded || result.Principal is null) throw new PasseroAuthorizationException();
        var expiry = result.Properties?.ExpiresUtc is { } ticketExpiry && ticketExpiry < sessionLimitUtc
            ? ticketExpiry : sessionLimitUtc;
        // The returned scope copies claims; never captures context or authentication ticket.
        return HostAuthorizationScope.Open(result.Principal,policy,expiry,isCurrent,options,clock);
    }
}
