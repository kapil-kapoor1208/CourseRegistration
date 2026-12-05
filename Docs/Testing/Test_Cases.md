# Test Cases

This is the catalogue of planned test cases, grouped by test level. The approach is in [Test_Strategy.md](Test_Strategy.md), and the requirement links are in [Traceability_Matrix.md](Traceability_Matrix.md).

**ID scheme**

| Prefix | Level |
|---|---|
| `ARCH-` | Architecture |
| `UT-` | Core unit (pure) |
| `SVC-` | Service component |
| `INF-` | Infrastructure |
| `API-` | API integration |
| `SUP-` | Test-support self-test |
| `NF-` | Non-functional and process |
| `AT-` | Acceptance (Gherkin scenario) |

**Priority:** **P1** = must pass for submission (AC1–AC6 and data integrity) · **P2** = product-owner additions · **P3** = optional.

**Status:** every case is *Planned*; nothing has been executed yet.

**Common data** (unless a case says otherwise):
- Course `CS101` has no prerequisites.
- `CS201` requires `CS101`.
- Offering `CS201-A` has capacity 2.
- Learners `Ava`, `Ben`, `Cara`, `Dev`, and `Eli` have completed `CS101`.

---

## 1. Architecture

| ID | Title | Steps / input | Expected result | Traces | Pri |
|---|---|---|---|---|---|
| ARCH-01 | Onion project reference rules | Inspect each assembly's referenced assemblies | Core references no other solution project and no EF Core or ASP.NET. Service references Core only, and no EF Core or ASP.NET. Infrastructure references Core, not Service or Api. Api references Service and Core, and Infrastructure (composition only) | US-0.1, US-0.6, D-032, D-033 | P1 |

## 2. Core unit tests (pure, no I/O)

### 2.1 `PrerequisitePolicy`

| ID | Title | Input (required → completed) | Expected missing | Traces | Pri |
|---|---|---|---|---|---|
| UT-PRE-01 | All prerequisites completed | `CS101, MA101` → `CS101, MA101` | none | AC1, D-015 | P1 |
| UT-PRE-02 | One prerequisite missing | `CS101, MA101` → `CS101` | `MA101` | AC4, D-015 | P1 |
| UT-PRE-03 | Nothing completed | `CS101, MA101` → none | `CS101, MA101` (ordinal order, stable) | AC4 | P1 |
| UT-PRE-04 | Case-insensitive matching | `CS101` → `cs101` | none | AS-01 | P1 |
| UT-PRE-05 | Course without prerequisites | none → none | none | AC1 | P1 |
| UT-PRE-06 | Extra completed courses ignored | `CS101` → `CS101, PH100` | none | AC1 | P1 |

### 2.2 `WaitlistPromotion.Plan(seats, waitlist, prerequisites)`

E = eligible, I = ineligible (missing `CS101`). The waitlist is given in FIFO order.

| ID | Title | Seats | Waitlist | Expected promoted | Expected skipped | Traces | Pri |
|---|---|---|---|---|---|---|---|
| UT-WP-01 | FIFO: the earliest eligible learner is promoted | 1 | A(E), B(E), C(E) | A | — | AC3, I5 | P1 |
| UT-WP-02 | Ineligible head is skipped, next promoted | 1 | A(I), B(E) | B | A (missing `CS101`) | AC4, D-009 | P1 |
| UT-WP-03 | Several consecutive ineligible learners skipped in order | 1 | A(I), B(I), C(E) | C | A, B | AC4 | P1 |
| UT-WP-04 | Nobody eligible | 1 | A(I), B(I) | — | A, B | AC4, I4 | P1 |
| UT-WP-05 | Empty waitlist | 1 | — | — | — | AC3 | P1 |
| UT-WP-06 | More seats than candidates | 3 | A(E), B(E) | A, B | — | AC3, I4 | P1 |
| UT-WP-07 | Zero seats: nobody evaluated | 0 | A(I), B(E) | — | — (A **not** skipped) | AS-09 | P1 |
| UT-WP-08 | Stops once the seats are filled | 1 | A(E), B(I) | A | — (B **not** skipped; stays waiting) | D-009, AS-10 | P1 |
| UT-WP-09 | Pure: input not changed | 1 | A(I), B(E) | B | A | D-033 | P1 |

UT-WP-09 additionally asserts that the input list and registrations are unchanged after `Plan` returns.

### 2.3 Entities

