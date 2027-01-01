using System.Security.Claims;

namespace Passero.Framework.NT.Authentication;

/// <summary>Claim mappings for a principal already authenticated by a trusted host.
/// A configured tenant is mandatory. Never pass a principal constructed from a client payload.</summary>
public sealed record HostIdentityOptions(string SubjectClaimType = ClaimTypes.NameIdentifier,
    string? TenantClaimType = null, string? GroupClaimType = null, string? RequiredIssuer = null,
    string? RoleClaimType = null);

/// <summary>Immutable copy of one authenticated identity; no retained principal, token or ambient context.</summary>
public sealed class HostIdentity
{
    private HostIdentity(string subject, string? tenant, string issuer, string authenticationType,
        string[] roles, string[] groups)
    {
        SubjectId = subject; TenantId = tenant; Issuer = issuer; AuthenticationType = authenticationType;
        Roles = Array.AsReadOnly(roles); Groups = Array.AsReadOnly(groups);
    }
    public string SubjectId { get; }
    public string? TenantId { get; }
    public string Issuer { get; }
    public string AuthenticationType { get; }
    public IReadOnlyList<string> Roles { get; }
    public IReadOnlyList<string> Groups { get; }

    public static HostIdentity FromAuthenticatedPrincipal(ClaimsPrincipal principal, HostIdentityOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(principal);
        options ??= new();
        ArgumentException.ThrowIfNullOrWhiteSpace(options.SubjectClaimType);
        if (options.TenantClaimType is not null) ArgumentException.ThrowIfNullOrWhiteSpace(options.TenantClaimType);
        if (options.GroupClaimType is not null) ArgumentException.ThrowIfNullOrWhiteSpace(options.GroupClaimType);
        if (options.RoleClaimType is not null) ArgumentException.ThrowIfNullOrWhiteSpace(options.RoleClaimType);
        if (options.RequiredIssuer is not null) ArgumentException.ThrowIfNullOrWhiteSpace(options.RequiredIssuer);
        var identities = principal.Identities.Where(i => i.IsAuthenticated).ToArray();
        if (identities.Length != 1) throw new PasseroAuthorizationException();
        var identity = identities[0];
        var subjectClaims = identity.Claims.Where(c => c.Type == options.SubjectClaimType)
            .Select(c => (c.Value,c.Issuer)).Distinct().Take(2).ToArray();
        if (subjectClaims.Length != 1) throw new PasseroAuthorizationException();
        var (subject, issuer) = subjectClaims[0];
        Validate(subject); Validate(issuer); Validate(identity.AuthenticationType!);
        if (options.RequiredIssuer is not null && options.RequiredIssuer != issuer)
            throw new PasseroAuthorizationException();

        string[] Values(string type)
        {
            // Only claims from the selected authenticated identity and the subject issuer.
            var values = new HashSet<string>(StringComparer.Ordinal);
            foreach (var claim in identity.Claims.Where(c => c.Type == type))
            {
                if (claim.Issuer != issuer) throw new PasseroAuthorizationException();
                Validate(claim.Value);
                values.Add(claim.Value);
                if (values.Count > 256) throw new PasseroAuthorizationException();
            }
            return values.Order(StringComparer.Ordinal).ToArray();
        }

        string? tenant = null;
        if (options.TenantClaimType is { } tenantType)
        {
            var values = Values(tenantType);
            if (values.Length != 1) throw new PasseroAuthorizationException();
            tenant = values[0];
        }
        var roles = Values(options.RoleClaimType ?? identity.RoleClaimType);
        var groups = options.GroupClaimType is { } groupType ? Values(groupType) : Array.Empty<string>();
        return new(subject,tenant,issuer,identity.AuthenticationType!,roles,groups);
    }

    private static void Validate(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 512 || value.Any(char.IsControl))
            throw new PasseroAuthorizationException();
    }

    public override string ToString() => "HostIdentity [redacted]";
}
