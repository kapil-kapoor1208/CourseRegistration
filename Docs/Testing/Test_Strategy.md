# Test Strategy: Course Enrollment and FIFO Waitlist

| | |
|---|---|
| Scope | The course-offering enroll, drop, and FIFO-waitlist slice, plus the product-owner additions: catalog, learner identity, authentication, SQL Server persistence, and the Onion layering |
| Related | [DESIGN.md](../Design/DESIGN.md) · [openapi.yaml](../Design/openapi.yaml) · [DECISION_LOG.md](<../Decision Log/DECISION_LOG.md>) · [Feature_and_UserStories.md](<../Implementation Plan/Feature_and_UserStories.md>) |
| Companion documents | [Test_Cases.md](Test_Cases.md) (the test-case catalogue) · [Traceability_Matrix.md](Traceability_Matrix.md) (requirements → tests) |
| Executable specs | [Gherkin feature files](../../Code/tests/CourseRegistration.AcceptanceTests/Features) (8 files, 59 scenarios) |
| Status | Planned. No tests have been executed yet, because implementation has not started |

---

## 1. Objectives

The test suite must give **independent evidence** that:

1. **Capacity is never exceeded,** and each learner holds at most one active place per offering. This must hold under concurrent requests (AC1, AC2, AC6).
2. **Promotion is FIFO, and the skip-and-remove policy is applied consistently,** including several ineligible learners at the head of the queue (AC3, AC4).
3. **Invalid, duplicate, and unauthorized requests return clear results and leave no trace** in enrollment, capacity, or waitlist state (AC5).
4. **The API behaves exactly as [openapi.yaml](../Design/openapi.yaml) says:** status codes, ProblemDetails `code` values, and security.
5. **The architecture rules hold:** Onion dependency direction, and no EF Core or ASP.NET in Core or Service (D-032, D-033).
6. **AI-generated code and tests are verified,** not trusted (AC7).

## 2. Risk-based focus

Effort goes where a defect would hurt most:

| Risk | Impact | Likelihood | Test emphasis |
|---|---|---|---|
| Overselling seats, or duplicate active places, under concurrency | Very high | Medium | Barrier-based parallel tests at Service and API level; invariant checker after every test; repeated runs |
| Wrong promotion order, or an ineligible learner promoted | Very high | Medium | Exhaustive **pure** unit tests of `WaitlistPromotion` and `PrerequisitePolicy`; state-transition tests |
| A failed request corrupts state (partial writes, double promotion) | High | Medium | A state snapshot before and after every negative test; failure-injection test of the unit of work |
| A learner acting on another learner's registration | High | Low–medium | Authorization matrix: role × ownership × endpoint |
| Contract drift between the code and `openapi.yaml` | Medium | Medium | A test comparing the runtime OpenAPI document with `openapi.yaml`; ProblemDetails shape tests |
| InMemory behaving differently from SQL Server | Medium | High | Rules don't depend on the database; migration constraints reviewed; optional SQL Server run |
| AI-written tests that pass whatever the code does | High | Medium | A **fault-injection check** (§6.4) proves the key tests fail when the rule is broken |

---

## 3. Test levels

The levels follow the Onion rings. Most of the logic is tested at the cheapest level where it lives.

```mermaid
flowchart TB
    AT["Acceptance (Reqnroll, Gherkin)<br/>59 scenarios · HTTP API in process"]
    API["API integration (xUnit + WebApplicationFactory)<br/>contract, ProblemDetails, validation, auth order"]
    SVC["Service component (xUnit + Infrastructure on InMemory)<br/>orchestration, concurrency, retries"]
    INF["Infrastructure (xUnit)<br/>repositories, unit of work, provider selection, migration"]
    CORE["Core unit (xUnit, pure)<br/>PrerequisitePolicy · WaitlistPromotion · entity transitions"]
    ARCH["Architecture (xUnit)<br/>project reference rules"]
    AT --> API --> SVC --> CORE
    SVC --> INF
    ARCH -.-> CORE
```

