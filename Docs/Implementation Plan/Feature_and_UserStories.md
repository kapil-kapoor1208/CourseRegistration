# Features and User Stories

These are the high-level features and the user stories that implement the design in [DESIGN.md](../Design/DESIGN.md). The API contract is [openapi.yaml](../Design/openapi.yaml), and the accepted decisions are in [DECISION_LOG.md](<../Decision Log/DECISION_LOG.md>). The build order and estimates are in [Implementation_Plan.md](Implementation_Plan.md).

**Conventions**
- **Feature IDs** run `F0`–`F10`. **Story IDs** are `US-<feature>.<n>`.
- **Priority** uses MoSCoW:
  - **Must**: required by the brief's acceptance criteria or deliverables.
  - **Should**: requested by the product owner, beyond the brief.
  - **Could**: optional within the timebox.
- **Size** is an hour estimate for build plus tests.
- **Acceptance** gives the testable conditions and the Gherkin scenarios that prove them. Feature files live in [`Code/tests/CourseRegistration.AcceptanceTests/Features/`](../../Code/tests/CourseRegistration.AcceptanceTests/Features).
- **Actors:**
  - **Learner:** role `Learner`, acting on their own record.
  - **Registrar:** role `Admin`.
  - **Developer:** the person building and running the service.
  - **Operator:** the person running Production.

---

## Feature overview

| ID | Feature | Purpose | Priority | Stories | Size (h) | Brief AC |
|---|---|---|---|---|---|---|
| F0 | Solution foundation | Layered projects (Api, Service, Core, Infrastructure), persistence abstractions, error model, OpenAPI, test harness | Must | 6 | 1.75 | Deliverable: runnable code |
| F1 | Course catalog | Create and read courses (with prerequisites) and offerings (with capacity) | Should (D-007) | 3 | 0.75 | Supports AC1 and AC4 setup |
| F2 | Learner registry | Learners with a unique email and completed courses | Should (D-011) | 4 | 1.0 | Supports AC1 and AC4 |
| F3 | Authentication and authorization | Development tokens, Production JWT, role and ownership policies | Should (D-012–D-014) | 5 | 1.5 | — (product-owner request) |
| F4 | Enrollment and waitlist join | Enroll if a seat is free and the learner is eligible; otherwise join the waitlist once | **Must** | 4 | 1.25 | AC1, AC2, AC4, AC5 |
| F5 | Drop and FIFO promotion | Drop opens a seat; promote the earliest eligible learner; skip and remove ineligible ones | **Must** | 4 | 1.5 | AC3, AC4, AC5 |
| F6 | Registration queries | Active registration with position, roster and history, waitlist | Must | 3 | 0.5 | AC2, AC3 (observability) |
| F7 | Concurrency and data integrity | Per-offering lock, `Version` token and retries, invariant checker | **Must** | 3 | 1.0 | AC6, AC5 |
| F8 | Acceptance test automation | Reqnroll step definitions for all 59 scenarios | Must (D-028) | 4 | 2.0 | AC6 (tests) |
| F9 | Production persistence | SQL Server provider, migrations, constraints | Should (D-006) | 3 | 1.0 | — |
| F10 | Documentation and submission | README, limitations, AI-use record, final review | **Must** | 3 | 0.75 | AC7 and all deliverables |
| | **Total** | | | **42** | **13.0** | |

---

## F0: Solution foundation

**Goal:** a building, runnable, testable skeleton that every other feature plugs into.

### US-0.1: Solution and project structure
*As a developer, I want the solution split into Api, Service, Core, Infrastructure and test projects, so that the business rules sit in their own layer between the controllers and persistence.*
- **Priority:** Must · **Size:** 0.25 h · **Refs:** DESIGN §3.2, §3.2.1, §3.4, D-026, D-032
- **Acceptance:**
  - The solution `CourseRegistration.sln` targets `net10.0`. It contains `src/CourseRegistration.Api`, `.Service`, `.Core`, and `.Infrastructure`, plus `tests/CourseRegistration.Tests` (xUnit) and `.AcceptanceTests` (Reqnroll + xUnit). Folders follow DESIGN §3.4.
  - **Project references follow the dependency rules:**
    - Api → Service and Core. The Api references Infrastructure only for `AddInfrastructure()` in `Program.cs`.
    - Service → Core.
    - Infrastructure → Core.
    - Core → nothing.
  - Service and Core reference **no** ASP.NET or EF Core packages.
  - `dotnet build` succeeds with warnings treated as errors.

