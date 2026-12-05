# Limitations and residual risks

This file brings [DESIGN.md §12](../Docs/Design/DESIGN.md) up to date with what was found during implementation (2026-12-05). Each item gives the limitation, why it matters, and the mitigation or follow-up.

## Found or confirmed during implementation

1. **EF Core InMemory enforces the `Version` token, but it is not transactional.** Test SVC-CON-06 (a characterisation test) shows this.
   - When two contexts save the same offering, the losing `SaveChanges` gets a `DbUpdateConcurrencyException`. That answers the DESIGN §13 open item: yes, the token is enforced.
   - However, the losing save's **new rows are kept**. InMemory has no transactions, and the exception surfaces only after the inserts are applied.
   - In the running service this cannot happen: all writes to one offering go through the per-offering lock, so two saves never race.
   - On SQL Server, `SaveChanges` is a single transaction, so the losing save is rolled back completely.
   - **Risk:** InMemory tests cannot prove that the optimistic check *alone* keeps data correct.

2. **The locks are per process.** The offering, learner-creation and catalog locks are `SemaphoreSlim`s in one process.
   - With several instances, correctness rests on the `Version` token, the unique indexes and the 3 retries. Under heavy cross-instance contention a request can still return `409 CONCURRENCY_CONFLICT`.
   - The per-offering lock dictionary is never trimmed, so it grows by one small entry per offering touched. That is fine for a catalogue of thousands of offerings. A long-lived service with unbounded offerings would need eviction or a striped lock.

3. **The SQL Server path has not been run end to end.** INF-05, the optional run against SQL Server and a real identity provider, was not done. Instead:
   - the migration is generated and its SQL inspected (`Docs/Testing/Evidence/InitialCreate.sql`);
   - a test checks that the migration matches the model;
   - JWT validation and claim mapping are tested with locally signed tokens through the Production host configuration.

   The filtered unique index and the CHECK constraint have **not** been exercised against a live SQL Server.

4. **Anonymous callers get `401` for unknown paths, not `404`.** The fallback authorization policy requires an authenticated user for every request, matched or not. As a result:
   - an anonymous probe cannot tell which paths exist;
   - in Production, `/swagger` returns `401` to anonymous callers and `404` to signed-in ones (API-11).

   This is deliberate. It differs from the original wording of API-11, which expected `404`.

5. **The acceptance tests share one InMemory host model.** All 59 Gherkin scenarios (90 runs) execute with Reqnroll 3.3.4 on .NET 10 and xUnit 2.9. They run in process, so they inherit limitation 1 and do not exercise SQL Server.
   - **Run-time tokens:** learner tokens are issued while a scenario runs, by evicting the cached options of the development scheme. This is a test-only technique and is sound only because tokens are issued in `Given` steps, never while parallel requests are running.
   - **`@production` scenarios:** they use locally signed JWTs and an InMemory database, not a real identity provider.

6. **The production identity provider is not confirmed.** Microsoft Entra ID is assumed. The code reads `email` (falling back to `preferred_username`) and `roles`. The claim names are constants in `AuthConstants`, so another provider may need a code change or claims mapping.

## Carried over from the design (still true)

- **Identities are linked by email.** A reassigned email at the identity provider would inherit the old learner's access. The follow-up is to store the provider's immutable subject id alongside the email.
- **The development tokens never expire.** They are acceptable only because they are restricted to Development and Testing; startup fails if they are configured anywhere else.
- **There is no token revocation and no rate limiting.**
- **Capacity and prerequisites cannot change after creation.** Changing them would need promotion when capacity grows, and a policy for learners already enrolled.
- **Eligibility of waitlisted learners is checked lazily.** A revoked prerequisite is detected only when that learner reaches the head of the queue. They are then skipped and removed with the reason `PREREQUISITES_NOT_MET: …`.
- **List endpoints have no pagination.** This covers courses, offerings, roster and waitlist.
- **Promotion loads an offering's whole waitlist** to plan it. That is fine at expected sizes; a very long waitlist would need FIFO batching.
- **The roster is sorted in memory.** The registration list is ordered by status and then queue in the application, because the order uses a computed rank. It has the same size limit as the waitlist point above.
