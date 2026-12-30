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
await editor.LoadAsync();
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