### US-0.2: Environment-based EF Core provider
*As a developer, I want the app to use EF Core InMemory in Development and SQL Server in Production, so that I can run locally with no database setup.*
- **Priority:** Must · **Size:** 0.25 h · **Refs:** DESIGN §3.3, D-006
- **Acceptance:**
  - `AddInfrastructure()` registers `RegistrationDbContext` with the InMemory provider when the environment is `Development` or `Testing`, and with SQL Server otherwise.
  - Each test host can use a uniquely named InMemory database.
  - Development starts with seed data: sample courses, two offerings, and learners whose emails match the development tokens.
  - No connection string is committed.

### US-0.3: Error model and result mapping
*As an API client, I want every error returned as ProblemDetails with a machine-readable `code`, so that I can handle failures reliably.*
- **Priority:** Must · **Size:** 0.25 h · **Refs:** DESIGN §5, D-021, D-031, openapi `Problem`
- **Acceptance:**
  - Service operations return Core's `Result<T>` (success, or an `ErrorCode` with details) rather than throwing exceptions.
  - A single mapper converts each result to an HTTP status and `application/problem+json` with `code`. It adds `errors`, `missingPrerequisites`, or `currentRegistration` where relevant.
  - Model-binding failures, including malformed route ids and unknown JSON properties, return `400 VALIDATION_FAILED`.
  - Unhandled exceptions return a generic 500 ProblemDetails with no stack trace.

### US-0.4: OpenAPI document and Swagger UI
*As a developer, I want Swagger UI in Development, so that I can explore and try the API.*
- **Priority:** Must · **Size:** 0.25 h · **Refs:** D-010, openapi.yaml
- **Acceptance:**
  - The runtime OpenAPI document is served, with Swagger UI in Development only.
  - The bearer security scheme is shown, with an **Authorize** button.
  - Endpoints, schemas and status codes match `docs/openapi.yaml`, which is the source of truth.

### US-0.5: Test harness
*As a developer, I want a shared test host and fixtures, so that API and acceptance tests start from a clean, isolated state.*
- **Priority:** Must · **Size:** 0.25 h · **Refs:** D-027, D-030
- **Acceptance:**
  - A `WebApplicationFactory<Program>` subclass sets the `Testing` environment, gives each instance a unique InMemory database, and registers test development tokens.
  - A helper creates an `HttpClient` carrying a given bearer token.
  - A `TimeProvider` is injectable, so timestamps are deterministic.

### US-0.6: Persistence abstractions and EF implementations
*As a developer, I want the Service layer to reach data only through interfaces defined in Core, so that the business rules don't depend on EF Core and persistence can change without touching them.*
- **Priority:** Must · **Size:** 0.5 h · **Refs:** DESIGN §3.2, §3.2.1, D-020, D-032
- **Acceptance:**
  - **Core** defines `IUnitOfWork` (`SaveChangesAsync`) and the `ICourseRepository`, `IOfferingRepository`, `ILearnerRepository`, and `IRegistrationRepository` interfaces. Their methods are query-specific, not a generic repository; for example "active registration for offering and learner", "waitlist head", and "enrolled count". Core also defines `ConcurrencyConflictException`.
  - **Infrastructure** implements every interface with EF Core over `RegistrationDbContext`.
  - `EfUnitOfWork.SaveChangesAsync` performs exactly one EF `SaveChanges`, and turns `DbUpdateConcurrencyException` into `ConcurrencyConflictException`.
  - Controllers never use repositories or the `DbContext`; they call only `I…Service` interfaces.
  - A test checks the project references: Service and Core assemblies do not reference EF Core or ASP.NET.

---

## F1: Course catalog

**Goal:** a minimal, create-and-read catalog, so that offerings and prerequisite rules can be set up through the API (D-007).

### US-1.1: Create and read courses
*As a registrar, I want to create courses with prerequisite course codes, so that eligibility rules exist for enrollment.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** `POST/GET /api/courses`, `GET /api/courses/{courseCode}`
- **Acceptance:**
  - Codes match `^[A-Za-z0-9-]{2,20}$` and are stored upper-case.
  - A duplicate code returns `409 COURSE_CODE_EXISTS`.
  - A prerequisite that is not in the catalog, or is the course itself, returns `422 UNKNOWN_PREREQUISITE`.
  - Lookup is case-insensitive; an unknown code returns `404 COURSE_NOT_FOUND`.

