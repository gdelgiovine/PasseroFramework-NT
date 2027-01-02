# Architecture and design principles

## Purpose and scope

PasseroFramework-NT is an application framework for data-oriented .NET applications. It joins typed relational persistence, explicitly managed edit state and reusable presentation components. It is not a database engine, a replacement for Entity Framework, an application server, a security identity provider, or a full business application. Application code defines the domain models, database schema, business rules and authenticated host; the framework supplies a consistent boundary between those responsibilities.

The units of composition are models, repositories, ViewModels, sessions and, when needed, transactions. An application can use the persistence layer alone, implement its own UI, or adopt the standard DataNavigator, QBEForm and QBEReport. The Core library has no dependency on either GUI framework. A change to a Wisej control must not require changes in the SQL compiler; a new database dialect must not require a change to the editor's lifecycle.

This manual describes the 0.31.0 source baseline, including the additive F21.3.1 Hybrid ORM implementation and F21.3.2 distribution consolidation. It distinguishes verified runtime contracts from optional integrations and future work. The original framework in PasseroFramework.Dev is an architectural and functional reference, not a dependency that is rebuilt or patched here.

## Layering and dependency direction

The following diagram shows dependencies at module boundaries. An arrow points from a consumer to the abstraction or implementation it uses. The host chooses the concrete graph; Core does not perform runtime discovery of UI or ORM packages.

```text
             Application / composition root
             /       |        |           \
          UI host  Sessions  Reporting   Repository factory
             |       |        |           |       |       |
          adapter    |        |         Dapper   EF    Hybrid
             |       |        |           |       |       |
             +-------+--------+-----------+-------+-------+
                                  |
                             Portable Core
                        metadata / query / editor
                                  |
                             domain models
                    (application supplies models)

   SourceGenerators -> emits model metadata into consumer at build time
   Relational providers <- Dapper / EF / Hybrid implementation layer
```

The abstraction layer is intentionally narrow. IPasseroRepository is the portable persistence contract, not an abstraction over every method offered by EF DbContext or Dapper. A relational query is represented as structured criteria, sorts and paging rather than an IQueryable returned to an arbitrary GUI. This allows different engines to implement equivalent supported behavior without allowing execution to escape the trusted repository boundary. Provider-specific operations remain the application's responsibility.

| Layer | Owns | Does not own |
|---|---|---|
| Domain model | Typed scalar properties, keys, data annotations, application validation | Connection, UI control, active selection |
| Core metadata | Entity map/runtime, clone and comparison, validation metadata | Physical schema creation or EF change tracker lifetime |
| Repository | Query, changed-column persistence, original-key/token checks, committed values | Current edit buffer, active UI, user confirmation |
| Unit of Work | Explicit ordered batches, single local DB transaction, committed result handles | Automatic save of ViewModels, distributed transactions |
| ViewModel | Currency, detached buffer, shadow, command state, notifications | A platform control or a database connection |
| Session | Explicit scope and identity correlation, owned resources | Authentication or implicit database transaction |
| UI adapter | Binding, conversion, navigation dispatch, query dialogs, presentation | Trusted authorization decisions or provider-specific SQL |
| Application | Composition, policy, workflow, schema, error UX, business rules | Framework internals and automatic ownership of borrowed services |

The source modules follow these responsibilities. See [Core](../../src/Passero.Framework.NT.Core), [Dapper](../../src/Passero.Framework.NT.Dapper), [EntityFramework](../../src/Passero.Framework.NT.EntityFramework), [Hybrid](../../src/Passero.Framework.NT.Hybrid), [DependencyInjection](../../src/Passero.Framework.NT.DependencyInjection), [SourceGenerators](../../src/Passero.Framework.NT.SourceGenerators), [Shared.UI](../../src/Shared.UI), [Wisej](../../src/Passero.Framework.NT.Wisej) and [WinFormsNT](../../src/Passero.Framework.NT.WinFormsNT).

The Core dependency on EF's annotation abstractions is for common metadata attributes, not the concrete EF database runtime. The optional Hybrid module depends on the two persistence implementations; neither single-engine assembly depends on Hybrid. The three NuGet distributions embed the same independently compiled runtime DLLs plus the analyzer, while each UI edition adds only its own adapter. The optional reporting source projects are deliberately separated from normal distribution, so installing a headless or UI edition does not install an engine. See [NuGet distribution design](../F21.3.2-NuGet-consolidation.md).

## Composition patterns

### Console, background service or API

Construct the configured repository factory at the trusted boundary, create an appropriately scoped session, and use typed repositories directly for service-style reads or writes. Use ViewModels only when edit buffers, command lifecycle, or UI integration are useful. A service can use a Unit of Work without constructing a GUI, a BindingSource, or even a ViewModel. Propagate operation cancellation from the host, release resources asynchronously, and map errors to a stable service contract rather than exposing SQL text or internal provider details.

