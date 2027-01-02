# Sessions, dependency injection, authorization and extension points

## Designing an application scope

An explicit session puts resource lifetimes and identity correlation at the application boundary rather than in a static current-user service or global editor. Decide whether the scope represents a screen, workspace, user session or request before composing repositories. A service can use one session to create multiple editors without exposing their buffers to each other. A session is not an implicit transaction: construct a new Unit of Work when an actual multi-model operation requires it.

## Contracts and boundaries

- Core remains independent of UI frameworks and DI containers. `PasseroSessionContext` is immutable correlation context supplied by trusted host code, not authentication or authorization. Its subject and tenant identifiers must not be used as automatic access-control filters; configured repository authorization policies define access.
- A session is an explicit owner of edit/persistence resources for a user, workspace or edit window. Distinct scopes must use distinct context identifiers and fresh factories (a stateless, non-disposable factory may be shared). No ambient session, global current user, service locator or shared edit buffer.
- `CreateRepository<T>()` and `CreateSqlQuery<T>()` return actual repositories, preserving optional provider capabilities and F13 interceptors. The session owns factory-created resources (including identity-deduplicated disposal); the factory itself is borrowed. Do not separately dispose owned repositories; raw repository callers must await their work before session teardown.
- `CreateViewModel<T>()` creates a fresh editor; the explicit metadata overload supports generated metadata without runtime discovery. The ViewModel is owner-context confined, including disposal. It borrows its repository. Session shutdown cancels outstanding ViewModel operations, awaits terminal publication, detaches subscribers, waits for tracked UoW commits and disposes resources. Caller owns the tasks and must observe their exceptions. No editor may be used after disposal.
- `CreateUnitOfWork()` retains F07/F08/F13 semantics. Pending work is discarded on scope teardown; cancellation before commit rolls back; once the transaction commit starts, its actual outcome remains authoritative. No automatic save, retry, or editor synchronization. Close outside lifecycle/interceptor callbacks; never synchronously block the owner context waiting for disposal.
- Direct existing factory, repository, ViewModel and UoW construction remains supported. Optional scoped context properties are null for unscoped instances.
- Session lifetime is explicit, never automatically tied to a UI window, request, or browser transport. The host chooses scope boundaries and is responsible for serializing editing calls. Separate scopes do not automatically provide database tenant isolation.

## Optional Microsoft DI adapter

Reference `Passero.Framework.NT.DependencyInjection` in the composition root, not in Core.

```csharp
services.AddPasseroSession(
    sp => new PasseroSessionContext(Guid.NewGuid(), subjectId, tenantId),
    sp => new DapperRepositoryFactory(options with
    {
        PersistenceInterceptor = sp.GetRequiredService<MyScopedInterceptor>()
    }))
    .AddPasseroViewModel<Customer>();

await using var scope = provider.CreateAsyncScope();
var session = scope.ServiceProvider.GetRequiredService<PasseroSession>();
var editor = scope.ServiceProvider.GetRequiredService<ViewModel<Customer>>();
var loaded = await editor.LoadWithResultAsync(ct: session.LifetimeToken);
loaded.ThrowIfFailed();
```

The example assumes host-provided identity and a registered scoped interceptor.
Context, factory and session are scoped; typed editors are transient. Use async scopes and enable ValidateScopes/ValidateOnBuild when building the container. Factory delegate can use scoped dependencies, which remain alive until session disposal. Avoid captive dependencies; do not capture one user's identity in a singleton factory. A DI-resolved editor is disposed by the container and session idempotently. Register the factory once; do not separately register disposable repository aliases. For a container-free host instantiate `PasseroSession(context, factory)` with `await using` and manage the factory separately.

Dapper and EF Core remain interchangeable via the factory delegate; Hybrid can be chosen for explicit model routing. For remote/WebAssembly UI use a suitable remote repository implementation rather than embedding connection secrets. No UI, transport, security policy, or ORM Native AOT certification is introduced here.

## Trusted data authorization

Do not equate authentication with authorization. A trusted host authenticates the user, establishes a session context and supplies policy. The framework's opt-in data authorization evaluates model, operation, member and supported scope grants at repository boundaries. It does not provide a login system, an automatic tenant resolver, or generic row-level security for arbitrary external SQL. If authorization is null, the compatibility mode deliberately remains unprotected. This must be an explicit architecture decision, not an accidental omitted setting.

## Trusted boundary