| Level | Project and folder | What it proves | Test doubles and data | Planned cases |
|---|---|---|---|---|
| **Architecture** | `CourseRegistration.Tests/Architecture` | Api → Service → Core ← Infrastructure; Core and Service reference no EF Core or ASP.NET | Reflection over assembly references | 1 |
| **Core unit** (pure) | `CourseRegistration.Tests/Core` | Business rules in isolation: eligibility, promotion plan, state transitions, normalisation | None. Plain objects, and a fixed `TimeProvider` | 23 |
| **Service component** | `CourseRegistration.Tests/Service` | Use-case orchestration: lock → load → decide → save → retry; concurrency; "no write on failure" | Real Infrastructure on an **isolated InMemory database per test**. A fake `IUnitOfWork` for failure and retry injection | 25 |
| **Infrastructure** | `CourseRegistration.Tests/Infrastructure` | EF mappings, repository queries, exception translation, provider selection, migration constraints | InMemory; the generated SQL script | 5 (including the optional INF-05) |
| **API integration** | `CourseRegistration.Tests/Api` | HTTP contract, ProblemDetails, validation, check order, OpenAPI conformance, logging hygiene | `WebApplicationFactory`; development tokens; InMemory | 13 |
| **Acceptance (BDD)** | `CourseRegistration.AcceptanceTests` | The brief's acceptance criteria and the security rules, end to end, in plain language | `WebApplicationFactory`; a named actor per token; a fresh host per scenario | 59 scenarios (90 runs) |
| **Test-support self-test** | `CourseRegistration.Tests/Support` | The invariant checker itself detects every violation it claims to detect | Deliberately corrupted in-memory data | 1 |
| **Non-functional and process** | Manual or scripted | Concurrency stability, fault injection, fresh-clone build | — | 3 |
| **Optional: SQL Server and JWT** | Tagged `Integration`; skipped by default | Provider-specific behaviour: constraints, `Version` token, JWT validation | LocalDB or a container; locally signed JWTs | INF-05 (counted above) |

Full case lists are in [Test_Cases.md](Test_Cases.md).

---

## 4. Test design techniques

| Technique | Where applied | Example |
|---|---|---|
| **Decision table** | Enroll outcomes | See §4.1 |
| **State-transition testing** | `Registration` lifecycle (DESIGN §4.1) | Every valid transition, and every invalid transition from each state (UT-REG-01, UT-REG-02) |
| **Equivalence partitioning and boundary values** | Capacity (1, 1000, 0, 1001), seats (`capacity − 1`, `capacity`), email (length 254/255, case, whitespace), course code pattern | UT-OFF-01, UT-NRM-01, API-03 |
| **Ordered-sequence testing** | FIFO queue and skips | Head ineligible; several consecutive ineligible; ineligible after the seats are filled (must *not* be skipped) |
| **Negative testing with a state oracle** | Every rejected request | Record state → act → assert error code → assert state unchanged |
| **Concurrency testing** | Same-offering races | 50 parallel enrolls for 10 seats; 10 parallel duplicate enrolls; 10 parallel repeated drops |
| **Authorization matrix** | Roles × ownership × endpoints | Learner on self, on another learner, on an unknown id; Admin on anyone; anonymous |
| **Contract testing** | API surface | Runtime OpenAPI document compared with `openapi.yaml` |

### 4.1 Enroll decision table

| # | Offering exists | Learner exists | Active registration | Eligible | Seat free | Expected |
|---|---|---|---|---|---|---|
| 1 | No | – | – | – | – | 404 `OFFERING_NOT_FOUND` |
| 2 | Yes | No | – | – | – | 404 `LEARNER_NOT_FOUND` |
| 3 | Yes | Yes | Enrolled | – | – | 409 `ALREADY_ENROLLED`, no write |
| 4 | Yes | Yes | Waitlisted | – | – | 409 `ALREADY_WAITLISTED`, no write |
| 5 | Yes | Yes | None | No | Yes | 422 `PREREQUISITES_NOT_MET`, no write |
| 6 | Yes | Yes | None | No | No | 422 `PREREQUISITES_NOT_MET`, not waitlisted |
| 7 | Yes | Yes | None | Yes | Yes | 201 `Enrolled` |
| 8 | Yes | Yes | None | Yes | No | 201 `Waitlisted`, next position |

