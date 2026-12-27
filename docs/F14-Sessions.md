# F14 — Explicit sessions and dependency injection (0.14.0)

## Contracts and boundaries

- Core remains independent of UI frameworks and DI containers. `PasseroSessionContext` is immutable correlation context supplied by trusted host code, not authentication or authorization. Its subject and tenant identifiers must not be used as automatic access-control filters; F16 will define authorization policies.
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

Dapper and EF Core remain interchangeable via the factory delegate. For remote/WebAssembly UI use a suitable remote repository implementation rather than embedding connection secrets. No UI, transport, security policy, or ORM Native AOT certification is introduced here.

## Verification

Headless tests cover scope isolation, fresh editor buffers, typed capability preservation, pending UoW discard, cancellation and quiescence, commit boundary, and disposal ownership. Existing SQLite and LIVE suites run scoped editor CRUD/batch and UoW against both engines. Core smoke exercises generated metadata and session creation without DI. Verified on code commit `b6bf2252de9a223e25a7f8c4f161a0c0eb73a486`:
- [Linux solution CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52134901809): success, 13 warnings / 0 errors; both metadata configurations; both sample engines.
- [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52134901810): success, F14 PASS explicitly in SQL Server, Oracle, MySQL and PostgreSQL for both ORMs; SQLite both ORMs in Linux CI (all 10 DBMS/ORM combinations).
- [Deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52134901830): success; F14 PASS in trimmed, native and Node WASM Core smoke. Existing metadata benchmarks, Dapper fixed-query AOT probe and ORM analyzer job pass (34 analyzer warnings / 0 errors).
- No graphical UI test, F14-specific performance measurement, DI or ORM end-to-end AOT certification, or authorization enforcement. Final documentation-only commit must pass CI before merge.
