---
description: "Dapper, EF Core and Hybrid persistence"
applyTo: "src/Passero.Framework.NT.Dapper/**,src/Passero.Framework.NT.EntityFramework/**,src/Passero.Framework.NT.Hybrid/**"
---

- Audit both engines and Hybrid; preserve model annotations, parameterization, keyset paging, selective update, concurrency and transaction ownership.
- Verify provider behavior on supported DBMS; never substitute an in-memory provider for a live DB acceptance claim.
- Use existing Unit of Work and result contracts; consult `docs/F21.3.1-Hybrid-ORM.md` and `docs/manual/02-Models-and-persistence.md`.
