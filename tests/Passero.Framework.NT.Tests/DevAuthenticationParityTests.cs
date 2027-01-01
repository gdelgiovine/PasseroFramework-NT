using System.Security.Cryptography;
using System.Text;
using Passero.Framework.NT;
using Passero.Framework.NT.Authentication;
using Passero.Framework.NT.Authentication.AspNetCore;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;
using Passero.Framework.NT.Sample;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

internal static class DevAuthenticationParityTests
{
    private static void Check(bool value,string label)
    { if (!value) throw new Exception("DEV security parity: " + label); }
    private static void Denied(Action action)
    {
        try { action(); } catch (PasseroAuthorizationException) { return; }
        throw new Exception("Expected access denied");
    }
    private static async Task DeniedAsync(Func<Task> action)
    {
        try { await action(); } catch (PasseroAuthorizationException) { return; }
        throw new Exception("Expected access denied");
    }

    internal static async Task RunAsync(DatabaseOptions options,OrmEngine engine,int a,int b)
    {
        string dir=Path.Combine(Path.GetTempPath(),"passero-security-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string users=Path.Combine(dir,"UsersAndRoles.json"), acl=Path.Combine(dir,"Acl.json");
            JsonSecurityPrincipalProvider.Save(users,new JsonSecurityIdentityDocument());
            var store=new JsonSecurityPrincipalProvider(users);
            string password=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            store.SetUserPassword(AuthenticationBuiltinIds.AdministratorUser,password);
            store.SetUserStatus(AuthenticationBuiltinIds.AdministratorUser,true,false);
            string resource=typeof(CompositeRecord).FullName!;
            var document=new AccessControlListDocument
            {
                Entries=[
                    new() { PrincipalId=AuthenticationBuiltinIds.AdministratorRole, Scope=SecurityScope.Application,
                        ResourceId="security.admin", Permissions=AccessPermission.Execute, Effect=AccessControlEffect.Allow },
                    new() { PrincipalId="role:reader", Scope=SecurityScope.Model, ResourceId=resource,
                        Permissions=AccessPermission.Read | AccessPermission.Insert, Effect=AccessControlEffect.Allow },
                    new() { PrincipalId="role:reader", Scope=SecurityScope.Repository, ResourceId=resource,
                        Permissions=AccessPermission.Read | AccessPermission.Insert, Effect=AccessControlEffect.Allow },
                    new() { PrincipalId="group:warehouse", Scope=SecurityScope.Repository, ResourceId=resource,
                        Permissions=AccessPermission.Insert, Effect=AccessControlEffect.Deny }
                ],
                Defaults=[new() { Scope=SecurityScope.Method,ResourcePattern="inventory.*",Rules=[
                    new() { PrincipalId="role:reader",Permissions=AccessPermission.Execute,Effect=AccessControlEffect.Allow }
                ]}],
                Exceptions=[new() { Scope=SecurityScope.Method,ResourceId="inventory.delete",InheritDefaults=true,Rules=[
                    new() { PrincipalId="$currentUser",Permissions=AccessPermission.Execute,Effect=AccessControlEffect.Deny }
                ]}]
            };
            JsonAccessControlListProvider.Save(acl,document);
            var aclProvider=new JsonAccessControlListProvider(acl);
            var policy=new DevAclAccessPolicy(aclProvider,"local",[
                new("security.admin",SecurityScope.Application,"security.admin"),
                new("inventory.read",SecurityScope.Method,"inventory.read"),
                new("inventory.delete",SecurityScope.Method,"inventory.delete")
            ],[
                new(typeof(CompositeRecord),DataOperation.Read,id=>new(false,[new(nameof(CompositeRecord.Tenant),int.Parse(id.TenantId!))])),
                new(typeof(CompositeRecord),DataOperation.Insert,id=>new(false,[new(nameof(CompositeRecord.Tenant),int.Parse(id.TenantId!))]))
            ]);
            var expiry=DateTimeOffset.UtcNow.AddHours(1);
            using var administrator=store.OpenLocal("Administrator",password,"local",policy,expiry);
            var admin=new AuthorizedAuthenticationUserStore(store,administrator);
            admin.SaveRole(new() { Id="role:reader",Name="Reader" });
            admin.SaveGroup(new() { Id="group:warehouse",Name="Warehouse",Roles=["role:reader"] });
            admin.SaveUser(new() { UserName="alice",Groups=["group:warehouse"],Enabled=true });
            admin.SetUserPassword("alice",password);
            Denied(()=>store.OpenLocal("alice","bad-password","local",policy,expiry,a.ToString()));
            using var local=store.OpenLocal("alice",password,"local",policy,expiry,a.ToString());
            Check(local.Can("inventory.read") && !local.Can("inventory.delete") && !local.Can("security.admin"),"defaults, exception, groups, deny");
            Denied(()=>new AuthorizedAuthenticationUserStore(store,local).GetUsers());
            IRepositoryFactory Factory(DatabaseOptions o) => engine==OrmEngine.Dapper ? new DapperRepositoryFactory(o) : new EfRepositoryFactory(o);
            await using var session=local.CreateSession(auth=>Factory(options with { Authorization=auth }));
            var repo=session.CreateRepository<CompositeRecord>();
            Check((await repo.QueryAsync(new())).Count==2,"DEV ACL and NT mandatory tenant scope");
            await DeniedAsync(()=>repo.ApplyAsync([new(ChangeKind.Insert,new() { Tenant=a,Code=99 })]));
            admin.SetUserStatus("alice",true,true);
            Check(!local.IsActive,"status revokes already authenticated sessions");
            await DeniedAsync(()=>repo.QueryAsync(new()));
            Denied(()=>store.OpenLocal("alice",password,"local",policy,expiry,a.ToString()));
            admin.SetUserStatus("alice",true,false);
            Check(!local.IsActive,"scope cannot resurrect");
            using var relogin=store.OpenLocal("alice",password,"local",policy,expiry,b.ToString());
            await using var bSession=relogin.CreateSession(auth=>Factory(options with { Authorization=auth }));
            Check((await bSession.CreateRepository<CompositeRecord>().QueryAsync(new())).Single().Tenant==b,"second tenant");
            string replacement=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            admin.SetUserPassword("alice",replacement);
            Check(!relogin.IsActive,"password change revokes old scope");
            store.Reload();
            var fresh=new JsonSecurityPrincipalProvider(users);
            using var persisted=fresh.OpenLocal("alice",replacement,"local",policy,expiry,b.ToString());
            Check(persisted.Can("inventory.read"),"JSON roundtrip");
            try { admin.SetUserStatus("Administrator",false,false); throw new Exception("last admin was disabled"); }
            catch (InvalidOperationException) { }
            var json=File.ReadAllText(users);
            Check(!json.Contains(password,StringComparison.Ordinal) && !json.Contains(replacement,StringComparison.Ordinal),"no plaintext credentials");
            await JwtSchemesAsync();
        }
        finally { Directory.Delete(dir,true); }
        Console.WriteLine($"PASS DEV authentication and ACL parity: {options.Provider}/{engine}");
    }