### US-1.2: Create offerings with capacity
*As a registrar, I want to create an offering of a course for a term with a fixed capacity, so that learners can register for it.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** `POST /api/offerings`, D-025, A9
- **Acceptance:**
  - Capacity is between 1 and 1000, otherwise `400`.
  - The term is 1 to 50 characters.
  - An unknown course returns `404 COURSE_NOT_FOUND`.
  - `NextQueueNumber` starts at 1 and `Version` at 0.
  - There is no endpoint for changing capacity.

### US-1.3: View offerings with seat counts
*As any signed-in user, I want to see offerings with capacity, enrolled, waitlisted and available seats, so that I know whether I would get a seat or a waitlist place.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** `GET /api/offerings[?courseCode=]`, `GET /api/offerings/{offeringId}`, D-018
- **Acceptance:**
  - Seat counts are **derived** from registrations, never stored.
  - `seatsAvailable = capacity − enrolledCount`, and is never negative.
  - An unknown offering returns `404 OFFERING_NOT_FOUND`.

---

## F2: Learner registry

**Goal:** learners identified by a unique email, with completed courses that drive prerequisite checks (D-011, D-014).

### US-2.1: Create a learner with a unique email
*As a registrar, I want to create a learner with an email, display name and completed courses, so that the learner can sign in and register.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** `POST /api/learners`, D-011, I8
- **Acceptance:**
  - The email is required, valid, at most 254 characters, trimmed, lower-cased, and cannot be changed.
  - A duplicate email returns `409 LEARNER_EMAIL_EXISTS`, regardless of case or surrounding whitespace. This holds under concurrent creates, because a creation lock guards it.
  - Only a display name and email are stored; no other personal data.
- **Scenarios:** `LearnerIdentity.feature` (all).

### US-2.2: Set completed courses
*As a registrar, I want to replace a learner's completed courses, so that eligibility reflects their record, including revoking it.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** `PUT /api/learners/{learnerId}/completed-courses`, D-014, AS-10
- **Acceptance:**
  - Replaces the whole set; codes are normalized to upper-case.
  - Does not change existing enrollments.
  - A waitlisted learner who loses eligibility is handled when they reach the head of the queue (US-5.3).
- **Scenarios:** `Prerequisites.feature`: "A learner may enroll after the registrar records the missing prerequisite"; the `DropAndPromotion.feature` skip scenarios.

### US-2.3: Look up a learner
*As a registrar, I want to find a learner by email or id, so that I can act on their behalf.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** `GET /api/learners?email=`, `GET /api/learners/{learnerId}`
- **Acceptance:**
  - Lookup by email is exact and case-insensitive, and returns 0 or 1 learners.
  - An unknown id returns `404 LEARNER_NOT_FOUND`.

### US-2.4: View my own learner record
*As a learner, I want to retrieve my own record from my token, so that I know my `learnerId` for registration calls.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** `GET /api/learners/me`, A11
- **Acceptance:**
  - The record is resolved by the token's email, case-insensitively.
  - If no learner record has that email, the response is `404 LEARNER_NOT_FOUND`.
- **Scenarios:** `LearnerIdentity.feature`: "A signed-in learner is matched to their record by email, ignoring case"; `Authorization.feature`: "A signed-in user without a learner record cannot enroll".

---

## F3: Authentication and authorization

**Goal:** every request is authenticated; learners act only on themselves; registrars manage everything (D-012–D-014, D-022).

### US-3.1: Development bearer tokens
*As a developer, I want simple static bearer tokens in Development, so that I can call the API and run tests without an identity provider.*
- **Priority:** Should · **Size:** 0.5 h · **Refs:** DESIGN §8.2, D-012
- **Acceptance:**
  - The `DevBearerToken` handler maps configured tokens to an email and roles.
  - A missing, empty, unknown, or non-Bearer token returns `401 UNAUTHENTICATED` with a `WWW-Authenticate: Bearer` challenge.
  - Tokens are compared in constant time and never logged.
  - The handler is registered **only** in Development and Testing.
- **Scenarios:** `Authentication.feature` (non-`@production`).