F16 adds opt-in repository enforcement to the built-in ORM factories, including configured Hybrid routing. Configure
`DatabaseOptions.Authorization = new DataAuthorization(sessionContext, policy)`
in a trusted server/desktop composition root. The host authenticates the user
and creates the context; neither F14 identity nor a client-supplied tenant is
authentication. The factory exposes its bound identity and PasseroSession
rejects a conflicting context. Resolve identity/policy per scope, not globally.
The default null configuration is the explicit legacy/unprotected compatibility
mode. Do not expose raw database credentials, unprotected factories, DbContext,
or arbitrary SQL to untrusted callers. Custom repository implementations must
implement their own enforcement; command hints are not a security boundary.

```csharp
services.AddPasseroSession(
    sp => trustedIdentity.CreateSessionContext(), // authenticated host
    sp => new DapperRepositoryFactory(options with
    {
        Authorization = new DataAuthorization(
            sp.GetRequiredService<PasseroSessionContext>(),
            sp.GetRequiredService<IDataAuthorizationPolicy>())
    }));
```

The same registration works with EfRepositoryFactory. Register policy and
trusted identity appropriately; this example is composition-root pseudocode.

## Grant semantics

- `IDataAuthorizationPolicy.GetGrant(identity, modelType, operation)` returns
  a grant or null (deny). Exceptions/unsupported mappings fail closed. A grant
  explicitly chooses all rows or nonempty mandatory integral equality scopes
  (`int/long/short/byte`, matching mapped CLR type, non-generated/non-token).
  Compound scopes are ANDed. Numeric keys avoid differences in collation and
  string comparison among DBMS. Arbitrary expressions, text/nullable-null scope,
  dynamic joins and database RLS are not implemented. Policies can be updated by
  the trusted host; no ambient mutable identity.
- Query filters and QBE are ANDed with the mandatory row scope before sorting,
  offset or keyset paging. Repository reads return full entities; member read
  grants that exclude any mapped member deny the full read (no silent masking).
  Use a separately approved projection for reduced fields. Write member grants
  restrict actual INSERT/SET fields; managed versions are not user assignments.
  Full-row return values require read permission as well as operation permission.
- Dapper and EF apply read/write scope plus original keys and existing concurrency
  predicates in the actual UPDATE/DELETE. The proposed row must also satisfy the
  scope. EF uses its existing parameterized relational path for scoped updates
  and deletes, retaining tracked insert/identity handling. Protected writes
  check the persisted row in the same transaction before publishing; protected
  refresh is scoped, including generated values. A nonexistent/stale/out-of-scope
  stored row produces the same concurrency failure; no cross-tenant existence probe.
- Batch and UoW authorize each prepared entry after dependency FK binding, and
  roll back all preceding writes on denial. After the F13 BeforeCommit hook,
  grants are re-evaluated just before the commit boundary; changed/denied grants
  cause rollback, not ambiguous commit. There is no atomic revocation guarantee
  across an external policy store and database transaction, nor automatic
  revocation of already-delivered data. No implicit retries.
- `IRepositoryAuthorization.CanAccess` and ViewModel command availability are
  advisory. Direct repository calls and direct ViewModel persistence calls are
  enforced independently. UI adapters must refresh command hints on host-reported policy changes; repository enforcement is authoritative.

## Custom SQL

SQL projection authorization is separate from entity CRUD. In protected mode
`GetApprovedSql(identity, projectionType)` returns trusted immutable query
instances built by server code. Only those exact instances can execute; a
caller-provided equivalent SQL text/object, composed derivative or different
projection/identity is denied. Bind scalar parameters at creation; the host
registers the *final* query, including all mandatory row/member restrictions
before joins, aggregates, sorting/paging, and any allowed caller input. No
automatic rewriting of arbitrary SQL, no SQL guard as a sandbox, and no
authorization inferred from SQL text. Database privileges/RLS are recommended
as defense in depth. F03 unprotected SQL compatibility is unchanged.

## Designing a policy for an application

Start from an operation-and-model matrix. For each role and scope, decide whether Query, Insert, Update, Delete, and approved projection operations are allowed. Define the allowed members and whether the row restriction is all rows or mandatory integral equality values. A read grant that excludes one member is not a request for automatic redaction of full entity reads. Use an independently approved projection when a reduced field set is needed. A view's display column list or hidden field is not an authorization grant.

In a multi-tenant example, a host can supply an authenticated identity tied to a numeric tenant key. The mandatory equality scope is combined with the requested criteria before paging. For writes, an original row of a different tenant must not become writable by supplying a forged original; the actual predicate and proposed row must be in scope. For a dependent insert, grant evaluation follows the trusted parent-key mapping. Test that scope is present after a user OR, that full returned values remain authorized, and that policy changes before commit roll back the entire queued unit.