The duplicate checks (rows 3–4) come **before** eligibility. A learner already holding a place gets 409 even if they have since become ineligible. Each row maps to a Service test (SVC-ENR-01 to SVC-ENR-06) and at least one acceptance scenario.

### 4.2 Drop and promotion decision table

| # | Active registration | Waitlist at drop time | Expected |
|---|---|---|---|
| 1 | None | – | 404 `NOT_REGISTERED`, no change |
| 2 | Waitlisted | – | `LeftWaitlist`; nobody promoted; positions compacted |
| 3 | Enrolled | Empty | `Dropped`; seat opens |
| 4 | Enrolled | Head eligible | `Dropped`; head `Enrolled` (`PromotedFromWaitlist`) |
| 5 | Enrolled | Head ineligible, next eligible | Head `RemovedIneligible`; next promoted |
| 6 | Enrolled | k ineligible, then eligible | All k removed in FIFO order; the next eligible learner is promoted |
| 7 | Enrolled | All ineligible | All removed; nobody promoted; seat stays open; waitlist empty |

---

## 5. Test oracles

| Oracle | Used by | What it checks |
|---|---|---|
| **InvariantChecker** (DESIGN §7: I1–I5, I8) | After every Service test that writes data; the Reqnroll `AfterScenario` hook | Capacity; single active registration; no free seat while learners wait; gap-free FIFO positions; unique emails. **It is itself tested** (SUP-01) |
| **State snapshot** | All negative tests | Seat counts, the ordered waitlist, and the active registrations are identical before and after |
| **Contract** (`openapi.yaml`) | API tests | Status codes, ProblemDetails `code`, required fields, the security scheme |
| **Expected tables in Gherkin** | Acceptance | The waitlist order, `DropResult.promoted` and `skipped`, and seat counts, stated in plain language |

---

## 6. Approach by area

### 6.1 Business rules (Core)
- Pure tests with no database, host, or mocks. These are fast and exhaustive.
- `WaitlistPromotion` is tested with table-driven cases covering every row of §4.2, plus edge cases: zero seats; more seats than candidates; an ineligible learner *after* the seats are filled, who must **not** be skipped; and input not mutated.

### 6.2 Orchestration and persistence (Service and Infrastructure)
- Real EF Core InMemory through Infrastructure, with a **unique database name per test**.
- A **fake `IUnitOfWork`** injects failures:
  - throwing on save proves no partial state (SVC-DRP-06);
  - throwing `ConcurrencyConflictException` *n* times proves the bounded retry (SVC-CON-07).
- `TimeProvider` is fixed, so timestamps and ordering are deterministic.

### 6.3 Concurrency
- Requests are started together behind a **`Barrier`** or `TaskCompletionSource` gate, then awaited together.
- Tests assert **final state and counts**, never timing.
- They run at two levels: Service (SVC-CON-01 to SVC-CON-05) and HTTP (`Concurrency.feature`).
- **Stability check (NF-01):** the concurrency suites run 10 times in a row with no failure before milestone M5 is closed.
- **Known limit:** the in-process lock can only be exercised within one process. Protection across instances rests on the `Version` token (SVC-CON-06), and on SQL Server in the optional run (INF-05).

### 6.4 Fault-injection check (verifying the tests, AC7)
For each critical rule, deliberately introduce the bug, confirm that at least one named test fails, then revert:

| Injected fault | Must be caught by |
|---|---|
| Skip the prerequisite check at promotion | UT-WP-02, SVC-DRP-03, AT-DROP-05 |
| Promote by LIFO instead of FIFO | UT-WP-01, SVC-DRP-02, AT-DROP-03 |
| Remove the per-offering lock | SVC-CON-01, AT-CONC-01 (with the invariant checker) |
| Allow a second active registration | SVC-ENR-03, AT-ENR-06 |
| Evaluate (and skip) learners after the seats are filled | UT-WP-08 |
| Save before validating a drop | SVC-DRP-05, AT-INV-01 |

The results are recorded in [AI-Usage.md](../AI-Usage.md) as verification evidence (NF-02).

