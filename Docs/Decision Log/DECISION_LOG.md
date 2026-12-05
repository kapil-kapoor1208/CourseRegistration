# Decision Log: Course Enrollment and FIFO Waitlist

This log records the design decisions and assumptions for this feature: what was decided, why, what else was considered, and **who made the call**. It complements [DESIGN.md](../Design/DESIGN.md), which describes the resulting design, and [openapi.yaml](../Design/openapi.yaml), which is the API contract.

**Origin** shows how each item was arrived at, because the assessment asks for candour about what AI contributed:

| Origin | Meaning |
|---|---|
| **User** | Decided by the candidate (product owner) directly. |
| **AI → User** | Proposed by the AI assistant (Claude Code); explicitly chosen or confirmed by the candidate. |
| **AI** | Proposed by the AI assistant and written into the spec; not yet explicitly confirmed. Open for review. |

**Status** is one of `Accepted`, `Proposed` (awaiting review), or `Superseded`.

---

## 1. Decision index

| ID | Date | Decision | Origin | Status |
|---|---|---|---|---|
| D-001 | 2026-12-05 | No starter project: build a standalone service | AI → User | Accepted |
| D-002 | 2026-12-05 | Rubric file unavailable: work to the PDF's acceptance criteria | User | Accepted |
| D-003 | 2026-12-05 | Language and test framework: C# / .NET with xUnit | User | Accepted |
| D-004 | 2026-12-05 | Interface: REST Web API, no frontend | User | Accepted |
| D-005 | 2026-12-05 | Persistence: EF Core with SQLite | User | **Superseded** by D-006 |
| D-006 | 2026-12-05 | Persistence: EF Core InMemory for Development, SQL Server for Production | User | Accepted |
| D-007 | 2026-12-05 | Include a minimal course catalog API (deviation from brief) | User | Accepted |
| D-008 | 2026-12-05 | Allow a learner to leave the waitlist through the drop endpoint | AI → User | Accepted |
| D-009 | 2026-12-05 | Ineligible learner at the waitlist head: skip **and remove** | AI → User | Accepted |
| D-010 | 2026-12-05 | Design-first: spec and OpenAPI before any code | User | Accepted |
| D-011 | 2026-12-05 | Learners identified by a unique email | User | Accepted |
| D-012 | 2026-12-05 | Authentication: static bearer tokens in Development, JWT/OIDC in Production | User | Accepted |
| D-013 | 2026-12-05 | Authorization: roles `Admin` and `Learner`; a Learner may act only on self | AI → User | Accepted |
| D-014 | 2026-12-05 | Only an Admin creates learners and sets completed courses | AI → User | Accepted |
| D-015 | 2026-12-05 | Prerequisite rule: learner must have completed **all** prerequisite codes | AI → User | Accepted |
| D-016 | 2026-12-05 | Ineligible learner at request time: reject (422), do not waitlist | AI → User | Accepted |
| D-017 | 2026-12-05 | One `Registration` table with a status lifecycle | AI → User | Accepted |
| D-018 | 2026-12-05 | Counts and waitlist positions are derived, not stored; FIFO by `QueueNumber` | AI → User | Accepted |
| D-019 | 2026-12-05 | Concurrency: per-offering lock, optimistic `Version` token, and SQL Server constraints | AI → User | Accepted |
| D-020 | 2026-12-05 | Each operation commits with one `SaveChanges` | AI → User | Accepted |
| D-021 | 2026-12-05 | Error model: ProblemDetails with a `code`; duplicate enroll → 409; repeat drop → 404 | AI → User | Accepted |
| D-022 | 2026-12-05 | Check order: 401 → 403 role → 400 → 403 ownership → 404 → 409/422 | AI → User | Accepted |
| D-023 | 2026-12-05 | Integer ids in URLs; email kept out of URLs and non-learner responses | AI → User | Accepted |
| D-024 | 2026-12-05 | Re-registration after leaving creates a new registration row | AI → User | Accepted |
| D-025 | 2026-12-05 | Capacity and prerequisites cannot change after creation | AI → User | Accepted |
| D-026 | 2026-12-05 | Target framework .NET 10 | AI → User | Accepted |
| D-027 | 2026-12-05 | Test approach: InMemory tests by default; SQL Server and JWT run optional | AI → User | Accepted |
| D-028 | 2026-12-05 | Acceptance criteria written as Gherkin feature files and run as BDD tests | User | Accepted |
| D-029 | 2026-12-05 | Gherkin runner: Reqnroll (SpecFlow's successor) rather than SpecFlow | AI → User | Accepted |
| D-030 | 2026-12-05 | Acceptance tests drive the HTTP API in process, set up state through the API, and check invariants after every scenario | AI → User | Accepted |
| D-031 | 2026-12-05 | Malformed route ids return 400 `VALIDATION_FAILED`, not a routing 404 | AI → User | Accepted |
| D-032 | 2026-12-05 | Separate `CourseRegistration.Service` layer; Core holds common entities and abstractions; data accessed via Core interfaces | User (abstraction style AI → User) | Accepted (amended by D-033) |
| D-033 | 2026-12-05 | Onion architecture: business rules (eligibility, promotion decision, state transitions) move into Core as pure domain services and entity methods; Service only orchestrates | AI → User | Accepted |
| D-034 | 2026-12-05 | Test strategy policies: coverage targets, fault-injection check, invariant-checker self-test, pure Core tests, check-order expectations | AI → User | Accepted |
| D-035 | 2026-12-05 | Retries discard tracked changes (`IUnitOfWork.DiscardChanges`) before reloading | AI → User | Accepted |
| D-036 | 2026-12-05 | In-process locks also serialise learner creation and catalog writes | AI → User | Accepted |
| D-037 | 2026-12-05 | `Error.CurrentState` carries the current registration on 409 duplicates | AI → User | Accepted |
| D-038 | 2026-12-05 | Lenient lookups: malformed course code on GET → 404; malformed list filter → empty list | AI → User | Accepted |
| D-039 | 2026-12-05 | Swagger on by default only in Development and Testing; anonymous callers get 401 for unknown paths | AI → User | Accepted |
| D-040 | 2026-12-05 | JWT claim mapping: `MapInboundClaims = false`, `email` with `preferred_username` fallback, `roles`; development tokens refused outside Development and Testing | AI → User | Accepted |
| D-041 | 2026-12-05 | `x-access` vendor extension and an automated check of the runtime document against `openapi.yaml` | AI → User | Accepted |
| D-042 | 2026-12-05 | InMemory concurrency finding kept as a characterisation test; the per-offering lock is the safeguard in Development | AI → User | Accepted |
| D-043 | 2026-12-05 | Coverage excludes generated code (migrations, source generators) | AI → User | Accepted |
| D-044 | 2026-12-05 | Acceptance step infrastructure: shared host and oracle, run-time learner tokens, stored-state snapshot | AI → User | Accepted |

---

## 2. Decisions

### D-001: No starter project, so build a standalone service
- **Context:** The brief says to work in a supplied starter project, or otherwise use a minimal service or CLI with an in-memory store. The `Code/` folder was empty and `Requirement/` held only the brief.
- **Decision:** Treat this as the "no starter" case and build a new, minimal service.
- **Origin:** The AI checked the workspace and reported the finding; the candidate confirmed.

### D-002: Rubric unavailable
- **Context:** The brief points to `Course-Registration-Rubric-Score.md`, which was not supplied.
- **Decision:** Proceed against the acceptance criteria, deliverables, and expectations listed in the PDF itself.
- **Origin:** User.

### D-003: C# / .NET with xUnit
- **Alternatives offered:** Java 17 with JUnit 5, Python with pytest, TypeScript with Jest.
- **Decision:** C# on .NET, tested with xUnit.
- **Origin:** User.

### D-004: REST Web API
- **Alternatives offered:** a service with a small CLI (the AI's initial recommendation, as closest to the brief's fallback), or a service with tests only.
- **Decision:** An ASP.NET Core Web API. No frontend, which the brief forbids.
- **Origin:** User.

### D-005: EF Core with SQLite (superseded)
- **Decision:** EF Core with SQLite as the single store.
- **Status:** Superseded by D-006 before any work was based on it.
- **Origin:** User.

### D-006: EF Core InMemory for Development, SQL Server for Production
- **Decision:** Choose the EF Core provider by environment: InMemory in Development and tests; Microsoft SQL Server in Production.
- **Assumption:** "SQL for Prod" means Microsoft SQL Server, as confirmed by the candidate (see AS-13).
- **Consequences:**
  - The InMemory provider has no transactions, constraints, or unique or filtered indexes, so correctness must come from application design (D-019, D-020).
  - Database constraints add protection on SQL Server only.
  - Tests on InMemory cannot prove SQL Server behaviour (see D-027).
- **Origin:** User.

### D-007: Include a minimal course catalog API
- **Context:** The brief says not to add a course catalog or a new database unless the starter requires one.
- **Decision:** Add create and read endpoints for courses (with prerequisites) and offerings (with capacity), with no updates, deletes, or search.
- **Rationale:** Offerings and prerequisite rules can then be set up through the API instead of hard-coded seed data.
- **Consequences:** This is a deliberate deviation from the brief, recorded in DESIGN.md §1. It is kept thin so the enrollment slice stays the focus.
- **Origin:** User. Earlier, the AI had proposed seeding a single offering from configuration without a catalog API.

### D-008: Leave the waitlist through the drop endpoint
- **Decision:** `DELETE /offerings/{id}/registrations/{learnerId}` also applies to a waitlisted learner. They become `LeftWaitlist`; no seat opens and nobody is promoted.
- **Rationale:** Small, and without it a waitlisted learner has no way out.
- **Consequences:** Goes slightly beyond the brief, which mentions dropping enrolled learners only. Flagged as an addition.
- **Origin:** AI → User.

### D-009: Ineligible learner at the waitlist head: skip and remove
- **Context:** The brief requires a stated, consistently applied policy for an ineligible learner who reaches the front of the queue.
- **Alternatives:** Skip but keep their place, re-checking them on each later promotion.
- **Decision:** Skip **and remove**. The registration becomes `RemovedIneligible` with the missing prerequisites recorded, and promotion continues to the next learner. The removed learner may request again later and joins the back of the queue.
- **Rationale:** No one can block the head indefinitely, FIFO stays easy to reason about, and the history row explains every removal.
- **Trade-off:** A learner who regains eligibility loses their original place.
- **Origin:** AI → User. The AI recommended this option; the candidate selected it.

### D-010: Design first, no code yet
- **Decision:** Produce the design specification, component diagram, and OpenAPI definition before any implementation. `openapi.yaml` is the source of truth for the contract.
- **Origin:** User; the AI suggested the "source of truth" convention.

### D-011: Learners identified by a unique email
- **Decision:** Every learner has a required `email`. It is:
  - unique, compared case-insensitively
  - stored trimmed and lower-cased
  - impossible to change after creation

  It links an authenticated caller to their learner record. The integer `learnerId` stays the key in URLs and relationships.
- **Enforcement:** Checked under a learner-creation lock in the app, which works on InMemory. On SQL Server, a unique index also enforces it. A duplicate returns `409 LEARNER_EMAIL_EXISTS`.
- **Origin:** User; the AI chose the enforcement and normalization details.

### D-012: Authentication by environment
- **Context:** The brief lists identity integration as out of scope unless required, so this is a deliberate deviation at the candidate's request.
- **Decision:**
  - *Development:* simple static bearer tokens from `appsettings.Development.json`, each mapped to an email and roles.
  - *Production:* a separate scheme that validates JWT access tokens from an external OpenID Connect provider, such as Microsoft Entra ID. The API never issues tokens.
- **Safeguards (AI-proposed):**
  - The development scheme is registered only in the Development or test host.
  - The app refuses to start in Production if development tokens are configured.
  - Tokens are never logged.
  - Sample tokens use the reserved `example.test` domain.
- **Origin:** User, for the two-scheme approach; the AI proposed the mechanism and safeguards.

### D-013: Roles and authorization policies
- **Decision:**
  - Roles are `Admin` (registrar) and `Learner`.
  - Policies are `Authenticated` (the fallback), `AdminOnly`, and the resource-based `SelfOrAdmin`. A Learner may enroll, drop, or view only their own `learnerId`; an Admin may act for anyone.
  - The roster and the full waitlist are Admin-only, because they reveal other learners. A learner sees their own position through their registration.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-014: Admin-only learner creation and completed courses
- **Decision:** Only an Admin can create learner records and replace completed courses. There is no self-registration.
- **Rationale:** Learners must not be able to declare their own completions and bypass the prerequisite rule.
- **Consequence:** A user who signs in without a learner record can read the catalog but cannot enroll (`403`) until an Admin creates the record.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-015: Prerequisite rule
- **Decision:** A course has zero or more prerequisite course codes. A learner is eligible when their completed course codes contain **all** of them. Codes are compared case-insensitively.
- **Alternatives considered:** "any of" rules, minimum grades, or a configurable policy engine. The brief rules out a policy engine.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-016: Ineligible learner at request time
- **Decision:** Reject with `422 PREREQUISITES_NOT_MET`, listing the missing codes. The learner is **not** placed on the waitlist.
- **Rationale:** The brief says *eligible* learners join the waitlist, and early rejection gives immediate feedback.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-017: Single `Registration` table with a status lifecycle
- **Alternatives:** Separate `Enrollment` and `WaitlistEntry` tables.
- **Decision:**
  - One table with the statuses `Enrolled`, `Waitlisted`, `Dropped`, `LeftWaitlist`, and `RemovedIneligible`.
  - At most one **active** row (`Enrolled` or `Waitlisted`) per learner and offering.
  - Rows are never deleted.
- **Rationale:** "Enroll only once" becomes a single check backed by a single index, and the history is kept.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-018: Derived counts and positions; FIFO by `QueueNumber`
- **Decision:**
  - Enrolled and waitlisted counts and waitlist positions are computed from registration rows, never stored.
  - FIFO order uses a monotonic `QueueNumber`, issued from `Offering.NextQueueNumber` within the same unit of work.
- **Rationale:** There are no counters to drift, and no renumbering is needed when someone leaves the queue. Ordering does not depend on clocks or identity-column behaviour.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-019: Concurrency approach
- **Alternatives:** `SERIALIZABLE` or `UPDLOCK` database transactions, or SQLite `BEGIN IMMEDIATE`, which belonged to the superseded D-005.
- **Decision:**
  1. A per-offering in-process `SemaphoreSlim` held from first read to commit.
  2. An application-managed `Offering.Version` concurrency token, with up to 3 retries before returning `409 CONCURRENCY_CONFLICT`.
  3. SQL Server-only constraints as a backstop: a filtered unique index on active registrations, a unique email index, and a capacity `CHECK`.
- **Rationale:** This behaves the same on InMemory, which has no transactions, and still protects a multi-instance SQL Server deployment.
- **To verify:** that the InMemory provider honours the concurrency token in the target EF Core version.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-020: One `SaveChanges` per operation
- **Decision:** Enroll and drop, including every promotion and skip a drop triggers, each commit in a single `SaveChanges`.
- **Rationale:** All-or-nothing on both providers. Failed requests leave no partial state.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-021: Error model and status codes
- **Decision:**
  - Errors use RFC 9457 `application/problem+json` with a machine-readable `code`.
  - Duplicate enroll returns `409 ALREADY_ENROLLED` or `409 ALREADY_WAITLISTED`, with the current registration.
  - A repeat or invalid drop returns `404 NOT_REGISTERED`.
  - The drop response lists every side effect: promoted learner, skipped learners, and seat counts.
- **Alternatives:** An idempotent `200` replay for duplicate enrolls, or `204` for repeat drops. Rejected because the brief asks for *clear results*.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-022: Order of checks
- **Decision:** `401` (authentication) → `403` (role) → `400` (validation) → `403` (ownership) → `404` (existence) → `409`/`422` (business rules).
- **Rationale:** Checking ownership before existence stops a learner from learning which learner ids exist.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-023: Identifiers and personal data
- **Decision:**
  - Integer ids appear in URLs, never emails.
  - `email` appears only in `Learner` responses, which only that learner or an Admin can read.
  - Logs refer to learners by `learnerId`.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-024: Re-registration after leaving
- **Decision:** After `Dropped`, `LeftWaitlist`, or `RemovedIneligible`, a new request creates a new registration row under the normal rules. "Enroll only once" is read as *at most one active registration*.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-025: Capacity and prerequisites cannot change
- **Decision:** There are no update endpoints for capacity or prerequisites.
- **Rationale:** Keeps the "waitlist is empty while seats are free" rule simple. Changing capacity would need promotion when capacity increases, and a policy for already-enrolled learners.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-026: Target .NET 10
- **Context:** The installed SDKs are 6.0, 10.0, and 11.0. .NET 10 is the current long-term-support release.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-027: Test approach
- **Decision:**
  - Service tests and `WebApplicationFactory` API tests run on InMemory with development tokens.
  - The suite includes an invariant checker and parallel concurrency tests.
  - A SQL Server and JWT integration run (LocalDB or a container, with locally signed JWTs) is an optional follow-up, not part of the default `dotnet test`.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-028: BDD acceptance tests in Gherkin
- **Decision:**
  - Express the acceptance criteria as Gherkin `.feature` files in `tests/CourseRegistration.AcceptanceTests/Features`, one file per capability:
    - Enrollment
    - Prerequisites
    - DropAndPromotion
    - InvalidRequests
    - Concurrency
    - Authentication
    - Authorization
    - LearnerIdentity
  - Run the feature files as automated tests.
  - Document them in DESIGN.md §10.1.
- **Rationale:** The acceptance criteria become readable for reviewers and are verified by execution. Tags (`@AC1` … `@AC6`) trace each scenario back to its criterion.
- **Consequences:** Adds a test project and a BDD runner dependency. The xUnit unit and API tests remain for fine-grained cases.
- **Origin:** User, who asked for SpecFlow tests with Gherkin feature files. The AI wrote the scenarios.

### D-029: Gherkin runner, Reqnroll rather than SpecFlow
- **Context:** SpecFlow was requested. SpecFlow reached end of life on 2024-12-31 and is no longer maintained. That is a risk on .NET 10.
- **Alternatives:**
  - SpecFlow, as requested.
  - Reqnroll, the open-source successor. It reads the same Gherkin and keeps SpecFlow-compatible binding attributes.
  - xBehave or LightBDD, which have no Gherkin files.
- **Decision:** Reqnroll with its xUnit integration. The feature files are unaffected by the choice.
- **Consequences:** DESIGN.md names Reqnroll as the runner. Step definitions will use Reqnroll packages and namespaces.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-030: How acceptance tests run
- **Decision:**
  - Steps call the real HTTP API through `WebApplicationFactory`, using the development token scheme. Learners get their own tokens, and the registrar has an Admin token.
  - `Given` steps set up state through the API, not by writing to the database.
  - Each scenario gets a fresh host and InMemory database.
  - "Unchanged state" is checked against a recorded snapshot.
  - An `AfterScenario` hook runs the invariant checker (I1–I5, I8).
  - Concurrency steps release parallel requests from a shared barrier.
- **Rationale:** Exercises authentication, validation, mapping and rules together. Every scenario starts from a state the API can actually produce, and each scenario also checks the invariants.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-031: Malformed route ids return 400
- **Decision:** Route parameters `{offeringId}` and `{learnerId}` have no route constraints. A non-integer or non-positive id returns `400 VALIDATION_FAILED`.
- **Alternative:** `:int` route constraints, which would return a routing `404` and blur "malformed" with "not found".
- **Origin:** AI → User. Proposed by the AI, while writing `InvalidRequests.feature`; accepted by the candidate on 2026-12-05.

### D-032: Service layer, and Core limited to common entities and abstractions
- **Context:** The design originally had `CourseRegistration.Core` hold both the entities and the business services. The candidate asked to split it.
- **Decision:**
  - **`CourseRegistration.Service` (new)** holds the business rules and use cases: `CatalogService`, `LearnerService`, `RegistrationService`, `PrerequisitePolicy`, the locks, and the retries. It sits between the API controllers and Infrastructure. *(Amended by D-033: `PrerequisitePolicy` and the promotion decision moved into Core, and Service now only orchestrates.)*
  - **`CourseRegistration.Core`** keeps only common entities and generic building blocks:
    - entities and enums
    - `Result<T>`, `Error`, and `ErrorCode`
    - `ConcurrencyConflictException`
    - normalisation helpers
    - the persistence abstractions `IUnitOfWork` and the query-specific repository interfaces
  - **`CourseRegistration.Infrastructure`** implements those interfaces with EF Core. `EfUnitOfWork` turns `DbUpdateConcurrencyException` into `ConcurrencyConflictException`.
  - **Dependency rules:** Api → Service → Core ← Infrastructure. The Api references Infrastructure only to register it, through `AddInfrastructure()` in `Program.cs`. Controllers never touch the `DbContext`.
- **Alternatives:** Strict layering where Service calls Infrastructure and uses `RegistrationDbContext` directly (Api → Service → Infrastructure → Core). It needs less code, but the business rules would depend on EF Core.
- **Rationale:**
  - The business rules don't depend on EF Core.
  - The Service layer can be tested against any implementation of the interfaces.
  - The single-`SaveChanges` rule (D-020) and the concurrency retry (D-019) are expressed through `IUnitOfWork` and a Core exception, so no EF type reaches the Service layer.
- **Consequences:**
  - One more project, and a repository and unit-of-work layer (new user story US-0.6, about +0.5 h).
  - DESIGN.md §3.1, §3.2, §3.2.1, §3.4, §6, §6.3, §8.5 and §9 are updated.
  - The implementation plan and user stories are updated.
- **Origin:** User, for the split. The AI proposed the folder structure and the abstraction style ("interfaces in Core"); the candidate chose it over the strict-layering alternative and approved the structure.

### D-033: Onion architecture, with business rules in Core
- **Context:** The candidate asked whether the structure from D-032 follows Onion architecture. The AI's review found that it does in dependency direction and in where the repository interfaces live. The gap: the business rules (the prerequisite check, the promotion and skip-and-remove logic, and the state changes) sat in Service, the application ring, while the Core entities only held data (an "anemic domain").
- **Alternatives:**
  - **Option A:** keep the rules in Service and record it as a deliberate departure from strict Onion.
  - **Option B:** move the pure rules into the domain rings. This was recommended and chosen.
- **Decision (Option B):**
  - **Core / DomainServices:** `PrerequisitePolicy` (missing codes) and `WaitlistPromotion.Plan(seats, waitlist, prerequisites)`, which returns a `PromotionPlan` of promoted and skipped learners. Both are pure functions with no I/O.
  - **Core / Entities:** `Registration` gets lifecycle transition methods (`Enroll`, `Waitlist`, `Promote`, `Drop`, `LeaveWaitlist`, `RemoveIneligible`) that reject invalid transitions. `Offering` gets `HasFreeSeat` and `IssueQueueNumber`.
  - **Service:** orchestration only. Each use case follows the same steps: lock → load through repositories → call the Core rules → apply the decisions → one `SaveChangesAsync` → retry on conflict.
- **Rationale:**
  - The trickiest rules in the brief, FIFO order and skip-and-remove, become pure functions that can be unit-tested without a database.
  - The code sits where an Onion reviewer expects it.
  - Dependency direction is unchanged.
- **Consequences:**
  - About +0.25 h (US-5.3), and new pure test suites in `Tests/Core/`.
  - Promotion loads an offering's whole waitlist for planning. Waitlist length is not bounded by capacity, so a very long waitlist would need batching. This is listed in DESIGN §12.
  - DESIGN.md §3.1, §3.2, §3.2.1, new §3.2.2 (Onion mapping), §3.4, §6, §6.3 and §12 updated; stories US-4.4, US-5.2 and US-5.3 updated.
- **Origin:** AI → User. The AI identified the gap and recommended Option B; the candidate chose it.

### D-034: Test strategy policies
- **Context:** Writing [Test_Strategy.md](../Testing/Test_Strategy.md) required several testing policies that earlier decisions had not set.
- **Decision:**
  1. **Coverage targets** (coverlet, line coverage): Core ≥ 95%, Service ≥ 90%, solution ≥ 85%. They are a guide for review, not a goal to pad.
  2. **Fault-injection check (NF-02):** for 6 critical rules, deliberately introduce the bug and confirm the named tests fail. This is the main evidence that AI-written tests actually test something (AC7).
  3. **The invariant checker is tested itself (SUP-01),** so the oracle used by every test is trustworthy.
  4. **Concurrency stability:** the concurrency suites must pass 10 consecutive runs before M5 closes.
  5. **A fake `IUnitOfWork`** is used for failure and retry injection (SVC-DRP-06, SVC-CON-07). Otherwise, Service tests use the real Infrastructure on InMemory.
  6. **Expected check order** (from D-022), made concrete in API-04: a Learner posting an invalid body to an Admin endpoint gets 403 (role before validation); an invalid body on their own enroll gets 400 (validation before ownership).
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-035: Retries discard tracked changes before reloading
- **Context:** D-019 retries an operation up to 3 times after a concurrency conflict. If the same scoped `DbContext` is reused, the failed attempt's changes are still tracked and would be saved by the next attempt.
- **Decision:** `IUnitOfWork` gains `DiscardChanges()`, which `EfUnitOfWork` implements as `ChangeTracker.Clear()`. `ConcurrencyRetry` calls it before every new attempt, so each attempt starts from a fresh read.
- **Alternative:** a new DI scope per attempt. That is heavier, and it would leak scope handling into the Service layer.
- **Evidence:** SVC-CON-07 (a fault injected through a scripted unit of work, then a successful retry).
- **Origin:** AI → User. Proposed by the AI while implementing D-019; accepted by the candidate on 2026-12-05.

### D-036: In-process locks also serialise learner creation and catalog writes
- **Decision:** `LearnerCreationLock` and `CatalogWriteLock` are single-process async locks around the "check unique, then insert" steps. Without them, two parallel creates with the same email or code would both pass the existence check. InMemory has no unique index to stop the second, so it would persist a duplicate.
- **Consequence:** On SQL Server the unique indexes remain the real guarantee across instances. The locks make Development behave the same way.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-037: `Error.CurrentState` for 409 duplicates
- **Decision:** The Core `Error` record has an optional `CurrentState` (object), set by the Service on `ALREADY_ENROLLED` and `ALREADY_WAITLISTED`. The API writes it as the `currentRegistration` ProblemDetails extension that the contract requires.
- **Alternative:** a dedicated `DuplicateRegistrationError` subtype. It is more strongly typed, but needs more ceremony for a single use.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-038: Lenient lookups for malformed course codes
- **Decision:**
  - `GET /api/courses/{code}` with a code that fails the format check returns `404 COURSE_NOT_FOUND`, not `400`. No such course can exist, and the code is a natural key, not an id.
  - A malformed `courseCode` filter on `GET /api/offerings` returns an empty list.
  - Integer ids keep D-031 (`400`).
- **Origin:** AI → User. Proposed by the AI to match `openapi.yaml`, which declares no 400 response for these operations; accepted by the candidate on 2026-12-05.

### D-039: Swagger exposure and unknown paths
- **Decision:**
  - `Swagger:Enabled` defaults to `true` in Development and Testing and `false` elsewhere. Configuration can override it.
  - The fallback authorization policy requires an authenticated user for **every** request, so an anonymous request to a path that does not exist (including `/swagger` in Production) gets `401`, not `404`. Signed-in callers get `404`.
- **Consequence:** API-11 now asserts both outcomes. Recorded in LIMITATIONS.md.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-040: JWT claim mapping and the development-token guard
- **Decision:**
  - JwtBearer runs with `MapInboundClaims = false`, `NameClaimType = "email"` and `RoleClaimType = "roles"`.
  - `CurrentUser` falls back to `preferred_username` when the token has no `email` claim, as Entra ID access tokens often omit `email`.
  - Startup throws if `Authentication:DevTokens` is configured in any environment other than Development or Testing (§8.2).
  - Development tokens are compared by SHA-256 hash with `CryptographicOperations.FixedTimeEquals`.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05. The claim names still depend on the open item about the production identity provider.

### D-041: `x-access` and the contract check
- **Decision:**
  - Each action carries an `[Access]` attribute, emitted as the `x-access` extension that `openapi.yaml` uses (Any, Admin, SelfOrAdmin).
  - Operation ids come from the action names.
  - Test API-10 parses `openapi.yaml` and fails if the runtime document differs in paths, methods, operation ids, response codes, `x-access` or the security scheme.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-042: InMemory concurrency finding
- **Finding:** In EF Core 10.0.15, InMemory **does** enforce the `Version` concurrency token, which closes the DESIGN §13 item. However, it is not transactional: the losing `SaveChanges` throws, but the rows it inserted remain.
- **Decision:**
  - Keep SVC-CON-06 as a characterisation test that documents this behaviour.
  - Rely on the per-offering lock, under which this race cannot occur.
  - Correct the `EfUnitOfWork` documentation.
  - SQL Server is unaffected because `SaveChanges` is one transaction.
- **Origin:** AI → User. Proposed by the AI and recorded in LIMITATIONS.md; accepted by the candidate on 2026-12-05.

### D-043: Coverage excludes generated code
- **Decision:** `tests/coverage.runsettings` excludes EF Core migrations and source-generator output (regex generators under `obj/`) from coverage. They are tool output; a separate test checks that the migration matches the model.
- **Result:** Core 99%, Service 96%, Infrastructure 99%, Api 92%, 95% overall, which meets the D-034 targets.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

### D-044: Acceptance step infrastructure
- **Context:** Implementing the Reqnroll step definitions (F8) required choices that D-030 left open.
- **Decision:**
  - **Shared host and oracle.** `ApiFactory`, `ProductionHost` and `InvariantChecker` are compiled into the acceptance project from the xUnit project's `Support/` folder as linked source files. Both suites therefore use one host set-up and one invariant oracle. Referencing the test assembly was rejected: a test project referencing another test project is fragile.
  - **Run-time learner tokens.** Each learner a scenario creates gets their own development token. A post-configure step appends the issued tokens to the `DevBearerToken` options, and `IOptionsMonitorCache.TryRemove` evicts the cached options so the next request sees them. Authentication still goes through the real handler, so D-030 holds.
  - **One HTTP client per scenario.** Each request carries the acting user's token, so parallel requests from 50 learners share one client.
  - **Stored-state snapshot.** "The state is unchanged" compares the stored offering (capacity, queue counter, version) and every registration row. This is stricter than comparing API-visible counts.
  - **Then steps do not overwrite the response under test.** Assertion reads (roster, waitlist, offering) use a separate admin read that does not replace the last response.
- **Alternatives:**
  - Pre-configuring a fixed pool of tokens. This was rejected because scenarios create arbitrary learners and identities.
  - A test-only authentication handler. This was rejected because it would bypass the real development scheme.
- **Evidence:**
  - 90 of 90 scenario runs pass.
  - The concurrency scenarios passed 10 consecutive runs.
  - Each of 7 deliberate bugs makes named scenarios fail (`Docs/Testing/Evidence/fault-injection-acceptance.txt`).
  - A probe confirmed that the `AfterScenario` invariant hook fails a scenario when it reports a violation.
- **Origin:** AI → User. Proposed by the AI; accepted by the candidate on 2026-12-05.

---

## 3. Assumptions

| ID | Assumption | Related decision | Origin | Status |
|---|---|---|---|---|
| AS-01 | Eligibility requires **all** prerequisite codes to be completed; codes are case-insensitive. | D-015 | AI → User | Accepted |
| AS-02 | Eligibility is checked at the enroll request and again at promotion, but never re-checked for learners already enrolled. | D-009, D-016 | AI → User | Accepted |
| AS-03 | Ineligible learners are rejected at request time and never waitlisted. | D-016 | AI → User | Accepted |
| AS-04 | An ineligible learner at the waitlist head is skipped and removed, then promotion continues. | D-009 | AI → User | Accepted |
| AS-05 | "Enroll only once" means at most one **active** registration per learner and offering. | D-017, D-024 | AI → User | Accepted |
| AS-06 | A waitlisted learner may leave the waitlist; no seat opens and nobody is promoted. | D-008 | AI → User | Accepted |
| AS-07 | A drop by a learner with no active registration is a clear `404 NOT_REGISTERED` and changes nothing. | D-021 | AI → User | Accepted |
| AS-08 | Capacity is 1–1000, set at creation, and cannot change. | D-025 | AI → User | Accepted |
| AS-09 | A drop normally frees exactly one seat, so at most one learner is promoted per drop; the loop still handles any number of ineligible learners at the head. | D-009 | AI → User | Accepted |
| AS-10 | A revoked prerequisite on a waitlisted learner is detected lazily, only when they reach the head of the queue. | D-009 | AI → User | Accepted |
| AS-11 | Learner email is unique, case-insensitive, and cannot change. | D-011 | User (details AI) | Accepted |
| AS-12 | The Production identity provider issues a **verified, stable** `email` claim and a `roles` claim. | D-012 | AI → User | Accepted |
| AS-13 | "SQL for Prod" means **Microsoft SQL Server**. | D-006 | AI → User (clarified) | Accepted |
| AS-14 | A single course offering is the unit of consistency; different offerings are independent and can run in parallel. | D-019 | AI → User | Accepted |
| AS-15 | No real personal data, credentials, or secrets appear in source, tests, prompts, or records. Development tokens are fake and not secrets. | D-012 | AI → User | Accepted |

---

## 4. Open items

| Item | Needed from |
|---|---|
| Confirm the Production identity provider (Microsoft Entra ID assumed as the example) and the role names | Candidate |
| ~~Verify that EF Core InMemory honours the `Version` concurrency token (D-019)~~ Closed by D-042: enforced, but not transactional | Implementation (done) |
| Run the optional SQL Server and real identity-provider integration check (INF-05) | Follow-up |
| Consider storing the provider's immutable subject id alongside email, so a reassigned email cannot inherit access | Follow-up |

---

## 5. Change history

| Date | Change |
|---|---|
| 2026-12-05 | Log created. Captures decisions D-001 to D-027 and assumptions AS-01 to AS-15 from the requirement analysis and the design sessions. D-005 (SQLite) recorded as superseded by D-006. |
| 2026-12-05 | Candidate accepted D-013 (roles and authorization policies), D-014 (Admin-only learner creation and completed courses), D-015 (all-of prerequisite rule), and D-016 (reject ineligible learners at request time). Origin changed to AI → User and status to Accepted. Linked assumptions AS-01, AS-02, and AS-03 marked Accepted. Open review range narrowed to D-017 to D-027. |
| 2026-12-05 | Added D-028 (Gherkin BDD acceptance tests, accepted at the candidate's request), plus proposed D-029 (Reqnroll vs SpecFlow), D-030 (acceptance-test execution approach) and D-031 (malformed route ids → 400). Feature files created under `tests/CourseRegistration.AcceptanceTests/Features`; DESIGN.md §3.2, §5, §10.1 and §13 updated. |
| 2026-12-05 | Candidate accepted D-026 (target .NET 10); origin changed to AI → User and status to Accepted. Candidate also confirmed D-028 (Gherkin BDD acceptance tests), which was already recorded as Accepted. Open review list now D-017 to D-025, D-027, and D-029 to D-031. |
| 2026-12-05 | Candidate accepted D-029 (Reqnroll as the Gherkin runner); origin changed to AI → User and status to Accepted. Runner open item removed. DESIGN.md header, §10.1 and §13 updated to name Reqnroll. Open review list now D-017 to D-025, D-027, D-030, and D-031. |
| 2026-12-05 | Candidate accepted D-017 to D-025 (registration model, derived counts and FIFO queue numbers, concurrency approach, single SaveChanges, error model, check order, identifiers and personal data, re-registration, immutable capacity and prerequisites); origin changed to AI → User and status to Accepted. Linked assumptions AS-05, AS-07, AS-08, and AS-14 marked Accepted. Open review list now D-027, D-030, and D-031. |
| 2026-12-05 | DESIGN.md §10.1: the `@D-0xx` tag description now says these tags trace scenarios to policies that go beyond the brief (D-008, D-024). Previously it wrongly said the decisions were still under review. |
| 2026-12-05 | Candidate accepted D-027 (test approach), D-030 (acceptance-test execution approach), and D-031 (malformed route ids → 400); origin changed to AI → User and status to Accepted. **All decisions D-001 to D-031 are now Accepted** (D-005 Superseded). Open review list now covers assumptions AS-09, AS-10, AS-12, AS-13, and AS-15 only. |
| 2026-12-05 | Candidate accepted AS-09, AS-10, AS-12, and AS-15. Candidate clarified AS-13: "SQL for Prod" means **Microsoft SQL Server**, with the earlier "or Azure SQL" wording dropped from AS-13, D-006, and DESIGN.md A13. **All decisions and assumptions are now Accepted**; the open items left are confirming the Production identity provider and role names, an implementation-time check, and a follow-up. |
| 2026-12-05 | Added D-032 (separate Service layer; Core limited to common entities and abstractions; data access through Core interfaces), accepted by the candidate after reviewing the proposed folder structure. DESIGN.md, Implementation_Plan.md and Feature_and_UserStories.md updated: new story US-0.6; estimates now 42 stories and 12.5 h + 0.25 h optional. |
| 2026-12-05 | Added D-033 (Onion alignment: pure domain services and entity transitions in Core, Service orchestrates), chosen by the candidate (Option B). D-032 annotated as amended. DESIGN.md and the plan files updated; estimates now 42 stories and 12.75 h + 0.25 h optional, with the cut line at about 9 h. |
| 2026-12-05 | Testing documents created in `Docs/Testing/` (strategy, 71 test cases plus 59 acceptance scenarios, traceability matrix). Added proposed D-034 (test strategy policies). DESIGN.md §10 now links to the testing documents. |
| 2026-12-05 | Implementation of F0–F7, F9 and F10 (BDD step definitions F8 deferred by the candidate). Added proposed D-035 to D-043 for decisions made while coding. Closed the InMemory concurrency-token open item (D-042). 164 xUnit tests pass; evidence is in `Docs/Testing/Evidence`. |
| 2026-12-05 | At the candidate's request, the Development seed data gained course CS401 (requires CS101), offering 2 (CS401, 2027-Spring, capacity 2), and learners C and D (both have completed CS101), with development tokens `dev-learner-c-token` and `dev-learner-d-token`. No decision changed; README.md, DESIGN.md §8.2, openapi.yaml and US-0.2 were updated. |
| 2026-12-05 | README.md "Authentication in Development" now maps each development token to its seeded learner id and completed courses. The runtime Swagger description and DESIGN.md §8.2 list all five tokens. No decision changed. |
| 2026-12-05 | F8 implemented at the candidate's request: Reqnroll step definitions for all 59 scenarios (90 runs), all passing. Added proposed D-044 (acceptance step infrastructure). DESIGN.md §10.1 and §13, README.md, LIMITATIONS.md and AI-Usage.md updated. |
| 2026-12-05 | Candidate accepted D-034 (test strategy policies) and D-035 to D-044 (implementation-time decisions). Origin changed to AI → User and status to Accepted. **All decisions D-001 to D-044 are now Accepted** (D-005 Superseded). The open items left are the production identity provider, the optional SQL Server and identity-provider run (INF-05), and the subject-id follow-up. |
