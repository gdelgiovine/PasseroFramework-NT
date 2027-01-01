// DEV JwtProtectedPreWisejCommandHandler and JwtUrlAuthenticationMiddleware migrated to named schemes.
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Passero.Framework.NT.Authentication.AspNetCore;

public static class JwtRequestAuthorization
{
    private static bool HasBearer(HttpContext context)
    {
        var header = context.Request.Headers.Authorization;
        return header.Count == 1 && header[0] is { } value &&
            value.StartsWith("Bearer ",StringComparison.OrdinalIgnoreCase) && value.Length > 7;
    }

    private static DateTimeOffset Expiry(AuthenticateResult result)
    {
        var exp = result.Principal?.FindFirst("exp")?.Value;
        if (!long.TryParse(exp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            throw new PasseroAuthorizationException();
        DateTimeOffset expiry;
        try { expiry = DateTimeOffset.FromUnixTimeSeconds(seconds); }
        catch (ArgumentOutOfRangeException) { throw new PasseroAuthorizationException(); }
        if (result.Properties?.ExpiresUtc is { } ticket && ticket < expiry) expiry = ticket;
        if (expiry <= DateTimeOffset.UtcNow) throw new PasseroAuthorizationException();
        return expiry;
    }

    private static async Task<(AuthenticateResult Result, HostIdentity Identity, DateTimeOffset Expiry,string? Payload)> ValidateAsync(
        HttpContext context,string bearerScheme,string? payloadScheme,HostIdentityOptions mapping)
    {
        if (!context.Request.IsHttps || !HasBearer(context)) throw new PasseroAuthorizationException();
        context.RequestAborted.ThrowIfCancellationRequested();
        var result = await context.AuthenticateAsync(bearerScheme);
        if (!result.Succeeded || result.Principal is null) throw new PasseroAuthorizationException();
        var identity = HostIdentity.FromAuthenticatedPrincipal(result.Principal,mapping);
        var expires = Expiry(result);
        string? payload = null;
        if (context.Request.Headers.ContainsKey("X-Payload-Token"))
        {
            if (string.IsNullOrWhiteSpace(payloadScheme) || payloadScheme == bearerScheme) throw new PasseroAuthorizationException();
            var token = await context.AuthenticateAsync(payloadScheme);
            if (!token.Succeeded || token.Principal is null) throw new PasseroAuthorizationException();
            var owner = HostIdentity.FromAuthenticatedPrincipal(token.Principal,mapping);
            if (owner.SubjectId != identity.SubjectId || owner.Issuer != identity.Issuer || owner.TenantId != identity.TenantId)
                throw new PasseroAuthorizationException();
            var payloadExpiry = Expiry(token);
            if (payloadExpiry < expires) expires = payloadExpiry;
            payload = token.Principal.FindFirst("payload")?.Value;
        }
        context.RequestAborted.ThrowIfCancellationRequested();
        return (result,identity,expires,payload);
    }

    /// <summary>REST command handler with request-local scope; never signs into a browser or accepts cookies.
    /// Register the resulting delegate on arbitrary ASP.NET Core routes before Wisej dispatch.</summary>
    public static RequestDelegate Protect(Func<HostIdentity,IHostAccessPolicy> policy,
        Func<HostIdentity,bool> isCurrent, Func<HttpContext,HostAuthorizationScope,string?,Task> handler,
        HostIdentityOptions mapping, string bearerScheme = DevAuthenticationExtensions.BearerScheme,
        string? payloadScheme = DevAuthenticationExtensions.PayloadScheme)
    {
        return async context =>
        {
            HostAuthorizationScope scope;
            string? payload;
            try
            {
                var validated = await ValidateAsync(context,bearerScheme,payloadScheme,mapping);
                scope = HostAuthorizationScope.Open(validated.Result.Principal!,policy(validated.Identity),validated.Expiry,isCurrent,mapping);
                payload = validated.Payload;
            }
            catch (PasseroAuthorizationException) { context.Response.StatusCode = 401; return; }
            using (scope)
            {
                try { await handler(context,scope,payload); }
                catch (PasseroAuthorizationException) when (!context.Response.HasStarted) { context.Response.StatusCode = 403; }
            }
        };
    }

    /// <summary>Interactive DEV URL bootstrap, before UseWisej and after REST routing.
    /// Only explicitly selected HTTPS GET navigation; no bearer => normal cookie/login flow.
    /// Host must configure a server-side revalidation and logout policy for the issued cookie.</summary>
    public static IApplicationBuilder UsePasseroJwtUrls(this IApplicationBuilder app,
        Func<HttpContext,bool> isInteractiveUrl, HostIdentityOptions mapping,
        Func<HostIdentity,bool> isCurrent,
        string bearerScheme = DevAuthenticationExtensions.BearerScheme,
        string cookieScheme = DevAuthenticationExtensions.CookieScheme,
        string? payloadScheme = DevAuthenticationExtensions.PayloadScheme)
    {
        ArgumentNullException.ThrowIfNull(isInteractiveUrl);
        ArgumentNullException.ThrowIfNull(mapping);
        ArgumentNullException.ThrowIfNull(isCurrent);
        return app.Use(next => async context =>
        {
            if (!isInteractiveUrl(context) || !context.Request.Headers.ContainsKey("Authorization"))
            { await next(context); return; }
            if (!HttpMethods.IsGet(context.Request.Method))
            { context.Response.StatusCode = 405; return; }
            try
            {
                var validated = await ValidateAsync(context,bearerScheme,payloadScheme,mapping);
                if (!isCurrent(validated.Identity)) throw new PasseroAuthorizationException();
                var authenticated = validated.Result.Principal!.Identities.Single(i => i.IsAuthenticated);
                var roleType = mapping.RoleClaimType ?? authenticated.RoleClaimType;
                var claims = authenticated.Claims.Where(c => c.Type == mapping.SubjectClaimType ||
                    c.Type == roleType || c.Type == mapping.TenantClaimType || c.Type == mapping.GroupClaimType).ToList();
                var now = DateTimeOffset.UtcNow;
                var expires = validated.Expiry < now.AddMinutes(30) ? validated.Expiry : now.AddMinutes(30);
                if (expires <= now) throw new PasseroAuthorizationException();
                var principal = new ClaimsPrincipal(new ClaimsIdentity(claims,cookieScheme,mapping.SubjectClaimType,roleType));
                await context.SignInAsync(cookieScheme,principal,new AuthenticationProperties
                { IssuedUtc = now, ExpiresUtc = expires, IsPersistent = false, AllowRefresh = false });
                context.User = principal;
                context.Response.Headers.CacheControl = "no-store";
            }
            catch (PasseroAuthorizationException) { context.Response.StatusCode = 401; return; }
            await next(context);
        });
    }
}