| ID | Title | Steps / input | Expected result | Traces | Pri |
|---|---|---|---|---|---|
| UT-REG-01 | Valid lifecycle transitions | Table: new → `Enroll`; new → `Waitlist`; Waitlisted → `Promote`; Enrolled → `Drop`; Waitlisted → `LeaveWaitlist`; Waitlisted → `RemoveIneligible(CS101)` | The status becomes Enrolled, Waitlisted, Enrolled, Dropped, LeftWaitlist, or RemovedIneligible respectively | DESIGN §4.1, AC3, AC4 | P1 |
| UT-REG-02 | Invalid transitions are rejected | Table: `Drop` on Waitlisted; `Promote` on Enrolled; `LeaveWaitlist` on Enrolled; any transition on Dropped, LeftWaitlist, or RemovedIneligible | Domain error result or exception; the status is unchanged | AC5, D-033 | P1 |
| UT-REG-03 | Transitions record a reason and a timestamp | `Promote()`; `RemoveIneligible(["CS101"])` with a fixed `TimeProvider` | `StatusReason` = `PromotedFromWaitlist`, or contains `CS101`; `StatusChangedAt` = the fixed time | AC3, AC4 | P1 |
| UT-OFF-01 | Free-seat boundary | Capacity 2 with enrolled = 0, 1, 2 | `HasFreeSeat` = true, true, false | AC1, AC2, I1 | P1 |
| UT-OFF-02 | Queue numbers are monotonic | `IssueQueueNumber()` called 3 times on a new offering | 1, 2, 3; `NextQueueNumber` = 4 | AC2, I5 | P1 |
| UT-NRM-01 | Email normalisation and validation | `"  Ava.Smith@Example.TEST "`; `not-an-email`; `ava@`; empty; 255 characters | `ava.smith@example.test`; the others are invalid | D-011, US-2.1 | P2 |
| UT-NRM-02 | Course code normalisation and validation | `cs201`; `C`; `TOO-LONG-CODE-1234567`; `CS 201` | `CS201`; the others are invalid | US-1.1 | P2 |
| UT-RES-01 | Result and Error carry a code and details | Create a failure with `PREREQUISITES_NOT_MET` and missing codes | `IsSuccess` = false; the code and details are preserved | US-0.3 | P1 |

## 3. Service component tests (Infrastructure on InMemory)

The invariant checker runs after every test in this section.

### 3.1 Enroll (`RegistrationService.EnrollAsync`)

| ID | Title | Preconditions | Expected result | Traces | Pri |
|---|---|---|---|---|---|
| SVC-ENR-01 | Seat free and eligible → Enrolled | No registrations | Success, `Enrolled`; `Offering.Version` +1; exactly 1 `SaveChangesAsync` call | AC1, decision table row 7 | P1 |
| SVC-ENR-02 | Full and eligible → Waitlisted | Ava and Ben enrolled | `Waitlisted`, `QueueNumber` = 1, position 1; next request gets position 2 | AC2, row 8 | P1 |
| SVC-ENR-03 | Duplicate while enrolled | Ava enrolled | `ALREADY_ENROLLED` with the current registration; row count unchanged; no save | AC2, AC5, I2, row 3 | P1 |
| SVC-ENR-04 | Duplicate while waitlisted | Full; Cara waitlisted | `ALREADY_WAITLISTED`; position unchanged; no save | AC2, I2, row 4 | P1 |
| SVC-ENR-05 | Missing prerequisites, seat free and full | Learner with no completions; run both with a seat free and with the offering full | `PREREQUISITES_NOT_MET` with missing `CS101`; no registration in either case | AC4, D-016, rows 5–6 | P1 |
| SVC-ENR-06 | Unknown offering or learner | Ids 99999 | `OFFERING_NOT_FOUND` / `LEARNER_NOT_FOUND`; state unchanged | AC5, rows 1–2 | P1 |
| SVC-ENR-07 | Re-registration after leaving | Ava Dropped; Cara LeftWaitlist; Dev RemovedIneligible and then made eligible again | Each new request creates a **new** row under the normal rules; the old rows keep their terminal status | D-024, A6 | P1 |

### 3.2 Drop and promote (`RegistrationService.DropAsync`)

