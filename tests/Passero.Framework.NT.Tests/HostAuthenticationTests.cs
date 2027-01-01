using System.Security.Claims;
using Passero.Framework.NT;
using Passero.Framework.NT.Authentication;
using Passero.Framework.NT.Authentication.AspNetCore;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

internal static class HostAuthenticationTests
{
    private static void Check(bool value, string name)
    {
        if (!value) throw new Exception("F21.4.8.5: " + name);
    }

    private static async Task Denied(Func<Task> action)
    {
        try { await action(); }
        catch (PasseroAuthorizationException) { return; }
        throw new Exception("F21.4.8.5 expected authorization denial");
    }

    private static ClaimsPrincipal Principal(int tenant, string role = "reader") =>
        new(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier,"user",ClaimValueTypes.String,"idp"),
            new Claim("tenant",tenant.ToString(),ClaimValueTypes.String,"idp"),
            new Claim(ClaimTypes.Role,role,ClaimValueTypes.String,"idp"),
            new Claim("groups","warehouse",ClaimValueTypes.String,"idp")
        ],"test"));

    private static readonly HostIdentityOptions Mapping = new(TenantClaimType: "tenant",
        GroupClaimType: "groups", RequiredIssuer: "idp");

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class RevokeBeforeCommit(HostAuthorizationScope scope) : IPersistenceInterceptor
    {
        public ValueTask BeforeCommitAsync(PersistenceOperation operation,CancellationToken ct)
        { scope.Revoke(); return ValueTask.CompletedTask; }
    }

    private sealed class SchemeService(AuthenticateResult result) : IAuthenticationService
    {
        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context,string? scheme) =>
            Task.FromResult(scheme == "trusted" ? result : AuthenticateResult.Fail("Wrong scheme"));
        public Task ChallengeAsync(HttpContext context,string? scheme,AuthenticationProperties? properties) => throw new NotSupportedException();
        public Task ForbidAsync(HttpContext context,string? scheme,AuthenticationProperties? properties) => throw new NotSupportedException();
        public Task SignInAsync(HttpContext context,string? scheme,ClaimsPrincipal principal,AuthenticationProperties? properties) => throw new NotSupportedException();
        public Task SignOutAsync(HttpContext context,string? scheme,AuthenticationProperties? properties) => throw new NotSupportedException();
    }

    internal static async Task RunProviderAsync(DatabaseOptions options, OrmEngine engine,int a,int b)
    {
        IRepositoryFactory Factory(DatabaseOptions o) => engine == OrmEngine.Dapper ? new DapperRepositoryFactory(o) : new EfRepositoryFactory(o);
        var catalog = new PermissionCatalog([
            new(HostPrincipalKind.Role,"reader","record.read",Issuer:"idp"),
            new(HostPrincipalKind.Role,"editor","record.read",Issuer:"idp"),
            new(HostPrincipalKind.Role,"editor","record.insert",Issuer:"idp"),
            new(HostPrincipalKind.Group,"warehouse","warehouse.open",TenantId:a.ToString(),Issuer:"idp"),
            new(HostPrincipalKind.User,"user","tenant.a",TenantId:a.ToString(),Issuer:"idp")
        ]);
        DataGrant Grant(HostIdentity id) => new(false,[new(nameof(CompositeRecord.Tenant),
            int.Parse(id.TenantId!,System.Globalization.CultureInfo.InvariantCulture))]);
        var sql = new SqlQuerySpec("SELECT 1", []);
        var policy = new PermissionAccessPolicy(catalog,[
            new(typeof(CompositeRecord),DataOperation.Read,"record.read",Grant),
            new(typeof(CompositeRecord),DataOperation.Insert,"record.insert",Grant)
        ],[new(typeof(SecurityProjection),"tenant.a",_ => [sql])]);
        var clock = new Clock();
        var expiry = clock.Now.AddHours(1);
        var principal = Principal(a);
        // Unauthenticated supplemental claims must not become grants.
        principal.AddIdentity(new ClaimsIdentity([new Claim(ClaimTypes.Role,"editor",ClaimValueTypes.String,"idp")]));
        using var reader = HostAuthorizationScope.Open(principal,policy,expiry,_ => true,Mapping,clock);
        using var editor = HostAuthorizationScope.Open(Principal(b,"editor"),policy,expiry,_ => true,Mapping,clock);
        Check(reader.Can("record.read") && !reader.Can("record.insert") && reader.Can("warehouse.open") &&
            reader.Can("tenant.a") && !editor.Can("tenant.a") && !editor.Can("warehouse.open") &&
            !reader.Can("Record.Read"),"exact scope, group, user and role mapping");
        ((ClaimsIdentity)principal.Identities.First()).AddClaim(new(ClaimTypes.Role,"editor",ClaimValueTypes.String,"idp"));
        Check(!reader.Can("record.insert"),"immutable snapshot");
        Check(reader.Authorization.Policy.GetGrant(editor.Context,typeof(CompositeRecord),DataOperation.Read) is null,
            "foreign authorization context");
        Check(ReferenceEquals(reader.Authorization.Policy.GetApprovedSql(reader.Context,typeof(SecurityProjection)).Single(),sql) &&
            editor.Authorization.Policy.GetApprovedSql(editor.Context,typeof(SecurityProjection)).Count == 0,"SQL approval identity");
        await Denied(() => Task.FromResult(HostAuthorizationScope.Open(new ClaimsPrincipal(new ClaimsIdentity()),policy,expiry,_ => true,Mapping,clock)));
        var ambiguous = Principal(a);
        ambiguous.AddIdentity((ClaimsIdentity)Principal(b).Identity!);
        await Denied(() => Task.FromResult(HostAuthorizationScope.Open(ambiguous,policy,expiry,_ => true,Mapping,clock)));
        var foreignIssuer = Principal(a);
        ((ClaimsIdentity)foreignIssuer.Identity!).AddClaim(new(ClaimTypes.Role,"editor",ClaimValueTypes.String,"other"));
        await Denied(() => Task.FromResult(HostAuthorizationScope.Open(foreignIssuer,policy,expiry,_ => true,Mapping,clock)));
        await Denied(() => Task.FromResult(reader.CreateSession(_ => Factory(options))));
        await using var aSession = reader.CreateSession(auth => Factory(options with { Authorization=auth }));
        await using var bSession = editor.CreateSession(auth => Factory(options with {
            Authorization=auth, PersistenceInterceptor=new RevokeBeforeCommit(editor) }));
        var ra = aSession.CreateRepository<CompositeRecord>();
        var rb = bSession.CreateRepository<CompositeRecord>();
        Check((await ra.QueryAsync(new())).Count == 2 && (await rb.QueryAsync(new())).Single().Tenant == b,
            "real repository tenant scope");
        await Denied(() => ra.ApplyAsync([new(ChangeKind.Insert,new() { Tenant=a,Code=95 })]));
        await Denied(() => rb.ApplyAsync([new(ChangeKind.Insert,new() { Tenant=a,Code=95 })]));
        await Denied(() => rb.ApplyAsync([new(ChangeKind.Insert,new() { Tenant=b,Code=95 })]));
        Check(!editor.IsActive,"precommit revocation");
        await Denied(() => rb.QueryAsync(new()));
        using var verify = HostAuthorizationScope.Open(Principal(b),policy,expiry,_ => true,Mapping,clock);
        await using var verification = verify.CreateSession(auth => Factory(options with { Authorization=auth }));
        Check((await verification.CreateRepository<CompositeRecord>().QueryAsync(new())).Count == 1,"no committed revoked write");

        bool current = true;
        using var revocable = HostAuthorizationScope.Open(Principal(a),policy,expiry,_ => current,Mapping,clock);
        current = false;
        Check(!revocable.Can("record.read"),"host revocation");
        current = true;
        Check(!revocable.Can("record.read"),"no resurrection");

        using var services = new ServiceCollection().AddSingleton<IAuthenticationService>(new SchemeService(
            AuthenticateResult.Success(new AuthenticationTicket(Principal(a),new AuthenticationProperties { ExpiresUtc=clock.Now.AddMinutes(1) },"trusted")))).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices=services,User=Principal(b,"editor") };
        await Denied(() => AuthenticatedRequest.OpenAsync(http,"other",policy,expiry,_ => true,Mapping,clock));
        using var requestScope = await AuthenticatedRequest.OpenAsync(http,"trusted",policy,expiry,_ => true,Mapping,clock);
        Check(requestScope.Identity.TenantId == a.ToString() && requestScope.ExpiresUtc == clock.Now.AddMinutes(1),"named scheme and ticket expiry");
        http.User = new ClaimsPrincipal();
        Check(requestScope.Can("record.read"),"no ambient HTTP identity");
        clock.Now = clock.Now.AddMinutes(1);
        Check(!requestScope.IsActive,"ticket expiry");
        clock.Now = expiry;
        await Denied(() => ra.QueryAsync(new()));
        await DevAuthenticationParityTests.RunAsync(options, engine, a, b);
        Console.WriteLine($"PASS F21.4.8.5 host authentication and authorization: {options.Provider}/{engine}");
    }
}