A policy is evaluated repeatedly at specified operation boundaries. It can change between read and write, so don't assume that a disabled button or a previous positive check guarantees later persistence. The host can refresh presentation state when the policy changes. Do not provide a cross-tenant record-existence oracle through different messages for denied/not-found/stale rows. Inspect the error at the trusted boundary and present a safe user message.

Use least-privilege database credentials and database constraints as defense in depth. In a server deployment, keep secrets out of client payloads, logs and CHM/PDF examples. For an approved SQL projection, allow only the immutable final trusted object and bind user values explicitly; do not approve a base unrestricted query expecting later UI criteria to narrow it. Build your external authentication and API security separately.

## Persistence interceptors and lifecycle extension

Interceptors are trusted integration hooks, not an alternate write API. BeforeWriteAsync<T> sees independently cloned proposed/original values before provider validation, after dependent FK assignment. AfterValidationAsync<T> signals a successfully prepared batch before SQL DML. BeforeCommitAsync runs once per nonempty transaction after all writes/staging; it may abort prior to commit. Configured grants are reevaluated at the documented boundary. Completed reports the correlation and terminal outcome/errors after cleanup. The ObserverFailed path records observer exceptions without rewriting a known terminal outcome.

Good interceptor applications include recording trusted diagnostic context, enforcing an application rule that can be checked before commit, and measuring operation stages without exposing confidential data. Do not enqueue a new write or reenter the active scope inside a hook. Never assume a hook owns a live ViewModel, a provider connection or database transaction. A callback that performs external side effects is not implicitly atomic with the database; an outbox/idempotency mechanism requires explicit application design. Use notification hooks for observation, not independent commit inference.

Transition events are separate from persistence events. A UI transition can be vetoed before repository execution; a row move/Undo can complete without any persistence. ViewModel publication isolates observer exceptions. Avoid blocking on tasks within request/finished events; return appropriately and use host-managed asynchronous sequencing. The operation completion record is the source of truth for diagnostic outcomes. For custom UnitOfWorkTransaction overloads, implement the explicit validation callback if your integration depends on it.

## Test matrix for application security

| Scenario | Required behavior |
|---|---|
| Unknown role, missing/throwing policy | Deny; no unsafe default when authorization configured |
| User query with nested OR and scope | Mandatory scope remains ANDed before paging |
| Member read exclusion | Full entity read denied; only independently approved projection may expose reduced fields |
| Forged key/original or out-of-scope proposal | Actual scoped write fails without exposing another tenant's existence |
| Changed-column authorization | Only allowed actual assignments accepted; returned read is still checked |
| Parent-generated dependent write | Scope re-evaluated after binding; denial aborts prior queued writes |
| Revocation in precommit hook | Whole transaction rolls back without publishing prefix |
| Arbitrary SQL or derivative | Protected execution denied unless that exact instance is approved |
| Disabled UI then direct API | Independent repository policy still enforces |
| Different sessions/contexts | No cross-user resource reuse or identity mismatch |

Repeat relevant tests across each routed engine/DBMS, with generated and conventional metadata when supported. A successful authorization smoke does not certify external identity providers, remote gateways, policy stores or native database RLS; these are integration responsibilities.

## F22.1.6 — Security recipes and threat boundaries

### S01 — Trusted principal, role/group/user policy and tenant scope

Use the test's known issuer, claim mapping, clock and synthetic principals. In production these come from a trusted host authentication process, never request parameters supplied by an anonymous caller.