| ID | Title | Preconditions | Expected result | Traces | Pri |
|---|---|---|---|---|---|
| SVC-DRP-01 | Drop with an empty waitlist | Ava and Ben enrolled | Ava `Dropped`; 1 seat available; `promoted` = null | AC3, drop table row 3 | P1 |
| SVC-DRP-02 | Drop promotes the head | Ava and Ben enrolled; Cara, Dev, Eli waitlisted | Cara `Enrolled` (`PromotedFromWaitlist`); Dev at position 1, Eli at 2; DropResult correct | AC3, I4, I5, row 4 | P1 |
| SVC-DRP-03 | Skip-and-remove is persisted | As SVC-DRP-02, with Cara's completions removed | Cara `RemovedIneligible` with the reason saved; Dev promoted; `skipped` = [Cara] | AC4, D-009, rows 5–7 | P1 |
| SVC-DRP-04 | A waitlisted learner leaves | Full; Cara, Dev waitlisted; Cara drops | Cara `LeftWaitlist`; nobody promoted; Dev at position 1 | D-008, row 2 | P1 |
| SVC-DRP-05 | Repeat drop, or never registered | Ava dropped already; Dev never registered | `NOT_REGISTERED`; state snapshot unchanged; no second promotion | AC5, A8, row 1 | P1 |
| SVC-DRP-06 | A failed save leaves no partial state | A fake `IUnitOfWork` throws on save during a drop that would promote | The exception propagates; the database holds the original state (no Dropped, no promotion) | AC5, I7, D-020 | P1 |

### 3.3 Catalog and learners

| ID | Title | Steps / input | Expected result | Traces | Pri |
|---|---|---|---|---|---|
| SVC-CAT-01 | Course creation rules | Duplicate code (`cs201` vs `CS201`); unknown prerequisite; course listing itself as its own prerequisite | `COURSE_CODE_EXISTS`; `UNKNOWN_PREREQUISITE` for both of the others | US-1.1 | P2 |
| SVC-CAT-02 | Offering creation and seat counts | Capacity 0, 1, 1000, 1001; unknown course; counts after 1 enroll | Invalid / ok / ok / invalid; `COURSE_NOT_FOUND`; counts are 1 enrolled and 1 available, derived from the rows | US-1.2, US-1.3, D-018 | P2 |
| SVC-LRN-01 | Learner creation and email uniqueness | Create `ava@example.test`, then `AVA@example.test` and `"  ava@example.test "` | First succeeds, stored lower-cased; the others return `LEARNER_EMAIL_EXISTS` | D-011, I8 | P2 |
| SVC-LRN-02 | Replacing completed courses | Ava enrolled; replace her completions with none | Completions are replaced; Ava stays `Enrolled` (A2) | US-2.2, AS-02 | P2 |
| SVC-LRN-03 | Lookup by email | `AVA@Example.test`; `nobody@example.test` | Ava is found; the unknown address returns empty | US-2.3 | P2 |

### 3.4 Concurrency and consistency

| ID | Title | Steps / input | Expected result | Traces | Pri |
|---|---|---|---|---|---|
| SVC-CON-01 | 50 parallel enrolls for 10 seats | Capacity 10; 50 eligible learners released together by a barrier | Exactly 10 Enrolled; 40 Waitlisted with positions 1–40, no gaps or duplicates; invariants hold | AC6, I1, I2, I5 | P1 |
| SVC-CON-02 | Parallel duplicate enrolls | 10 simultaneous enrolls by Ava | 1 success and 9 `ALREADY_ENROLLED`; one active row | AC2, AC6, I2 | P1 |
| SVC-CON-03 | Parallel repeated drops | Capacity 1; Ava enrolled; Ben, Cara waitlisted; 10 simultaneous drops by Ava | 1 success and 9 `NOT_REGISTERED`; only Ben promoted; Cara at position 1 | AC5, AC6 | P1 |
| SVC-CON-04 | Locks are per offering | Hold the lock for offering A; enroll into offering B | The B enroll completes while A's lock is held | D-019, AS-14 | P1 |
| SVC-CON-05 | Parallel learner creation with the same email | 10 simultaneous creates of `ava@example.test` | Exactly 1 learner; 9 `LEARNER_EMAIL_EXISTS` | I8, D-011 | P2 |
| SVC-CON-06 | `Version` token rejects a stale write | Two unit-of-work instances load the same offering; both enroll; both save | The second save throws `ConcurrencyConflictException`. **First verify that InMemory enforces this**; if it doesn't, run the test only in `Integration` | D-019, open item | P1 |
| SVC-CON-07 | Bounded retry on conflict | A fake unit of work throws `ConcurrencyConflictException` (a) twice, then succeeds; (b) four times | (a) success after 3 attempts; (b) `CONCURRENCY_CONFLICT` after 3 retries; no partial state | D-019 | P1 |