### US-3.2: Production JWT bearer authentication
*As an operator, I want Production to accept only JWTs from our identity provider, so that access is centrally managed.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** DESIGN §8.3, AS-12
- **Acceptance:**
  - The `JwtBearer` handler validates signature, issuer, audience and lifetime, using `Authority` and `Audience` from configuration.
  - The `email` claim (or `preferred_username`) and the `roles` claim map to the standard principal.
  - Development tokens are rejected in Production.
  - Startup **fails** if `DevTokens` is configured in Production.
- **Scenarios:** `Authentication.feature` `@production`.

### US-3.3: Role policies
*As the service owner, I want catalog writes and learner management restricted to registrars, so that learners cannot change rules or records.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** DESIGN §8.4, D-013, D-014
- **Acceptance:**
  - `Authenticated` is the fallback policy for every endpoint.
  - `AdminOnly` applies to: course and offering create, learner create and lookup by email, completed-courses update, roster, and waitlist.
  - A learner calling these gets `403 FORBIDDEN`.
- **Scenarios:** `Authorization.feature`: the registrar-only outlines; "Any signed-in user can read the catalog".

### US-3.4: Self-or-admin ownership
*As a learner, I want to enroll, drop and view only my own registrations, so that nobody else can change my place.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** D-013, D-022
- **Acceptance:**
  - A resource-based `SelfOrAdmin` handler compares `CurrentUser.LearnerId` with the target `learnerId` from the route or body.
  - It is checked **before** existence, so an unknown id returns `403`, not `404`.
  - A learner without a learner record gets `403`.
  - An Admin passes for any learner.
- **Scenarios:** `Authorization.feature` (learner-vs-other scenarios).

### US-3.5: Current user accessor
*As a developer, I want one place that exposes the caller's email, roles and learner id, so that controllers and policies don't parse claims themselves.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** DESIGN §8.1
- **Acceptance:**
  - `CurrentUser` exposes the normalized email, the roles, and a lazily resolved `LearnerId?`, cached for the request.
  - It behaves the same under both authentication schemes.

---

## F4: Enrollment and waitlist join (core)

**Goal:** the enroll half of the brief's slice: correct capacity, eligibility and duplicate handling.

### US-4.1: Enroll when a seat is available
*As an eligible learner, I want to enroll when the offering has a free seat, so that I secure my place.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** AC1, DESIGN §6.1, I1
- **Acceptance:**
  - If `enrolledCount < capacity` and the learner is eligible, an `Enrolled` registration is created → `201` with a `Location` header.
  - The seat count drops by 1.
  - The registrar can do the same on a learner's behalf.
- **Scenarios:** `Enrollment.feature` `@AC1`.

### US-4.2: Join the waitlist when full
*As an eligible learner, I want to join the waitlist when the offering is full, so that I am considered when a seat opens.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** AC2, D-018, I4, I5
- **Acceptance:**
  - If full, a `Waitlisted` registration is created with `QueueNumber = NextQueueNumber++` → `201` with `waitlistPosition`.
  - The position is the rank among `Waitlisted` rows by `QueueNumber`.
- **Scenarios:** `Enrollment.feature`: "joins the waitlist…", "positions follow the order of requests".

### US-4.3: Reject duplicate requests
*As the registrar, I want repeat enrollment requests rejected without creating records, so that each learner holds at most one place.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** AC2, AC5, A5, D-017, D-021, D-024, I2
- **Acceptance:**
  - An active `Enrolled` registration → `409 ALREADY_ENROLLED`; an active `Waitlisted` one → `409 ALREADY_WAITLISTED`.
  - Both include `currentRegistration`, and the state is unchanged.
  - After `Dropped`, `LeftWaitlist` or `RemovedIneligible`, a new request creates a new registration under the normal rules.
- **Scenarios:** `Enrollment.feature` duplicate and re-registration scenarios.

### US-4.4: Enforce prerequisites at request time
*As the registrar, I want learners who lack prerequisites rejected and kept off the waitlist, so that only eligible learners hold places.*
- **Priority:** **Must** · **Size:** 0.5 h · **Refs:** AC1, AC4, D-015, D-016, I6, D-033
- **Acceptance:**
  - `PrerequisitePolicy` is a **Core domain service**: a pure function that returns the missing codes, using an all-of rule with case-insensitive matching. It has its own unit tests in `Tests/Core/`, with no database.
  - If any are missing → `422 PREREQUISITES_NOT_MET` with `missingPrerequisites`.
  - No registration is created, whether seats are free or the offering is full.