For an ASP.NET host, make the authenticated request or application-specific scoped workflow the source of session identity. A request may have multiple repositories that share options and identity but do not automatically share an open connection. A Unit of Work is explicitly created for each business transaction. Avoid a singleton session or editing context: one request's selected row, errors, or pending state must never become another request's state.

### Wisej.NET server-side web application

The browser interacts with the Wisej UI runtime. The application and UI state are hosted server-side, with a session context established by trusted host code. Build the actual server-side controls using the Wisej presentation package. Keep each user/editor's resources in the appropriate session scope, and do not capture one user's mutable ViewModel in global state. The browser never supplies raw SQL or trusted identity claims to the data layer.

Wisej's form and control APIs are similar to traditional WinForms, but it is a separate runtime. Desktop assumptions about file paths, local files, modal dialogs, and device access do not automatically transfer to the hosted browser. Report downloads and presentation use the host's appropriate mechanism.

### WinForms-NT application

The desktop host creates native/portable WinForms-NT forms and uses the WinFormsNT presentation package. Choose a provider supported by the deployment runtime. Secure desktop credentials as appropriate to the application threat model. A trusted desktop client with direct RDBMS access has different protection assumptions from an untrusted public web client; hiding its controls is not server-side security.

A browser deployment of WinForms-NT is a distinct topology. Keep real database operations on a trusted server behind an authenticated/authorized application API, through a repository implementing the portable contract. Do not copy DB drivers or connection strings into browser assets. PasseroFramework-NT does not supply a complete remote transport, login service, or distributed transaction coordinator by default. The existing interpreted browser smoke covers the framework UI/runtime boundary, not a production remote database gateway.

### Optional reporting composition

Build the QBE report definition with a repository-backed primary dataset, explicit named additional datasets where needed, an engine renderer, and a platform presenter. Ordinary query forms operate without a report engine. The default PasseroDemo HTML table renderer needs neither RDL nor an external PDF library. The optional RDL adapters use the separately pinned ReportViewerCore-NT source. The UI form must remain independent of engine-specific report generation; renderer and presenter injection enable this.

## The model-to-database and database-to-editor flows

For a read, application code selects a typed model and constructs QuerySpec. The configured repository compiles the structured query, validates fields, applies any mandatory authorization scope, maps CLR members to physical columns and invokes the chosen relational engine. The result is a detached typed list. ViewModel stages independent committed snapshots and selects a current buffer only when the complete load succeeds. Presentation receives row and command notifications and refreshes the applicable source.

For an edit, user input first changes a separate control or typed buffer. The binding adapter flushes valid converted values into the buffer. The ViewModel compares with the committed shadow and validates the proposed record. The repository receives an explicit Change with the proposed value and original snapshot, prepares and authorizes the write, then commits the transaction. Only committed values are returned and published. The distinction between control input, in-memory edit, database write and committed publication is fundamental: none implies the next has happened.

```text
UI control -> conversion -> current edit buffer -> validation
                                                    |
                                               Change<T>
                                               item + original
                                                    |
                        mandatory scope + original key/token checks
                                                    |
                                  write -> refresh -> commit
                                                    |
                            committed result -> row/shadow publication
                                                    |
                                    binding and command notifications
```

This approach deliberately avoids binding a live tracked EF entity directly to the GUI. A detached buffer makes Undo meaningful, permits the same behavior with Dapper, and prevents uncommitted changes from appearing as accepted grid values. It also makes failures visible as an editor state rather than a partially published tracked graph. A ViewModel is a unit of interaction, not the repository's underlying unit of transaction.

## Resource ownership and lifetimes

Separate the life of a database connection from the life of the repository, session and editor. Repositories are factory-created objects; standalone calls own their local operation resources. Unit of Work holds the transaction across its ordered writes. PasseroSession owns the resources it creates but borrows its factory. A ViewModel borrows its repository. UI adapters, navigator registrations, report components and host controls each have explicit lifetimes.

The following lifecycle is recommended for a typical editor:

1. Compose database options and scoped authorization from trusted data.
2. Construct the session and ask it for the repository or ViewModel.
3. Construct native controls (designer-owned) and attach current-item and committed-list bindings separately.
4. Load the initial scope asynchronously and select the intended active VM.
5. On each command, flush/validate input if appropriate, execute the awaited operation, inspect the outcome and update dependent views.
6. On close, resolve dirty and pending operations. Detach native bindings and grids before resetting/disposal of adapters; detach registrations, dispose adapters/coordinator and owned session outside callbacks.
7. Dispose an owned DI scope asynchronously; never await a UI-dependent callback through a synchronous blocking wait.