## 4. Infrastructure tests

| ID | Title | Steps / input | Expected result | Traces | Pri |
|---|---|---|---|---|---|
| INF-01 | Provider selection by environment | Build the services for `Development`, `Testing`, `Production` (with a dummy connection string) | InMemory, InMemory, SqlServer | D-006, US-0.2 | P2 |
| INF-02 | Concurrency exception translation | Force `DbUpdateConcurrencyException` in `EfUnitOfWork.SaveChangesAsync` | `ConcurrencyConflictException` is thrown; no EF type escapes | D-032, US-0.6 | P1 |
| INF-03 | Repository queries | Seed a mix of statuses and queue numbers | The waitlist is returned in `QueueNumber` order, active only; the active-registration lookup ignores terminal rows; enrolled count is correct | D-017, D-018 | P1 |
| INF-04 | Migration constraints | Generate the SQL Server script (`dotnet ef migrations script`) and check its text | It contains: a filtered unique index on `(OfferingId, LearnerId)` for active statuses; a unique index on `Email`; `CHECK (Capacity BETWEEN 1 AND 1000)`; an index on `(OfferingId, Status, QueueNumber)` | US-9.1, US-9.2, I2, I8 | P2 |
| INF-05 | *(Optional)* SQL Server and JWT run | Run the Service and API suites against LocalDB or a container, with locally signed JWTs | All pass; SVC-CON-06 passes on SQL Server; JWT validation accepts valid tokens and rejects bad issuer, audience, expiry, or signature | US-9.3, D-027, AS-12 | P3 |

## 5. API integration tests (`WebApplicationFactory`)

| ID | Title | Steps / input | Expected result | Traces | Pri |
|---|---|---|---|---|---|
| API-01 | Happy path for all 16 operations | Call each operation with valid input and the right token | Status as in `openapi.yaml` (200/201); response body matches the schema; `Location` header on every 201 | PO-9, US-0.4, US-6.1 | P1 |
| API-02 | ProblemDetails for each error code | Trigger each `ErrorCode` | `application/problem+json`; correct status; `code`; and where relevant `missingPrerequisites`, `currentRegistration`, `errors` | AC5, D-021, US-0.3 | P1 |
| API-03 | Validation failures | Malformed JSON; unknown property; `learnerId` 0 or −5 or `"abc"`; capacity 0 or 1001; route ids `abc`, `0` | `400 VALIDATION_FAILED` with field `errors`; state unchanged | AC5, D-031 | P1 |
| API-04 | Check order and existence hiding | (a) Learner posts an invalid body to an Admin endpoint; (b) learner posts an invalid body to their own enroll; (c) learner targets unknown learner id 99999; (d) Admin targets 99999; (e) anonymous user posts an invalid body | (a) 403; (b) 400; (c) 403; (d) 404 `LEARNER_NOT_FOUND`; (e) 401 | D-022, US-3.3, US-3.4 | P1 |
| API-05 | Catalog error responses | Duplicate course; unknown prerequisite; unknown course on offering create; unknown course code on read | 409 `COURSE_CODE_EXISTS`; 422 `UNKNOWN_PREREQUISITE`; 404 `COURSE_NOT_FOUND` (both) | US-1.1, US-1.2 | P2 |
| API-06 | Offering listing and seat counts | Two offerings; filter by `courseCode`; after enrolls | The filter works; `seats` values are correct and never negative | US-1.3 | P2 |
| API-07 | Roster and waitlist endpoints | Mixed statuses; `?status=Waitlisted`; `GET …/waitlist` | The filter works and history is included; the waitlist is ordered with positions 1..n | US-6.2, US-6.3, I5 | P1 |
| API-08 | Email exposure is limited | Read registrations, the waitlist, a drop result, and the roster | No `email` field; `learnerId` only | D-023, AS-15 | P2 |
| API-09 | Unhandled exception | Force a test-only endpoint or service to throw | 500 ProblemDetails; no stack trace or exception message in the body | US-0.3 | P2 |
| API-10 | Runtime OpenAPI matches the contract | Fetch the runtime document; compare it with `openapi.yaml` | Same paths, operations, response codes, and security scheme | D-010, US-0.4 | P2 |
| API-11 | Swagger UI only in Development | Request the Swagger UI path in Development and in Production-mode hosts | 200 in Development; 404 in Production | US-0.4 | P3 |
| API-12 | Logging hygiene | Capture logs during authenticated requests and a failed login | No bearer token values and no email addresses in the log output | §8.5, AS-15 | P2 |
| API-13 | Authentication challenge and scheme fencing | No token; bad token; Production-mode host with `dev-admin-token` | 401 with `WWW-Authenticate: Bearer`; the development scheme is not registered in Production | US-3.1, US-3.2 | P2 |