- **Scenarios:** `Prerequisites.feature` (all).

---

## F5: Drop and FIFO promotion (core)

**Goal:** the drop half of the slice: freeing seats and promoting fairly, with the skip-and-remove policy.

### US-5.1: Drop an enrollment
*As an enrolled learner, I want to drop my enrollment, so that I free my seat.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** AC3, A7, `DELETE /api/offerings/{offeringId}/registrations/{learnerId}`
- **Acceptance:**
  - `Enrolled` → `Dropped`, and the response is a `200 DropResult` showing the previous and new status and the resulting seat counts.
  - The registrar can drop on a learner's behalf.
- **Scenarios:** `DropAndPromotion.feature`: "Dropping with an empty waitlist…", "The registrar drops…".

### US-5.2: Promote the earliest waitlisted learner
*As a waitlisted learner, I want to be promoted in the order I joined when a seat opens, so that the waitlist is fair.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** AC3, I4, I5, DESIGN §6.2, D-033
- **Acceptance:**
  - **Core:** `Registration` exposes the lifecycle transitions (`Enroll`, `Waitlist`, `Promote`, `Drop`, `LeaveWaitlist`, `RemoveIneligible`) and rejects invalid ones, for example dropping a registration that is already `Dropped`. Pure unit tests cover the valid and invalid transitions.
  - **Service:** in the **same unit of work** as the drop, `RegistrationService` applies the promotion plan. The waitlisted learner with the lowest `QueueNumber` becomes `Enrolled` through `Promote()`, with the reason `PromotedFromWaitlist`.
  - `DropResult.promoted` identifies them, and the remaining positions shift up by one.
- **Scenarios:** `DropAndPromotion.feature` `@AC3`.

### US-5.3: Skip and remove ineligible learners at the head
*As the registrar, I want an ineligible learner at the head of the waitlist skipped and removed, so that the seat goes to the next eligible learner.*
- **Priority:** **Must** · **Size:** 0.75 h · **Refs:** AC4, D-009, AS-09, AS-10, D-033
- **Acceptance:**
  - **Core domain service `WaitlistPromotion.Plan(seats, waitlist, prerequisites)`** is a pure function with no I/O. It walks the FIFO waitlist while seats remain and returns a `PromotionPlan` listing who is promoted and who is skipped, with each skipped learner's missing codes.
  - **Pure unit tests in `Tests/Core/`** cover: FIFO order; a single skip; several consecutive skips; nobody eligible (the seat stays open); an empty waitlist; and more seats than candidates.
  - **Service** loads the waitlist, calls `Plan`, applies the plan through the entity transitions, and saves once.
  - An ineligible head becomes `RemovedIneligible`, with the missing codes recorded as the reason, and is listed in `DropResult.skipped` in queue order.
  - Several ineligible learners can be skipped in one drop.
  - If nobody is eligible, the seat stays open.
  - A removed learner is never promoted later. If they regain eligibility, they must request again and join the back of the queue.
- **Scenarios:** `DropAndPromotion.feature` `@AC4`.

### US-5.4: Leave the waitlist, and handle repeated or invalid drops safely
*As a waitlisted learner, I want to leave the waitlist, and as a client I want repeated drops to fail clearly, so that nothing is corrupted.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** AC5, D-008, A8
- **Acceptance:**
  - `Waitlisted` → `LeftWaitlist`, with no promotion and positions compacted.
  - No active registration → `404 NOT_REGISTERED`.
  - An unknown offering or learner returns `404` with its specific code.
  - In every failure case the state is unchanged, and there is never a second promotion.
- **Scenarios:** `DropAndPromotion.feature` `@D-008`; `InvalidRequests.feature`.

---

## F6: Registration queries

### US-6.1: View my active registration and waitlist position
*As a learner, I want to see my current status and position, so that I know where I stand.*
- **Priority:** Must · **Size:** 0.25 h · **Refs:** `GET /api/offerings/{offeringId}/registrations/{learnerId}`
- **Acceptance:**
  - Returns the active registration, with `waitlistPosition` when waitlisted.
  - No active registration returns `404 NOT_REGISTERED`.
  - Access is self or admin.

