# Course Registration: Enrollment and FIFO Waitlist

This is a take-home assessment: a REST API for course enrollment with a capacity limit and a FIFO waitlist. It covers:

- enrolling, and waitlisting when the offering is full;
- dropping, with automatic promotion from the waitlist;
- prerequisite checks;
- concurrency safety.

It was built design-first with AI, following the AI-DLC (AI-Driven Development Life Cycle) approach. Every decision and prompt is recorded.

**Submitted by:** Kapil Kapoor

**Status: Complete (2026-12-05)**
- **Delivered:** design, API contract, implementation, 164 xUnit tests, and the 59 Gherkin acceptance scenarios (90 runs, counting each outline example row) with their Reqnroll step definitions. Everything passes.
- **Decisions:** all decisions D-001 to D-044 are accepted (see the [decision log](Docs/Decision%20Log/DECISION_LOG.md)).

## Repository layout

```
Assignment/
├── README.md                       This file
├── Code/                           The .NET 10 solution
│   ├── CourseRegistration.sln
│   ├── README.md                   Build, run and test guide (same content as the sections below)
│   ├── LIMITATIONS.md              Known limitations and residual risks
│   ├── global.json, Directory.Build.props, Directory.Packages.props, .editorconfig, dotnet-tools.json
│   ├── src/                        Api, Service, Core, Infrastructure (see "Solution layout")
│   └── tests/
│       ├── CourseRegistration.Tests            xUnit tests (164)
│       ├── CourseRegistration.AcceptanceTests  Reqnroll acceptance tests: Features/, Steps/, Support/ (59 scenarios)
│       └── coverage.runsettings                Coverage settings (generated code excluded)
└── Docs/                           Everything that is not code
    ├── Requirement Specification/  The assessment brief (PDF)
    ├── Design/                     DESIGN.md (architecture and rules) and openapi.yaml (API contract)
    ├── Decision Log/               DECISION_LOG.md: every decision and assumption, with origin and status
    ├── Implementation Plan/        Implementation_Plan.md (milestones) and Feature_and_UserStories.md
    ├── Testing/                    Test_Strategy.md, Test_Cases.md, Traceability_Matrix.md
    │   └── Evidence/               Test run, coverage, fault injection, generated SQL schema
    └── AI-Usage.md                 AI prompt and use record: prompts, outcomes, errors caught, evidence
```

### Code folder

| Path | What it holds |
|---|---|
| [Code/src/CourseRegistration.Core](Code/src/CourseRegistration.Core) | Entities with lifecycle transitions, pure domain rules (`PrerequisitePolicy`, `WaitlistPromotion`), `Result`/`Error`, and the repository interfaces. No dependencies. |
| [Code/src/CourseRegistration.Service](Code/src/CourseRegistration.Service) | Use cases. Each one takes a lock, loads data, applies the Core rules, saves once, and retries on a concurrency conflict. |
| [Code/src/CourseRegistration.Infrastructure](Code/src/CourseRegistration.Infrastructure) | EF Core `DbContext`, entity configurations, repositories, and the SQL Server migration. |
| [Code/src/CourseRegistration.Api](Code/src/CourseRegistration.Api) | Controllers, ProblemDetails errors, authentication and authorization, Swagger, and the Development seed data. |
| [Code/tests/CourseRegistration.Tests](Code/tests/CourseRegistration.Tests) | Tests at each level: architecture, Core, Service (including concurrency), Infrastructure, API, and the OpenAPI contract. |
| [Code/tests/CourseRegistration.AcceptanceTests](Code/tests/CourseRegistration.AcceptanceTests) | Gherkin feature files for acceptance criteria AC1–AC6 and the security rules, run by Reqnroll. The step definitions drive the real HTTP API in memory, with a fresh host per scenario and an invariant check after each one. |
| [Code/README.md](Code/README.md), [Code/LIMITATIONS.md](Code/LIMITATIONS.md) | The developer guide and the limitations. |