## 6. Test-support self-test

| ID | Title | Steps / input | Expected result | Traces | Pri |
|---|---|---|---|---|---|
| SUP-01 | The invariant checker detects each violation | Seed corrupt data, one case per invariant: enrolled > capacity; two active rows for one learner; free seat with a non-empty waitlist; duplicate or gap in positions; duplicate email | Each case fails with a message naming the invariant; clean data passes | US-7.3, I1–I5, I8 | P1 |

## 7. Non-functional and process checks

| ID | Title | Steps | Expected result | Traces | Pri |
|---|---|---|---|---|---|
| NF-01 | Concurrency stability | Run the `concurrency` category 10 times in a row | 10/10 pass with no intermittent failures | AC6, US-8.4 | P1 |
| NF-02 | Fault injection proves the tests have teeth | Apply each fault in [Test_Strategy §6.4](Test_Strategy.md#64-fault-injection-check-verifying-the-tests-ac7), run the suite, revert | Each fault is caught by the named tests; results recorded in AI-Usage.md | AC7, US-10.3 | P1 |
| NF-03 | Fresh-clone build and test | Clone; run the README commands on a clean machine with the .NET 10 SDK | Build succeeds; all non-Integration tests pass; the API starts with Swagger UI | DEL-1, DEL-4, US-10.1 | P1 |

---

## 8. Acceptance scenarios (Gherkin)

These are the executable specifications in [`Code/tests/CourseRegistration.AcceptanceTests/Features`](../../Code/tests/CourseRegistration.AcceptanceTests/Features). The IDs below are assigned here for traceability; the feature files use the titles. **O** = scenario outline (runs once per example row). Every scenario also runs the invariant check (`AfterScenario`).

### Enrollment.feature (AC1, AC2)
| ID | Scenario | Tags |
|---|---|---|
| AT-ENR-01 | Eligible learner enrolls when seats are available | @AC1 @smoke |
| AT-ENR-02 | The last available seat can be taken | @AC1 |
| AT-ENR-03 | The registrar enrolls a learner on their behalf | @AC1 |
| AT-ENR-04 | Eligible learner joins the waitlist when the offering is full | @AC2 @smoke |
| AT-ENR-05 | Waitlist positions follow the order of requests | @AC2 |
| AT-ENR-06 | A duplicate request from an enrolled learner creates no new record | @AC2 |
| AT-ENR-07 | A duplicate request from a waitlisted learner keeps a single entry and its position | @AC2 |
| AT-ENR-08 | A duplicate request made by the registrar is rejected the same way | @AC2 |
| AT-ENR-09 | A learner who dropped may register again and joins the back of the waitlist | @AC2 @D-024 |

### Prerequisites.feature (AC1, AC4)
| ID | Scenario | Tags |
|---|---|---|
| AT-PRE-01 | A learner missing a prerequisite is rejected while seats are available | @AC4 @smoke |
| AT-PRE-02 | A learner missing a prerequisite is not waitlisted when the offering is full | @AC4 |
| AT-PRE-03 | **O** Learners who completed every prerequisite are eligible (3 rows) | @AC1 |
| AT-PRE-04 | **O** Learners missing any prerequisite are rejected (4 rows) | @AC4 |
| AT-PRE-05 | A course without prerequisites accepts any learner | @AC1 |
| AT-PRE-06 | A learner may enroll after the registrar records the missing prerequisite | @AC1 |

### DropAndPromotion.feature (AC3, AC4)
| ID | Scenario | Tags |
|---|---|---|
| AT-DROP-01 | Dropping with an empty waitlist opens a seat | @AC3 |
| AT-DROP-02 | Dropping promotes the earliest waitlisted learner | @AC3 @smoke |
| AT-DROP-03 | Successive drops promote learners in FIFO order | @AC3 |
| AT-DROP-04 | The registrar drops a learner on their behalf | @AC3 |
| AT-DROP-05 | An ineligible learner at the head of the waitlist is skipped and removed | @AC4 @smoke |
| AT-DROP-06 | Several ineligible learners at the head are all skipped in a single drop | @AC4 |
| AT-DROP-07 | The seat stays open when no waitlisted learner is eligible | @AC4 |
| AT-DROP-08 | A removed learner is not promoted later, even after regaining eligibility | @AC4 |
| AT-DROP-09 | A removed learner who regains eligibility must request again and joins the back | @AC4 @D-024 |
| AT-DROP-10 | A waitlisted learner leaves the waitlist without anyone being promoted | @AC3 @D-008 |

### InvalidRequests.feature (AC5)
| ID | Scenario | Tags |
|---|---|---|
| AT-INV-01 | A repeated drop is rejected and changes nothing | @AC5 @smoke |
| AT-INV-02 | A drop by a learner who never registered is rejected and changes nothing | @AC5 |
| AT-INV-03 | A repeated drop never triggers a second promotion | @AC5 |
| AT-INV-04 | Enrolling in an offering that does not exist | @AC5 |
| AT-INV-05 | Enrolling a learner that does not exist | @AC5 |
| AT-INV-06 | Dropping from an offering that does not exist | @AC5 |
| AT-INV-07 | Dropping a learner that does not exist | @AC5 |
| AT-INV-08 | **O** Malformed enrollment requests are rejected (6 rows) | @AC5 |
| AT-INV-09 | **O** Malformed identifiers in the URL are rejected (3 rows) | @AC5 |

### Concurrency.feature (AC6)
| ID | Scenario | Tags |
|---|---|---|
| AT-CONC-01 | Parallel enrollment never exceeds capacity | @AC6 @concurrency @smoke |
| AT-CONC-02 | Parallel duplicate requests from one learner create a single registration | @AC6 @concurrency |
| AT-CONC-03 | Parallel repeated drops promote exactly one learner | @AC6 @concurrency |
| AT-CONC-04 | Mixed parallel drops and enrollments keep the registration invariants | @AC6 @concurrency |

### Authentication.feature
| ID | Scenario | Tags |
|---|---|---|
| AT-AUTHN-01 | **O** Requests without a valid bearer token are rejected (4 rows) | @security @authentication |
| AT-AUTHN-02 | Read-only endpoints also require a token | @security |
| AT-AUTHN-03 | A valid development token is accepted | @security |
| AT-AUTHN-04 | Development tokens are not accepted in the Production environment | @security @production |
| AT-AUTHN-05 | The API refuses to start in Production when development tokens are configured | @security @production |

### Authorization.feature
| ID | Scenario | Tags |
|---|---|---|
| AT-AUTHZ-01 | A learner cannot enroll another learner | @security @authorization |
| AT-AUTHZ-02 | A learner cannot drop another learner | @security @authorization |
| AT-AUTHZ-03 | A learner cannot view another learner's registration or profile | @security @authorization |
| AT-AUTHZ-04 | A learner targeting an unknown learner id gets 403, not 404 | @security @authorization |
| AT-AUTHZ-05 | A learner can view their own record and registration | @security @authorization |
| AT-AUTHZ-06 | **O** Learners cannot call registrar-only operations (7 rows) | @security @authorization |
| AT-AUTHZ-07 | **O** The registrar can call registrar-only operations (7 rows) | @security @authorization |
| AT-AUTHZ-08 | A signed-in user without a learner record cannot enroll | @security @authorization |
| AT-AUTHZ-09 | Any signed-in user can read the catalog | @security @authorization |

### LearnerIdentity.feature
| ID | Scenario | Tags |
|---|---|---|
| AT-LID-01 | The registrar creates a learner and the email is normalized | @learner-identity |
| AT-LID-02 | **O** A duplicate email is rejected regardless of case (3 rows) | @learner-identity |
| AT-LID-03 | A duplicate email padded with whitespace is rejected | @learner-identity |
| AT-LID-04 | **O** An invalid email is rejected (3 rows) | @learner-identity |
| AT-LID-05 | The registrar looks up a learner by email, ignoring case | @learner-identity |
| AT-LID-06 | Looking up an unknown email returns an empty result | @learner-identity |
| AT-LID-07 | A signed-in learner is matched to their record by email, ignoring case | @learner-identity |

---

## 9. Summary

| Level | Cases |
|---|---|
| Architecture | 1 |
| Core unit | 23 |
| Service component | 25 |
| Infrastructure | 5 (1 optional) |
| API integration | 13 |
| Test-support self-test | 1 |
| Non-functional / process | 3 |
| Acceptance scenarios | 59 (50 plain + 9 outlines with 40 example rows = **90 executions**) |
| **Total designed** | **71 cases + 59 scenarios** |