### 6.5 Security
- **Authentication:** missing, empty, unknown, and wrong-scheme tokens all return 401 with a challenge. In Production mode, development tokens are rejected and startup fails if they are configured.
- **Authorization:** the full matrix in `Authorization.feature`, plus API-04 for **check order** (401 → role 403 → 400 → ownership 403 → 404), so that responses don't reveal which learner ids exist.
- **Data hygiene:**
  - Email appears only in learner responses (API-08).
  - Tokens and emails never appear in logs (API-12).
  - Only `example.test` addresses and fake tokens appear in tests.

### 6.6 Contract
- API-10 loads the runtime OpenAPI document and compares paths, operations, response status codes, and the security scheme with `openapi.yaml`. Any mismatch fails the build.

---

## 7. Environments and test data

| Item | Approach |
|---|---|
| Database | EF Core InMemory, with a unique name per test or scenario. Optional SQL Server (LocalDB or a container) for INF-05 |
| Host | `WebApplicationFactory<Program>` in the `Testing` environment. A separate Production-mode host for `@production` scenarios, with a test JWT signing key |
| Identities | Development tokens generated per named actor (`Ava`, `Ben`, …); a registrar token with `Admin`; all emails `@example.test` |
| Time | Injected fixed `TimeProvider` |
| Isolation | No shared state between tests. Each acceptance scenario gets a fresh host, and each Service test a fresh database |
| Sensitive data | None. No real names, emails, or secrets. The Production connection string is never used in tests |

---

## 8. Entry and exit criteria

**Entry (per milestone):** the stories in scope are implemented; `dotnet build` produces no warnings.

**Exit (per milestone)**, aligned with the [Implementation Plan](<../Implementation Plan/Implementation_Plan.md>):
- All planned cases for the milestone pass. The invariant checker passes after each test that writes data.
- No test is skipped without a documented reason (only `Integration`, by default).
- **Coverage targets** (coverlet), measured as line coverage:
  - Core ≥ 95%
  - Service ≥ 90%
  - Solution ≥ 85%

  Coverage is a guide, not a goal. Uncovered lines are reviewed, not padded.
- Before final submission: fault injection (§6.4) is complete; the concurrency stability check passes; every acceptance criterion in the [Traceability Matrix](Traceability_Matrix.md) shows passing evidence.

## 9. Execution

```bash
dotnet test                                              # everything except Integration
dotnet test --filter "FullyQualifiedName~.Core."         # pure domain tests
dotnet test --filter Category=smoke                      # Reqnroll smoke subset
dotnet test --filter Category=AC4                        # one acceptance criterion
dotnet test --filter Category=concurrency                # concurrency suites
dotnet test --collect:"XPlat Code Coverage"              # with coverage (coverlet)
dotnet test --filter Category=Integration                # optional SQL Server/JWT run (needs connection string)
```

**Reporting:** `dotnet test --logger trx` results and a short `Test_Results.md` (pass, fail, and skip counts per level; coverage; fault-injection outcomes) are stored in this `Testing/` folder at milestones M5 and M7.

## 10. Defect handling

- A failing test blocks the milestone exit, and is fixed or explained before work moves on.
- A defect found in AI-generated code is recorded in [AI-Usage.md](../AI-Usage.md) under "AI errors found and corrected", with the test that caught it.
- A defect that reveals a design gap gets a new decision-log entry before the fix.
- Residual issues that are not fixed go into `LIMITATIONS.md`.

## 11. Test risks

| Risk | Mitigation |
|---|---|
| InMemory may not enforce the `Version` concurrency token | SVC-CON-06 checks it first. If unsupported, mark the test `Integration`-only, rely on the lock in Development, and document it |
| Flaky concurrency tests | Barrier start; assertions on outcomes only; the 10-run stability check |
| Reqnroll and xUnit compatibility on .NET 10 | Spike at the start of M5; pin versions |
| Tests that pass vacuously (especially AI-written ones) | Fault injection (§6.4); review of every AI-written assertion |
| The scope exceeds the timebox | Priority order: Core, then Service, then acceptance for AC1–AC6 first; security and Integration tests follow the plan's cut line |