[Original source at 0.31.0, lines 59–101](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/HostAuthenticationTests.cs#L59-L101). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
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
```

**Expected outcome:** Unauthenticated supplemental claims do not grant rights; immutable identity and exact issuer/tenant/permission checks are enforced.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### S02 — Revoke a session before commit and verify no write

Continue S01 with the test interceptor and revocation clock. Production code supplies a host-controlled validity callback.

[Original source at 0.31.0, lines 101–121](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/HostAuthenticationTests.cs#L101-L121). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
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
```

**Expected outcome:** Cross-tenant and revoked writes are rejected, no revoked write is committed, and revocation is irreversible within the scope.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### S03 — Tenant filter before paging and mixed-batch rollback

Use the fixture's two seeded tenants. The deliberately open factory is for fixture setup only; never expose it to an authenticated application request.

[Original source at 0.31.0, lines 44–93](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Tests/SecurityTests.cs#L44-L93). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
internal static async Task RunProviderAsync(DatabaseOptions options, OrmEngine engine)
{
    IUnitOfWorkFactory Factory(DatabaseOptions o) => engine == OrmEngine.Dapper ? new DapperRepositoryFactory(o) : new EfRepositoryFactory(o);
    var open = Factory(options);
    const int a = 16001, b = 16002;
    var idA = new PasseroSessionContext(Guid.NewGuid(), "Alice", a.ToString());
    var idB = new PasseroSessionContext(Guid.NewGuid(), "Bob", b.ToString());
    var policyA = new Policy();
    var policyB = new Policy();
    var optsA = options with { Authorization = new(idA, policyA) };
    var fa = Factory(optsA);
    var fb = Factory(options with { Authorization = new(idB, policyB) });
    await Expect<PasseroAuthorizationException>(() => Task.FromResult(new PasseroSession(idB, fa)));
    await using var sa = new PasseroSession(idA, fa);
    await using var sb = new PasseroSession(idB, fb);
    var raw = open.Create<CompositeRecord>();
    var ra = sa.CreateRepository<CompositeRecord>();
    var rb = sb.CreateRepository<CompositeRecord>();
    await ra.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = a, Code = 1, Label = "A1" }),
        new(ChangeKind.Insert, new() { Tenant = a, Code = 2, Label = "A2" })]);
    await rb.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = b, Code = 1, Label = "B" })]);
    Check((await ra.QueryAsync(new())).Count == 2 && (await rb.QueryAsync(new())).Single().Tenant == b, "two identities");
    await HostAuthenticationTests.RunProviderAsync(options, engine, a, b);
    var or = new QuerySpec(Filters: [new(nameof(CompositeRecord.Tenant), b), new(nameof(CompositeRecord.Code), 2)], Match: FilterMatch.Any)
    { Criteria = Criterion.Any(Criterion.Where(nameof(CompositeRecord.Tenant), b), Criterion.Where(nameof(CompositeRecord.Code), 2)) };
    Check((await ra.QueryAsync(or)).Single().Tenant == a, "mandatory AND with caller OR and criteria");
    Check((await ra.QueryAsync(new(1, 1))).Single().Code == 2, "scope before paging");
    var seek = new QueryBuilder<CompositeRecord>().OrderBy(nameof(CompositeRecord.Tenant)).OrderBy(nameof(CompositeRecord.Code)).Seek(1).Build();
    var page = (await ra.QueryAsync(seek)).Single();
    Check((await ra.QueryAsync(seek with { Keyset = QueryBuilder<CompositeRecord>.Cursor(page, seek) })).Single().Code == 2, "scope before keyset");
    await Expect<PasseroAuthorizationException>(() => sa.CreateRepository<Customer>().QueryAsync(new()));
    policyA.DenyMemberRead = true;
    await Expect<PasseroAuthorizationException>(() => ra.QueryAsync(new()));
    policyA.DenyMemberRead = false;
    var original = (await ra.QueryAsync(new())).First();
    var map = EntityMap<CompositeRecord>.Instance;
    var edit = map.Clone(original);
    edit.Label = "A modified";
    var partial = (IPartialUpdateRepository<CompositeRecord>)ra;
    await partial.ApplyChangedAndReturnAsync([new(ChangeKind.Update, edit, original)]);
    var moved = map.Clone(edit);
    moved.Tenant = b;
    await Expect<PasseroAuthorizationException>(() => partial.ApplyChangedAndReturnAsync([new(ChangeKind.Update, moved, edit)]));
    moved = map.Clone(edit);
    moved.Code = 3;
    await Expect<PasseroAuthorizationException>(() => partial.ApplyChangedAndReturnAsync([new(ChangeKind.Update, moved, edit)]));
    await Expect<PasseroAuthorizationException>(() => ra.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = b, Code = 9 })]));
    await Expect<PasseroAuthorizationException>(() => ra.ApplyAsync([new(ChangeKind.Insert, new() { Tenant = a, Code = 9 }),
        new(ChangeKind.Insert, new() { Tenant = b, Code = 9 })]));
    Check((await ra.QueryAsync(new())).Count == 2, "mixed batch rollback");
```

**Expected outcome:** Authorization is combined with caller criteria before paging; mixed authorized/unauthorized batches roll back.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Tests -c Release` (whole regression executable, not an individual test filter).

### Production checklist

Authenticate in the host, construct the immutable identity from trusted claims, select a fail-closed data policy, and give the session only factories carrying that authorization. Validate tenant, issuer, expiration, revocation and object/member rights. Treat UI field policy as usability and defense in depth, never the sole security gate. Do not log raw tokens, credentials, connection strings or device payloads containing sensitive data. Test two users concurrently and test revocation during a transaction. The synthetic fixture is not certification of an external identity provider.
