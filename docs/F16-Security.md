# F16 — Data authorization (0.16.0)

## Trusted boundary

F16 adds opt-in repository enforcement to both built-in ORM factories. Configure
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
  enforced independently. Later UI adapters must refresh commands on policy
  changes; no permission events or UI code added.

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

## Verification

New provider tests exercise two identities, mandatory AND over OR, offset/keyset,
member reads/writes, insert/update/delete, mutable composite key, forged originals,
identity refresh, batch and dependent UoW rollback, precommit revocation,
direct repository and ViewModel bypass, and registered SQL projection. Tests
run on SQLite and all LIVE DBMS with Dapper and EF.

Verified at code commit `87338b8ff1faec6fbb9b6cd252588e5d7a17afa5`:
- [Linux solution CI](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52137183359): success, 13 warnings / 0 errors; F16 PASS in generated and reflection metadata modes with both ORMs.
- [LIVE](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52137183346): success; F16 PASS confirmed in logs for SQL Server, Oracle, PostgreSQL and MySQL, both ORMs (10/10 combinations including SQLite).
- [Deployment/benchmarks](https://github.com/gdelgiovine/PasseroFramework-NT/actions/runs/52137183349): success; existing Core trimmed/native and Node WASM AOT smoke, Dapper fixed-query probe, and metadata benchmarks passed. ORM analysis: 35 warnings / 0 errors, +1 IL2091 for EF protected refresh, to be audited in F21. No F16-specific AOT or performance benchmark.
- All 10 jobs across 3 workflows passed. Final documentation-only commit must pass CI before merge.

No UI, external
identity provider, general predicate DSL for policy, end-to-end ORM or F16 AOT
certification.