### US-6.2: View the roster and registration history
*As a registrar, I want to list an offering's registrations, filtered by status, so that I can audit enrollments, drops and skips.*
- **Priority:** Must · **Size:** 0.125 h · **Refs:** `GET /api/offerings/{offeringId}/registrations?status=`
- **Acceptance:**
  - Includes the terminal states, with `statusReason`.
  - Ordered by status, then queue order or creation time.
  - Admin only.

### US-6.3: View the waitlist in FIFO order
*As a registrar, I want the ordered waitlist with positions, so that I can see who is next.*
- **Priority:** Must · **Size:** 0.125 h · **Refs:** `GET /api/offerings/{offeringId}/waitlist`
- **Acceptance:**
  - Entries are ordered by `QueueNumber`, with positions 1..n and no gaps.
  - Admin only.

---

## F7: Concurrency and data integrity

### US-7.1: Serialize changes per offering
*As the registrar, I want simultaneous requests for one offering applied one at a time, so that seats are never oversold.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** AC6, D-019, D-020, AS-14
- **Acceptance:**
  - `OfferingLockProvider` provides one `SemaphoreSlim(1,1)` per offering id, held from first read to commit by enroll and drop.
  - Different offerings proceed in parallel.
  - Each operation commits with a single `IUnitOfWork.SaveChangesAsync`, which is one EF `SaveChanges` underneath.
- **Scenarios:** `Concurrency.feature` (all).

### US-7.2: Optimistic concurrency across instances
*As an operator, I want conflicting writes from separate instances detected and retried, so that correctness holds when scaled out.*
- **Priority:** **Must** · **Size:** 0.5 h · **Refs:** D-019
- **Acceptance:**
  - `Offering.Version` is an EF concurrency token, incremented on every enroll and drop.
  - Infrastructure turns `DbUpdateConcurrencyException` into `ConcurrencyConflictException`. On that exception, `RegistrationService` retries the whole operation up to 3 times, then returns `409 CONCURRENCY_CONFLICT`.
  - An xUnit test with two independent unit-of-work instances proves a stale write is rejected.
  - **Verify** that the InMemory provider enforces the token. If it does not, document it and rely on the lock in Development (open item).

### US-7.3: Invariant checker
*As a developer, I want a reusable checker for the registration invariants, so that every test proves state integrity, not just responses.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** DESIGN §7 (I1–I5, I8)
- **Acceptance:**
  - `InvariantChecker.AssertAll(db)` fails with a clear message if any of the following is violated:
    - enrolled > capacity
    - a duplicate active registration
    - a free seat while the waitlist is not empty
    - FIFO positions with gaps or duplicates
    - a duplicate email
  - It is used by the xUnit scenarios and the Reqnroll `AfterScenario` hook.

---

## F8: Acceptance test automation (Reqnroll)

**Goal:** make all 59 Gherkin scenarios executable and passing (D-028–D-030).

### US-8.1: Reqnroll project and hooks
*As a developer, I want the acceptance test project wired to the test host, so that feature files run with `dotnet test`.*
- **Priority:** Must · **Size:** 0.5 h · **Refs:** DESIGN §10.1, D-029, D-030
- **Acceptance:**
  - Uses Reqnroll + xUnit, with tags mapped to traits.
  - `BeforeScenario` creates a fresh host and database.
  - `AfterScenario` runs `InvariantChecker` and disposes the host.
  - Scenario context holds the name-to-id maps, the last response, and snapshots.
  - `dotnet test --filter Category=smoke` works.

### US-8.2: Step definitions for catalog, learners and registration
*As a developer, I want reusable steps for setup, actions and assertions, so that the feature files read naturally and run against the real API.*
- **Priority:** Must · **Size:** 0.75 h · **Refs:** D-030
- **Acceptance:**
  - Steps cover `Background` tables, named actors with their own tokens, registrar actions, the "record state" and "state unchanged" snapshot, response and ProblemDetails assertions, seat counts, waitlist tables, and drop results.
  - `Given` steps call the API and assert that each call succeeded.
  - `Enrollment`, `Prerequisites`, `DropAndPromotion`, `InvalidRequests` and `LearnerIdentity` pass.

### US-8.3: Security steps
*As a developer, I want steps for raw headers, anonymous clients, arbitrary users and Production-mode hosts, so that the security features are executable.*
- **Priority:** Must · **Size:** 0.25 h · **Refs:** DESIGN §8
- **Acceptance:**
  - `Authentication.feature` passes, including `@production` with a test signing key.
  - `Authorization.feature` passes.