    private static async Task JwtSchemesAsync()
    {
        const string issuer="https://issuer.example", audience="passero-test";
        string secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        string Token(string subject, bool expired=false, bool wrongAudience=false, bool payload=false)
        {
            var now=DateTime.UtcNow;
            return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer=issuer,Audience=wrongAudience ? "other" : audience,
                Claims=new Dictionary<string,object> { ["sub"]=subject,["role"]="reader",["payload"]=payload ? "example" : "" },
                NotBefore=now.AddMinutes(-10),IssuedAt=now.AddMinutes(-10),
                Expires=expired ? now.AddMinutes(-1) : now.AddMinutes(5),
                SigningCredentials=new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),SecurityAlgorithms.HmacSha256)
            });
        }
        var services=new ServiceCollection();
        services.AddLogging();
        services.AddAuthentication().AddPasseroJwt(issuer,audience,secret);
        using var provider=services.BuildServiceProvider();
        var policy=new PermissionAccessPolicy(new PermissionCatalog([new(HostPrincipalKind.Role,"reader","read")]),[]);
        bool invoked=false;
        var endpoint=JwtRequestAuthorization.Protect(_=>policy,_=>true,(ctx,scope,payload)=>
        {
            scope.Demand("read"); invoked=true; ctx.Response.StatusCode=204;
            return Task.CompletedTask;
        },new HostIdentityOptions("sub",RequiredIssuer:issuer,RoleClaimType:"role"));
        async Task<int> Call(string? token,string? payload=null)
        {
            using var request=provider.CreateScope();
            var context=new DefaultHttpContext { RequestServices=request.ServiceProvider };
            context.Request.Scheme="https";
            if(token!=null) context.Request.Headers.Authorization="Bearer "+token;
            if(payload!=null) context.Request.Headers["X-Payload-Token"]=payload;
            await endpoint(context);
            return context.Response.StatusCode;
        }
        Check(await Call(null)==401 && !invoked,"REST cannot use implicit identity");
        Check(await Call(Token("alice",expired:true))==401 && !invoked,"expired signed token");
        Check(await Call(Token("alice",wrongAudience:true))==401 && !invoked,"wrong audience");
        Check(await Call(Token("alice"),Token("bob",payload:true))==401 && !invoked,"payload belongs to different subject");
        Check(await Call(Token("alice"),"not-a-token")==401 && !invoked,"invalid supplied payload");
        Check(await Call(Token("alice"),Token("alice",payload:true))==204 && invoked,"real signed JWT and payload");
    }
}