A factory can be reused only if the configuration and trust context are intended for that lifetime. Identity-specific authorization should not be shared across users. An editor is single-context and not thread-safe. I/O may be asynchronous, but concurrent command entry is not allowed. The application owns the UI dispatch context and must serialize commands.

## Key architectural trade-offs

| Decision | Consequence |
|---|---|
| Detached row snapshots | Predictable Undo and ORM independence; full snapshots have a cloning cost |
| Explicit metadata and typed operators | Deterministic field mapping and validation; arbitrary expression languages are not accepted |
| Structured criteria rather than UI SQL | Parameterized filters and cross-provider semantics; unsupported predicates need a trusted projection |
| One local transaction | Clear commit/result semantics and atomic cross-model writes; no distributed commit |
| Explicit session identity | Testable composition and scoped authorization; no automatic authentication or tenancy |
| Source-linked typed UI adapters | Consistent commands on two object models; designer and native behavior need platform-specific verification |
| Optional generated metadata | Reduces dynamic discovery and permits verified AOT paths; it does not make arbitrary EF/Dapper/UI code AOT-compatible |

A derived model or application VM should add business behavior through documented extension points and composition. Avoid changing internal row collections, using reflection into provider internals, performing persistence inside property setters, or calling a second command from a transition notification. When a use case needs a new feature, choose the correct boundary: a new structured query operator belongs in Core/compiler and both repository paths; a physical type conversion belongs in the provider and fixture; a screen-specific lookup belongs in application composition; a renderer-specific export belongs in the optional adapter.

## Architectural invariants to preserve when extending the framework

- A failed read does not replace a previously coherent list or selected buffer.
- An independent committed snapshot is not a mutable live list.
- A successful write is a known commit, not simply a successful SQL statement or a normal method return.
- Repositories enforce configured authorization independently of UI state.
- A batch or dependent Unit of Work cannot publish a successful prefix.
- CLR member names, physical column aliases and display captions serve different purposes.
- A bound GUI control cannot be allowed to silently replace or mutate a committed row.
- A query preview is read-only and separate from applying its criteria or selecting a row.
- No application-level package should pull a native report viewer into a headless Core deployment.
- A passing targeted deployment smoke certifies only that path, not every possible application.

These invariants are the basis for design review and regression tests throughout the remaining chapters.

## F22.1.1 — Architecture in practice: ownership and extension points

Start from an application use case, not from an ORM or control. Choose the smallest distribution that provides the required features, set up a host-owned composition root and create an editor/session per independent work scope. The session owns repository access and the ViewModel owns the edit state. A navigator coordinates active ViewModels; it is not a second transaction manager.

| Boundary | Responsibility | Never assume |
| --- | --- | --- |
| Model and metadata | Identity, mapping, validation, generated values | A property change has already reached the database |
| Repository | Query, persistence, provider-specific translation | Every database supports identical SQL or generated-value semantics |
| ViewModel | Current item, shadow state, validation and editing | A selected row is always safe to replace while dirty |
| Unit of work | Shared transactional application of changes | Two unrelated factories or connections share a transaction |
| Session and policy | Identity, lifetime, data authorization | Hiding a button grants or denies repository operations |
| UI adapter | Binding, event routing, designer and host integration | Wisej browser devices belong to the server process |
| Optional integrations | Report renderer, authentication, barcode transport | Installation or feature availability proves hardware, IdP or designer acceptance |

### Choose an execution path

- **Dapper:** use mapped SQL and parameterized custom queries where query shape matters.
- **EF Core:** use the EF repository factory while preserving the same ViewModel contract. Do not mix tracked EF objects and Passero shadow state without an explicit synchronization boundary.
- **Hybrid:** choose per-model routing and verify shared transactions on the same supported resource; do not model cross-database writes as a local atomic transaction.
- **Wisej.NET 4.1:** keep browser identity, camera and serial access within its host and browser session; server code must not assume a client COM port.
- **WinForms-NT:** use the platform host and keep OS-specific serial and graphics concerns outside the Core.

The [complete walkthrough](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Walkthrough/Program.cs) is a minimal vertical slice; the Pubs forms and PasseroDemo are UI slices using the same underlying contract. The tests cited in the following labs show specific boundaries under failure as well as success. All source links target the F21.4.9 merged SHA `be945716737207e5ef08a87598eb24f0a9054fcd`; they are not forward-looking API promises.

### Reading path

For a new developer: Models → Editing → Queries → complete walkthrough → UI binding → security → reports → deployment. For a DEV maintainer: migration checklist → API reference → RAD and designer → control-specific labs → final validation evidence. The generated API catalog is a declaration index, while these chapters explain the lifecycle and examples.