### Docs folder

| Document | What it holds |
|---|---|
| [Course-Registration-AI-Assisted-Assessment.pdf](Docs/Requirement%20Specification/Course-Registration-AI-Assisted-Assessment.pdf) | The assessment brief and acceptance criteria. |
| [DESIGN.md](Docs/Design/DESIGN.md) | Architecture, data model, rules, concurrency and security. |
| [openapi.yaml](Docs/Design/openapi.yaml) | The API contract and source of truth. A test checks that the runtime Swagger document matches it. |
| [DECISION_LOG.md](Docs/Decision%20Log/DECISION_LOG.md) | Every decision, with its origin (candidate or AI). |
| [Implementation_Plan.md](Docs/Implementation%20Plan/Implementation_Plan.md), [Feature_and_UserStories.md](Docs/Implementation%20Plan/Feature_and_UserStories.md) | Milestones, estimates, features and user stories with acceptance criteria. |
| [Test_Strategy.md](Docs/Testing/Test_Strategy.md), [Test_Cases.md](Docs/Testing/Test_Cases.md), [Traceability_Matrix.md](Docs/Testing/Traceability_Matrix.md) | How the work is tested, and how requirements trace to tests. |
| [Testing/Evidence](Docs/Testing/Evidence) | Raw verification output (see [Test evidence](#test-evidence)). |
| [AI-Usage.md](Docs/AI-Usage.md) | Prompts, AI errors that were caught, and verification evidence. |
| [LIMITATIONS.md](Code/LIMITATIONS.md) | Known limitations and residual risks. |

### Suggested reading order

1. The brief, in [Requirement Specification](Docs/Requirement%20Specification).
2. [DESIGN.md](Docs/Design/DESIGN.md) and [openapi.yaml](Docs/Design/openapi.yaml).
3. [DECISION_LOG.md](Docs/Decision%20Log/DECISION_LOG.md).
4. Run the [walkthrough](#walkthrough-enroll-waitlist-drop-and-promotion) below.
5. [Testing](Docs/Testing) and its [Evidence](Docs/Testing/Evidence).
6. [LIMITATIONS.md](Code/LIMITATIONS.md).
7. [AI-Usage.md](Docs/AI-Usage.md).

> [Code/README.md](Code/README.md) has the same build, run and test content as the sections below, with paths relative to `Code/`. If you change one, change the other.

## Prerequisites

- **.NET 10 SDK.** [`Code/global.json`](Code/global.json) pins 10.0.404 and allows newer feature bands.
- **Nothing else is needed for Development and the tests.** Both use the EF Core InMemory provider.
- **Optional:** SQL Server or LocalDB, only to apply the migration.

## Solution layout (`Code/`)

The architecture is Onion: dependencies point inwards, and `Core` references nothing.

```
src/
  CourseRegistration.Core            Entities, lifecycle transitions, pure domain rules
                                     (PrerequisitePolicy, WaitlistPromotion),
                                     Result/Error, repository interfaces
  CourseRegistration.Service         Use cases: locks, load, apply Core rules, one SaveChanges, retry
  CourseRegistration.Infrastructure  EF Core DbContext, configurations, repositories, SQL Server migration
  CourseRegistration.Api             Controllers, ProblemDetails, authentication and authorization, Swagger
tests/
  CourseRegistration.Tests            xUnit: Core, Service, Infrastructure, API, architecture and contract tests
  CourseRegistration.AcceptanceTests  Reqnroll acceptance tests: 8 Gherkin features (59 scenarios, 90 runs) and their step definitions
```

## Data model

Six tables. The full design, with every constraint, is in [DESIGN.md section 4](Docs/Design/DESIGN.md#4-data-model), and the generated SQL Server schema is in [InitialCreate.sql](Docs/Testing/Evidence/InitialCreate.sql).

```mermaid
erDiagram
    COURSE ||--o{ COURSE_PREREQUISITE : requires
    COURSE ||--o{ OFFERING : "is offered as"
    LEARNER ||--o{ LEARNER_COMPLETED_COURSE : "has completed"
    OFFERING ||--o{ REGISTRATION : has
    LEARNER ||--o{ REGISTRATION : makes

    COURSE {
        int Id PK
        string Code UK "upper-case, 2-20 chars"
        string Title
    }
    COURSE_PREREQUISITE {
        int CourseId PK,FK
        string PrerequisiteCode PK "must exist in catalog at creation"
    }
    OFFERING {
        int Id PK
        int CourseId FK
        string Term
        int Capacity "1..1000, immutable"
        long NextQueueNumber "monotonic waitlist ticket"
        int Version "concurrency token"
    }
    LEARNER {
        int Id PK
        string Email UK "trimmed, lower-case, max 254, immutable"
        string DisplayName
    }
    LEARNER_COMPLETED_COURSE {
        int LearnerId PK,FK
        string CourseCode PK
    }
    REGISTRATION {
        int Id PK
        int OfferingId FK
        int LearnerId FK
        string Status "Enrolled|Waitlisted|Dropped|LeftWaitlist|RemovedIneligible"
        long QueueNumber "nullable; set when waitlisted"
        datetime CreatedAt
        datetime StatusChangedAt
        string StatusReason "nullable"
    }
```

Key points:

- **Counts are computed, not stored.** Enrolled and waitlisted counts come from `Registration` rows, so they cannot drift out of step with the records.
- **Waitlist order is explicit.** `QueueNumber` comes from `Offering.NextQueueNumber`, incremented in the same unit of work. The position is the rank among the offering's `Waitlisted` rows, so removing an entry never means renumbering.
- **Rows are never deleted.** A status change keeps the history, which explains every skip and promotion. `Enrolled` and `Waitlisted` are active; `Dropped`, `LeftWaitlist` and `RemovedIneligible` are terminal, and a later request creates a new registration.
- **Concurrency and integrity.** `Offering.Version` is the concurrency token. SQL Server adds a `CHECK` on capacity, unique indexes on course code and learner email, and a filtered unique index allowing one active registration per learner and offering.

## Build, run and test

From the repository root (the commands change into `Code/` first):

```bash
cd Code
dotnet build                                   # warnings are errors; analyzers at latest-recommended
dotnet run --project src/CourseRegistration.Api --launch-profile https
dotnet test                                    # everything: 164 xUnit tests + 90 acceptance scenario runs
dotnet test tests/CourseRegistration.AcceptanceTests   # only the Gherkin acceptance scenarios
dotnet test --filter "Category=concurrency"    # concurrency tests in both suites
dotnet test --filter "Category=smoke"          # fast acceptance subset; also AC1 to AC6, security, production, learner-identity
dotnet test --filter "FullyQualifiedName~CourseRegistration.Tests.Core"   # one area: Core, Service, Infrastructure, Api
dotnet test --settings tests/coverage.runsettings --collect:"XPlat Code Coverage"   # line coverage
```

The API listens on `https://localhost:5001` and `http://localhost:5000`. If the HTTPS development certificate is not trusted, run `dotnet dev-certs https --trust` once, or pass `-k` to curl.

**Swagger UI:** <https://localhost:5001/swagger>. It is served in Development and Testing only. Click **Authorize** and paste one of the tokens below.

## Authentication in Development

Development uses fixed bearer tokens from [`appsettings.Development.json`](Code/src/CourseRegistration.Api/appsettings.Development.json). They are **fake placeholders and not secrets**. The app refuses to start if they are configured in any other environment.

Each learner token signs in as one of the [seeded learners](#seeded-data). The API links a token to a learner record by its email claim, so `GET /api/learners/me` returns that learner.

| Token | Email claim | Role | Signs in as | Completed courses (seeded) |
|---|---|---|---|---|
| `dev-admin-token` | registrar@example.test | Admin | The registrar; there is no learner record, so `GET /api/learners/me` returns 404 | — |
| `dev-learner-a-token` | learner.a@example.test | Learner | Learner 1 (Learner A) | `CS101` |
| `dev-learner-b-token` | learner.b@example.test | Learner | Learner 2 (Learner B) | none |
| `dev-learner-c-token` | learner.c@example.test | Learner | Learner 3 (Learner C) | `CS101` |
| `dev-learner-d-token` | learner.d@example.test | Learner | Learner 4 (Learner D) | `CS101` |

A Learner token can act only on its own learner id, for example `{"learnerId":3}` with `dev-learner-c-token`. Any other id returns `403 FORBIDDEN`. The Admin token can act on any learner.

Every endpoint needs a token; there is no anonymous access. In Production the API validates JWTs from an OIDC provider instead. Set `Authentication:Jwt:Authority` and `Audience`; the API reads the `email` and `roles` claims.

### Seeded data

On each start in Development, the InMemory database is empty and is seeded with:

- **Courses:**
  - `CS101` Introduction to Programming.
  - `CS201` Data Structures, which requires `CS101`.
  - `CS401` Advanced Algorithms, which requires `CS101`.
- **Offering 1:** `CS201`, term `2027-Spring`, capacity **2**.
- **Offering 2:** `CS401`, term `2027-Spring`, capacity **2**.

| Learner id | Email | Completed | Development token |
|---|---|---|---|
| 1 | learner.a@example.test | `CS101` | `dev-learner-a-token` |
| 2 | learner.b@example.test | nothing | `dev-learner-b-token` |
| 3 | learner.c@example.test | `CS101` | `dev-learner-c-token` |
| 4 | learner.d@example.test | `CS101` | `dev-learner-d-token` |

Learners A, C and D are eligible for both offerings, and B is eligible for neither until the registrar records `CS101`. Three eligible learners and a capacity of 2 are enough to show the waitlist and promotion without creating any data first.

## Walkthrough: enroll, waitlist, drop and promotion

This sequence was run against a freshly started API. The status code and key output of each step are shown after `#`. The shell variables are for bash; in PowerShell, use `curl.exe` and `$B="..."`.

```bash
B=https://localhost:5001
ADMIN="Authorization: Bearer dev-admin-token"
A="Authorization: Bearer dev-learner-a-token"
LB="Authorization: Bearer dev-learner-b-token"
LC="Authorization: Bearer dev-learner-c-token"
LD="Authorization: Bearer dev-learner-d-token"
J="Content-Type: application/json"

# 1. Learner B has not completed CS101, so they are rejected, not waitlisted.
curl -sk -X POST $B/api/offerings/1/registrations -H "$LB" -H "$J" -d '{"learnerId":2}'
#    422 PREREQUISITES_NOT_MET  "missingPrerequisites":["CS101"]

# 2. Learners A and C take the two seats of offering 1 (CS201). Learner D is waitlisted.
curl -sk -X POST $B/api/offerings/1/registrations -H "$A"  -H "$J" -d '{"learnerId":1}'   # 201 "status":"Enrolled"
curl -sk -X POST $B/api/offerings/1/registrations -H "$LC" -H "$J" -d '{"learnerId":3}'   # 201 "status":"Enrolled"
curl -sk -X POST $B/api/offerings/1/registrations -H "$LD" -H "$J" -d '{"learnerId":4}'   # 201 "status":"Waitlisted","waitlistPosition":1

# 3. Enrolling twice is reported, not duplicated.
curl -sk -X POST $B/api/offerings/1/registrations -H "$A" -H "$J" -d '{"learnerId":1}'
#    409 ALREADY_ENROLLED, with "currentRegistration"

# 4. A drops. The head of the waitlist (D) is promoted in the same operation.
curl -sk -X DELETE $B/api/offerings/1/registrations/1 -H "$A"
#    200 "newStatus":"Dropped","promoted":{"learnerId":4,...},"seats":{"capacity":2,"enrolledCount":2,"waitlistCount":0,...}

# 5. A repeat drop changes nothing.
curl -sk -X DELETE $B/api/offerings/1/registrations/1 -H "$A"      # 404 NOT_REGISTERED

# 6. Seat counts, waitlist and roster (the roster keeps history and reasons).
curl -sk $B/api/offerings/1 -H "$A"
curl -sk $B/api/offerings/1/waitlist -H "$ADMIN"
curl -sk $B/api/offerings/1/registrations -H "$ADMIN"              # D shows "statusReason":"PromotedFromWaitlist"

# 7. A learner cannot act on another learner's registration.
curl -sk $B/api/offerings/1/registrations/1 -H "$LB"               # 403 FORBIDDEN

# 8. The registrar records CS101 for B, who can then enroll in offering 2 (CS401).
curl -sk -X PUT  $B/api/learners/2/completed-courses -H "$ADMIN" -H "$J" -d '{"completedCourseCodes":["CS101"]}'   # 200
curl -sk -X POST $B/api/offerings/2/registrations -H "$LB" -H "$J" -d '{"learnerId":2}'      # 201 "status":"Enrolled"
```

Every error is an RFC 9457 `application/problem+json` response with a stable `code`, such as `PREREQUISITES_NOT_MET`, `ALREADY_ENROLLED`, `NOT_REGISTERED` or `VALIDATION_FAILED`. The full list is in `openapi.yaml`.

## Configuration outside Development

| Key | Purpose |
|---|---|
| `ConnectionStrings:CourseRegistration` | SQL Server connection string. Required outside Development and Testing. Supply it from a secret store, never from source. |
| `Authentication:Jwt:Authority`, `Authentication:Jwt:Audience` | OIDC issuer and API audience. Both are required. |
| `Swagger:Enabled` | Defaults to `true` in Development and Testing and `false` elsewhere. |

## Database migration (SQL Server)

The initial migration is in [`Code/src/CourseRegistration.Infrastructure/Migrations`](Code/src/CourseRegistration.Infrastructure/Migrations). The generated script is checked in at [`Docs/Testing/Evidence/InitialCreate.sql`](Docs/Testing/Evidence/InitialCreate.sql). It includes:

- the capacity `CHECK` constraint;
- the unique course code and learner email indexes;
- the filtered unique index that allows only one active registration per learner and offering.

From the repository root (the commands change into `Code/` first):

```bash
cd Code
dotnet tool restore                      # restores the pinned dotnet-ef
dotnet ef migrations script --idempotent \
  --project src/CourseRegistration.Infrastructure --startup-project src/CourseRegistration.Infrastructure \
  --output InitialCreate.sql

# To apply it to a database, point the design-time factory at it (the default is LocalDB):
COURSEREGISTRATION_MIGRATIONS_CONNECTION="Server=...;Database=CourseRegistration;..." \
  dotnet ef database update --project src/CourseRegistration.Infrastructure --startup-project src/CourseRegistration.Infrastructure
```

## Test evidence

These files are in [`Docs/Testing/Evidence`](Docs/Testing/Evidence):

| File | Contents |
|---|---|
| `test-run.txt` | Latest full run: 164 xUnit tests and 90 acceptance scenario runs passed, 0 failed. |
| `coverage.cobertura.xml` | Line coverage: Core 99%, Service 96%, Infrastructure 99% (migrations excluded), Api 92%; 95% overall. |
| `fault-injection.txt` | Six deliberate bugs, such as overbooking, LIFO order, skipped prerequisite checks and undetected duplicates. Each one makes named xUnit tests fail. |
| `fault-injection-acceptance.txt` | The same bugs plus a broken ownership check, run against the acceptance scenarios. Each one makes named scenarios fail. |
| `InitialCreate.sql` | The generated SQL Server schema. |