### US-8.4: Concurrency steps
*As a developer, I want steps that release many requests at once, so that race conditions are actually exercised.*
- **Priority:** Must · **Size:** 0.5 h · **Refs:** AC6
- **Acceptance:**
  - Requests are started behind a shared barrier and awaited together.
  - Counts by status are asserted.
  - `Concurrency.feature` passes consistently. Run it 10 times locally with no flaky failures.

---

## F9: Production persistence

### US-9.1: SQL Server configuration and migrations
*As an operator, I want an EF migration that creates the SQL Server schema, so that Production can be provisioned repeatably.*
- **Priority:** Should · **Size:** 0.5 h · **Refs:** D-006, AS-13
- **Acceptance:**
  - The initial migration is generated against the SQL Server provider.
  - The connection string comes from an environment variable or secret store.
  - `dotnet ef migrations script` produces reviewable SQL.

### US-9.2: Database constraints as a backstop
*As an operator, I want database constraints that back up the application's rules, so that a bug cannot silently corrupt data.*
- **Priority:** Should · **Size:** 0.25 h · **Refs:** DESIGN §4, §9
- **Acceptance:** The migration contains:
  - a filtered unique index on `Registration(OfferingId, LearnerId)` where the status is active
  - a unique index on `Learner.Email`
  - `CHECK (Capacity BETWEEN 1 AND 1000)`
  - an index on `(OfferingId, Status, QueueNumber)`

  These have been verified by reading the generated SQL.

### US-9.3: Optional SQL Server and JWT integration run
*As a developer, I want to optionally run the API tests against a real SQL Server with signed JWTs, so that provider-specific behaviour is proven.*
- **Priority:** Could · **Size:** 0.25 h · **Refs:** D-027
- **Acceptance:**
  - Tests tagged as integration run against LocalDB or a container when a connection string is supplied, and are skipped otherwise.
  - They are excluded from the default `dotnet test`.

---

## F10: Documentation and submission

### US-10.1: README with setup and run instructions
*As a reviewer, I want brief instructions to build, run, authenticate and test, so that I can evaluate the work quickly.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** brief deliverables
- **Acceptance:**
  - Covers the prerequisites (.NET 10 SDK); `dotnet build`, `dotnet run`, and `dotnet test`, including filtered runs by tag; the Swagger URL; the development tokens; and a curl walk-through of enroll, waitlist, and drop with promotion.

### US-10.2: Limitations and follow-up risks
*As a reviewer, I want a concise list of limitations found within scope, so that I understand the residual risk.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** DESIGN §12
- **Acceptance:**
  - `LIMITATIONS.md` brings DESIGN §12 up to date with findings from implementation, including the outcome of the InMemory concurrency-token check.

### US-10.3: AI-use record and final review
*As a reviewer, I want the AI-use record completed with implementation prompts and verification evidence, so that AI contributions are transparent.*
- **Priority:** **Must** · **Size:** 0.25 h · **Refs:** AC7, AI-Usage.md §6
- **Acceptance:**
  - Implementation prompts and outcomes are logged.
  - `dotnet test` output with pass counts is included.
  - The §6 checklist is closed or its open items explained.
  - DECISION_LOG.md includes any new decisions.

---

## Traceability: brief acceptance criteria → stories → specifications

| Brief AC | User stories | Gherkin feature files |
|---|---|---|
| AC1: enroll with capacity and prerequisites met | US-4.1, US-4.4, US-1.2, US-2.1 | Enrollment, Prerequisites |
| AC2: waitlist once when full; no duplicate records | US-4.2, US-4.3, US-6.3 | Enrollment |
| AC3: drop opens a seat; earliest eligible is promoted | US-5.1, US-5.2, US-6.1 | DropAndPromotion |
| AC4: ineligible never enrolled or promoted; policy consistent | US-4.4, US-5.3, US-2.2 | Prerequisites, DropAndPromotion |
| AC5: invalid requests and duplicate drops are safe | US-0.3, US-4.3, US-5.4 | InvalidRequests |
| AC6: tests including concurrency | US-7.1–US-7.3, US-8.1–US-8.4, US-0.5, US-0.6 | Concurrency (plus all files) |
| AC7: AI use recorded and verified | US-10.3 | — |
| Product-owner additions | F1, F2, F3, F9 | Authentication, Authorization, LearnerIdentity |
