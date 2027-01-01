// DEV Startup.cs and JwtAuthenticationOptions functionality, using ASP.NET Core's supported handlers.
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Passero.Framework.NT.Authentication.AspNetCore;

public static class DevAuthenticationExtensions
{
    // Use fixed, explicitly named schemes; other host authentication remains unchanged.
    public const string CookieScheme = "Passero.Cookie";
    public const string BearerScheme = "Passero.Bearer";
    public const string PayloadScheme = "Passero.Payload";

    public static AuthenticationBuilder AddPasseroCookie(this AuthenticationBuilder builder, string scheme = CookieScheme)
    {
        return builder.AddCookie(scheme, options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.SlidingExpiration = false;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        });
    }

    /// <summary>DEV JWT configuration: one known issuer, audience and HMAC or certificate key.
    /// No issuance, raw-token retention or implicit cookie fallback. Read secrets from host configuration.</summary>
    public static AuthenticationBuilder AddPasseroJwt(this AuthenticationBuilder builder, string issuer,
        string audience, string? secretKey = null, X509Certificate2? certificate = null,
        string bearerScheme = BearerScheme, string? payloadScheme = PayloadScheme)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issuer);
        ArgumentException.ThrowIfNullOrWhiteSpace(audience);
        if (certificate is null && (string.IsNullOrWhiteSpace(secretKey) || Encoding.UTF8.GetByteCount(secretKey) < 32))
            throw new ArgumentException("A signing certificate or a secret of at least 32 bytes is required.");
        if (certificate is not null && secretKey is not null) throw new ArgumentException("Configure exactly one signing key.");
        SecurityKey key = certificate is null ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey!)) : new X509SecurityKey(certificate);
        void Configure(JwtBearerOptions options)
        {
            options.MapInboundClaims = false;
            options.SaveToken = false;
            options.RequireHttpsMetadata = true;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = audience,
                ValidateIssuerSigningKey = true, IssuerSigningKey = key, RequireSignedTokens = true,
                ValidateLifetime = true, RequireExpirationTime = true, ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [certificate is null ? SecurityAlgorithms.HmacSha256 : SecurityAlgorithms.RsaSha256],
                NameClaimType = "sub", RoleClaimType = "role"
            };
        }
        builder.AddJwtBearer(bearerScheme, Configure);
        if (payloadScheme is not null)
            builder.AddJwtBearer(payloadScheme, options =>
            {
                Configure(options);
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var header = context.Request.Headers["X-Payload-Token"];
                        if (header.Count != 1 || string.IsNullOrWhiteSpace(header[0])) context.NoResult();
                        else context.Token = header[0];
                        return Task.CompletedTask;
                    }
                };
            });
        return builder;
    }

    /// <summary>Use Microsoft tenant-specific authority or Google's OIDC authority with registered credentials.
    /// Provider configuration is supplied by the host; never embed credentials in source.</summary>
    public static AuthenticationBuilder AddPasseroOidc(this AuthenticationBuilder builder, string scheme,
        string authority, string clientId, string clientSecret, PathString callbackPath,
        string cookieScheme = CookieScheme)
    {
        if (!Uri.TryCreate(authority,UriKind.Absolute,out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("HTTPS authority required.",nameof(authority));
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientSecret);
        return builder.AddOpenIdConnect(scheme,options =>
        {
            options.SignInScheme = cookieScheme;
            options.Authority = authority;
            options.ClientId = clientId;
            options.ClientSecret = clientSecret;
            options.CallbackPath = callbackPath;
            options.ResponseType = "code";
            options.UsePkce = true;
            options.UseTokenLifetime = true;
            options.MapInboundClaims = false;
            options.SaveTokens = false;
            options.RequireHttpsMetadata = true;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
        });
    }
}
