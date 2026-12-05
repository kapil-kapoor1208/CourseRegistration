# Design Specification: Course Enrollment and FIFO Waitlist

| | |
|---|---|
| Status | Draft for review. No implementation yet |
| API contract | [openapi.yaml](openapi.yaml) (OpenAPI 3.0.3) |
| Stack | .NET 10 ASP.NET Core Web API, EF Core (InMemory provider for Development, SQL Server for Production), xUnit, Reqnroll (Gherkin BDD acceptance tests; SpecFlow's successor) |
| Acceptance specs | [tests/CourseRegistration.AcceptanceTests/Features](../../Code/tests/CourseRegistration.AcceptanceTests/Features) |
| Authentication | Development: static bearer tokens from configuration. Production: JWT bearer tokens from an external OpenID Connect provider |

---

## 1. Purpose and scope

This service lets a learner **enroll in** and **drop** a course offering. When the offering is full, learners join a **FIFO waitlist**, and the earliest eligible learner is promoted when a seat opens.

**In scope**
- Enroll, drop, and automatic FIFO waitlist promotion for a course offering.
- A minimal **course catalog API**: create and read courses (with prerequisites) and offerings (with capacity).
- A minimal **learner API**: create and read learners, each identified by a unique **email**, and set their completed courses. This drives the prerequisite check and lets a test or demo revoke eligibility while a learner waits.
- **Authentication and role-based authorization:** simple bearer tokens in Development; a separate JWT scheme in Production.
- Persistence through EF Core, with the provider selected by environment.

**Out of scope:** frontend, user sign-up and login screens, token issuing (Production tokens come from the external provider), payments, multi-term registration rules, deployment, course or offering updates and deletes, pagination.

> **Deliberate deviation from the assessment brief.** The brief says not to add a course catalog, a new database, or identity integrations unless the starter requires them. No starter was supplied. The catalog API, EF Core persistence, and authentication were added at the product owner's request. They are kept deliberately thin:
> - The catalog is create and read only.
> - Development authentication is a static token lookup.
> - Production authentication uses only the standard ASP.NET Core JWT bearer handler; there is no custom identity code.
>
> The enrollment, drop, and waitlist slice stays the focus.

---

## 2. Assumptions and policies

| # | Topic | Decision |
|---|---|---|
| A1 | **Prerequisite rule** | A course has zero or more prerequisite course codes. A learner is *eligible* when their completed course codes contain **all** of them. Codes are compared case-insensitively and stored upper-case. |
| A2 | **When eligibility is checked** | At the enroll request, and again when a learner reaches the head of the waitlist during promotion. It is not re-checked for learners who are already enrolled. |
| A3 | **Ineligible at request time** | Rejected with `422 PREREQUISITES_NOT_MET`, listing the missing codes. The learner is **not** placed on the waitlist; only eligible learners join it. |
| A4 | **Ineligible at the head of the waitlist** | **Skip and remove.** The registration moves to `RemovedIneligible` with the missing codes recorded as the reason. Promotion then continues with the next learner. The learner may submit a new request later and joins the back of the queue. |
| A5 | **"Enroll only once"** | A learner has at most **one active** registration (`Enrolled` or `Waitlisted`) per offering. A repeat request returns `409 ALREADY_ENROLLED` or `409 ALREADY_WAITLISTED` with the existing registration, and no new record is created. |
| A6 | **Re-registration after leaving** | After `Dropped`, `LeftWaitlist`, or `RemovedIneligible`, a new request creates a **new** registration row; the history is kept. The usual rules apply, so a full offering puts the learner at the back of the queue. |
| A7 | **Drop** | `DELETE` on the active registration. An enrolled learner becomes `Dropped`, which opens a seat and triggers promotion. A waitlisted learner becomes `LeftWaitlist`; no seat opens, so nobody is promoted. |
| A8 | **Duplicate or invalid drop** | No active registration returns `404 NOT_REGISTERED`. An unknown offering or learner returns `404` with a specific error code. State is unchanged in every case. |
| A9 | **Capacity** | Set when the offering is created (1 to 1000) and cannot change afterwards, because there is no update endpoint. |
| A10 | **Learner identity** | Every learner has a required, **unique email**, compared case-insensitively, stored trimmed and lower-cased, and unchangeable after creation. The email links an authenticated caller to their learner record. The integer `learnerId` stays the key used in URLs and relationships. The only other personal data stored is a display name. |
| A11 | **Learner records are created by an Admin** | There is no self-registration. A user who signs in with an email that has no learner record can read the catalog, but cannot enroll until an Admin creates the record. |
| A12 | **Completed courses are set by an Admin only** | Learners cannot declare their own completions, so they cannot bypass the prerequisite rule. |
| A13 | **"SQL for Prod"** | **Microsoft SQL Server**, as confirmed by the product owner. |
| A14 | **Production identity provider** | Any OpenID Connect provider that issues JWT access tokens with a **verified email** claim and a **roles** claim, such as Microsoft Entra ID. |

---

## 3. Architecture

### 3.1 High-level component diagram

```mermaid
flowchart LR
    Client["API client<br/>(Swagger UI, curl, tests)"]
    IdP["External OIDC identity provider<br/>(Production only)"]

    subgraph Api["CourseRegistration.Api — ASP.NET Core Web API"]
        direction TB
        subgraph Sec["Security pipeline"]
            direction TB
            AUTHN{{"Authentication<br/>Dev: DevBearerTokenHandler<br/>Prod: JwtBearer handler"}}
            AUTHZ["Authorization policies<br/>AdminOnly · Authenticated<br/>SelfOrAdmin (resource check)"]
            CU["CurrentUser accessor<br/>(email, roles → learnerId)"]
        end
        CC["CoursesController"]
        OC["OfferingsController"]
        LC["LearnersController"]
        RC["RegistrationsController"]
        MW["Validation + ProblemDetails<br/>error mapping"]
        SW["OpenAPI / Swagger UI<br/>(Bearer 'Authorize')"]
    end

    subgraph Svc["CourseRegistration.Service — application services (orchestration)"]
        direction TB
        CS["CatalogService"]
        LS["LearnerService"]
        RS["RegistrationService<br/>(enroll · drop: lock → load → decide → save)"]
        LK["OfferingLockProvider · LearnerCreationLock<br/>ConcurrencyRetry"]
    end

    subgraph Core["CourseRegistration.Core — domain model, domain services, abstractions"]
        direction TB
        DS["Domain services (pure, no I/O):<br/>PrerequisitePolicy · WaitlistPromotion"]
        DM["Entities with state transitions:<br/>Course, Offering, Learner, Registration<br/>Enums: RegistrationStatus"]
        RES["Result#lt;T#gt; · Error · ErrorCode<br/>ConcurrencyConflictException"]
        ABS["Abstractions: IUnitOfWork,<br/>I…Repository interfaces"]
        NRM["Normalisation: CourseCode, Email"]
    end

    subgraph Infra["CourseRegistration.Infrastructure — persistence"]
        direction TB
        REPO["EF repositories + EfUnitOfWork<br/>(implement Core abstractions)"]
        DB["RegistrationDbContext<br/>(EF Core)"]
        CFG["AddInfrastructure():<br/>provider selection by environment"]
        MIG["EF migrations<br/>(SQL Server only)"]
    end

    InMem[("EF Core InMemory<br/>Development")]
    Sql[("SQL Server<br/>Production")]

    Client -->|"HTTPS + Authorization: Bearer"| AUTHN
    IdP -.->|"issues JWT to client;<br/>signing keys fetched by API"| AUTHN
    AUTHN --> AUTHZ --> CC & OC & LC & RC
    CU --> LS
    RC --> CU
    LC --> CU
    CC & OC --> CS
    LC --> LS
    RC --> RS
    RS --> LK
    RS -->|"decide"| DS
    DS --> DM
    CS & LS & RS --> DM & RES & NRM
    CS & LS & RS -->|"via interfaces"| ABS
    REPO -.->|implements| ABS
    REPO --> DB
    CFG --> REPO
    DB -->|Development| InMem
    DB -->|Production| Sql
    MIG -.-> Sql
```

### 3.2 Projects

| Project | Responsibility |
|---|---|
| `CourseRegistration.Api` | Controllers; authentication schemes and authorization policies; `CurrentUser` accessor; request validation; mapping results to HTTP and ProblemDetails; OpenAPI and Swagger UI; DI composition; seed data for Development. |
| `CourseRegistration.Service` | **Application services (orchestration)**, sitting between the API controllers and Infrastructure:<ul><li>`CatalogService`, `LearnerService`, and `RegistrationService`.</li><li>The per-offering lock, the learner-creation lock, and bounded concurrency retries.</li></ul>Each use case follows the same steps: lock → load through the repositories → **ask Core's domain services and entities to decide** → one `IUnitOfWork.SaveChangesAsync` → retry on `ConcurrencyConflictException`. Exposes `I…Service` interfaces to the API. It has **no ASP.NET, authentication, or EF Core dependency**, and receives an already-authorized `learnerId`. |
| `CourseRegistration.Core` | **Domain model, domain services, and shared building blocks**. This is the centre of the onion:<ul><li>**Entities with behaviour.** `Registration` exposes the lifecycle transitions of §4.1 (`Enroll`, `Waitlist`, `Promote`, `Drop`, `LeaveWaitlist`, `RemoveIneligible`) and rejects invalid ones. `Offering` exposes `HasFreeSeat(enrolledCount)` and `IssueQueueNumber()`.</li><li>**Domain services** (pure functions, no I/O): `PrerequisitePolicy` returns the missing prerequisite codes; `WaitlistPromotion` takes the free seats, the FIFO waitlist and the prerequisites, and returns who is promoted and who is skipped, with their missing codes.</li><li>`Result<T>`, `Error`, `ErrorCode`, and `ConcurrencyConflictException`.</li><li>Persistence abstractions: `IUnitOfWork` and the `ICourseRepository`, `IOfferingRepository`, `ILearnerRepository`, and `IRegistrationRepository` interfaces.</li><li>Course-code and email normalisation.</li></ul>**No dependencies** on other projects or frameworks. |
| `CourseRegistration.Infrastructure` | **Persistence only**:<ul><li>`RegistrationDbContext` and entity configuration (keys, unique email index, concurrency token).</li><li>EF Core implementations of the Core repository and unit-of-work interfaces. `EfUnitOfWork` turns `DbUpdateConcurrencyException` into `ConcurrencyConflictException`.</li><li>`AddInfrastructure()` provider selection, and SQL Server migrations.</li></ul> |
| `CourseRegistration.Tests` | xUnit tests in folders that mirror the layers:<ul><li>`Core/`: **pure unit tests** of the domain rules (`PrerequisitePolicy`, `WaitlistPromotion` including skip-and-remove, and the `Registration` state transitions), plus result types and normalisation. No database or host is needed.</li><li>`Service/`: orchestration (enroll and drop end to end), concurrency, and the `Version` token, run against Infrastructure on InMemory.</li><li>`Api/`: `WebApplicationFactory` tests of status codes, ProblemDetails, and authentication.</li><li>`Support/`: `InvariantChecker`, the test host, and token helpers.</li></ul> |
| `CourseRegistration.AcceptanceTests` | BDD acceptance tests: Gherkin `.feature` files, one per capability, and their step definitions. They drive the real HTTP API in process through `WebApplicationFactory` (§10.1). |

#### 3.2.1 Dependency rules

```mermaid
flowchart LR
    Api["CourseRegistration.Api"] --> Service["CourseRegistration.Service"]
    Service --> Core["CourseRegistration.Core"]
    Infra["CourseRegistration.Infrastructure"] --> Core
    Api -.->|"composition root only<br/>(Program.cs: AddInfrastructure())"| Infra
    Api --> Core
```

- **Controllers call only `I…Service` interfaces.** They never use the `DbContext` or the repositories directly.
- **Service depends only on Core.** It never references EF Core or Infrastructure. All data access goes through `IUnitOfWork` and the repository interfaces.
- **Infrastructure depends only on Core.** It implements the interfaces and owns every EF Core detail.
- **Core depends on nothing.** It owns the **business rules**: the eligibility check, the promotion decision, and the valid registration state transitions. Service owns the **workflow**: locking, loading, saving, and retrying.
- **The Api references Infrastructure only to register it** in `Program.cs`. The Api also uses Core's `Result` and `ErrorCode` types to map results to HTTP.

#### 3.2.2 Onion architecture mapping

The solution follows Onion architecture: every dependency points inward, and the business rules sit at the centre (D-033).

```text
  Outer ring      Api (UI) · Infrastructure (EF Core, SQL Server/InMemory) · Tests
  Application     CourseRegistration.Service: use-case orchestration, locks, retries
  Domain services CourseRegistration.Core/DomainServices: PrerequisitePolicy, WaitlistPromotion
  Domain model    CourseRegistration.Core: entities and their transitions, Result/ErrorCode, repository interfaces
```

| Onion principle | How it is met |
|---|---|
| Dependencies point inward only | Api → Service → Core; Infrastructure → Core; Core → nothing |
| Business rules live in the domain rings | Eligibility, the promotion decision, and the state transitions are in Core and are pure, so they can be unit-tested without I/O |
| Repository interfaces are defined inward and implemented outward | The interfaces are in Core; Infrastructure implements them with EF Core |
| Infrastructure details do not leak inward | `DbUpdateConcurrencyException` becomes Core's `ConcurrencyConflictException` inside Infrastructure |
| Wiring happens in the outermost layer | `Program.cs` in the Api calls `AddServices()` and `AddInfrastructure()`. Deliberately, there is no separate host project, to keep the solution proportionate. |

### 3.3 Environment configuration

| Concern | Development and tests | Production |
|---|---|---|
| Database | `Microsoft.EntityFrameworkCore.InMemory`. Seeded with sample courses, two offerings, and learners. Data is lost on restart. Each test gets a uniquely named database. | `Microsoft.EntityFrameworkCore.SqlServer`. The connection string comes from a secret store or environment variable and is never committed. Schema is managed with EF migrations. |
| Authentication | `DevBearerToken` scheme: static tokens from `appsettings.Development.json` (§8.2). | `JwtBearer` scheme: tokens validated against the provider's authority and the API's audience (§8.3). |
| Swagger UI | Enabled, with an **Authorize** button that takes a development token. | Disabled by default. |

The rules must not depend on provider-specific behaviour. The InMemory provider has **no relational constraints, no real transactions, and no unique or filtered indexes**, so correctness in Development comes from the application design in §9 rather than the database.

### 3.4 Solution folder structure

```text
Code/
├── CourseRegistration.sln
├── src/
│   ├── CourseRegistration.Api/                  HTTP edge only
│   │   ├── Controllers/         Courses, Offerings, Learners, Registrations
│   │   ├── Contracts/           request/response DTOs (match openapi.yaml)
│   │   ├── Authentication/      DevBearerTokenHandler, JWT setup, Production guard
│   │   ├── Authorization/       policies, SelfOrAdminHandler, CurrentUser
│   │   ├── ErrorHandling/       Result → HTTP status + ProblemDetails mapper
│   │   ├── Seeding/             Development seed data
│   │   └── Program.cs           composition root, appsettings*.json
│   ├── CourseRegistration.Service/              application services (orchestration)
│   │   ├── Catalog/             ICatalogService, CatalogService
│   │   ├── Learners/            ILearnerService, LearnerService
│   │   ├── Registrations/       IRegistrationService, RegistrationService, DropResult, RegistrationView
│   │   ├── Concurrency/         OfferingLockProvider, LearnerCreationLock, ConcurrencyRetry
│   │   └── DependencyInjection/ AddServices()
│   ├── CourseRegistration.Core/                 domain model + domain services + abstractions
│   │   ├── Entities/            Course, CoursePrerequisite, Offering, Learner, LearnerCompletedCourse,
│   │   │                        Registration (with lifecycle transition methods)
│   │   ├── DomainServices/      PrerequisitePolicy, WaitlistPromotion, PromotionPlan
│   │   ├── Enums/               RegistrationStatus
│   │   ├── Results/             Result<T>, Error, ErrorCode
│   │   ├── Abstractions/        IUnitOfWork, ICourseRepository, IOfferingRepository, ILearnerRepository, IRegistrationRepository
│   │   ├── Exceptions/          ConcurrencyConflictException
│   │   └── Common/              CourseCode / Email normalisation, guard helpers
│   └── CourseRegistration.Infrastructure/       persistence only
│       ├── Persistence/         RegistrationDbContext, Configurations/ (one per entity)
│       ├── Repositories/        EF implementations of the Core interfaces, EfUnitOfWork
│       ├── Migrations/          SQL Server only
│       └── DependencyInjection/ AddInfrastructure(): InMemory (Development) / SQL Server (Production)
└── tests/
    ├── CourseRegistration.Tests/
    │   ├── Core/                pure domain tests: PrerequisitePolicy, WaitlistPromotion, Registration transitions;
    │   │                        result types, normalisation
    │   ├── Service/             enroll/drop orchestration, concurrency, Version token
    │   ├── Api/                 WebApplicationFactory: status codes, ProblemDetails, auth
    │   └── Support/             InvariantChecker, TestHost, token helpers
    └── CourseRegistration.AcceptanceTests/
        ├── Features/            8 Gherkin .feature files
        ├── StepDefinitions/     Catalog, Learner, Registration, Assertion, Security steps
        ├── Hooks/               BeforeScenario host, AfterScenario invariant check
        └── Support/             scenario context, actor clients, state snapshots
```

---

## 4. Data model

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

**Design notes**
- **Enrolled and waitlisted counts are never stored.** They are computed from `Registration` rows, so they cannot drift out of step with the records.
- **The waitlist position is not stored either.** It is the rank of `QueueNumber` among the offering's `Waitlisted` rows, so removing an entry never requires renumbering. `QueueNumber` comes from `Offering.NextQueueNumber`, which is incremented inside the same unit of work. That makes FIFO order explicit and independent of clocks or identity-column behaviour.
- Rows are never deleted. A status change keeps the history, which explains every skip and promotion.
- **Learner email uniqueness:**
  - Checked by `LearnerService` under a learner-creation lock, which works on InMemory.
  - **SQL Server only:** enforced by a unique index on `Learner.Email`. The column stores the normalized value, and the comparison is case-insensitive either way.
  - A duplicate returns `409 LEARNER_EMAIL_EXISTS`.
- Other indexes:
  - `(OfferingId, Status, QueueNumber)` for the waitlist head lookup.
  - **SQL Server only:** a filtered unique index on `(OfferingId, LearnerId) WHERE Status IN ('Enrolled','Waitlisted')`, as defence in depth for A5.
  - A `CHECK (Capacity BETWEEN 1 AND 1000)` constraint.
- Completed courses are free-text codes. A learner may have completed courses that aren't in this catalog.

### 4.1 Registration lifecycle

```mermaid
stateDiagram-v2
    [*] --> Enrolled: enroll, seat free, eligible
    [*] --> Waitlisted: enroll, full, eligible
    Waitlisted --> Enrolled: promoted (head of queue, eligible)
    Waitlisted --> RemovedIneligible: reached head, prerequisites missing
    Waitlisted --> LeftWaitlist: learner drops
    Enrolled --> Dropped: learner drops (opens seat → promotion)
    Dropped --> [*]
    LeftWaitlist --> [*]
    RemovedIneligible --> [*]
```

`Enrolled` and `Waitlisted` are **active** states. The other three are terminal; a later request creates a new registration (A6).

---

## 5. API design

The full contract, with schemas, security, examples, and error codes, is in [openapi.yaml](openapi.yaml). The base path is `/api`.

**Every endpoint requires a bearer token.** A missing or invalid token returns `401 UNAUTHENTICATED`. An authenticated caller who lacks the role, or acts on another learner, gets `403 FORBIDDEN`.

**Access levels used in the table below:**
- **Any:** any authenticated user.
- **Admin:** `Admin` role only.
- **Self/Admin:** a `Learner` acting on their own learner record (matched by token email), or an `Admin`.

| Area | Method and path | Purpose | Access | Success | Main errors (besides 401/403) |
|---|---|---|---|---|---|
| Catalog | `POST /courses` | Create a course with prerequisite codes | Admin | 201 | 400, 409 `COURSE_CODE_EXISTS`, 422 `UNKNOWN_PREREQUISITE` |
| Catalog | `GET /courses` | List courses | Any | 200 | — |
| Catalog | `GET /courses/{courseCode}` | Get a course | Any | 200 | 404 `COURSE_NOT_FOUND` |
| Catalog | `POST /offerings` | Create an offering (course, term, capacity) | Admin | 201 | 400, 404 `COURSE_NOT_FOUND` |
| Catalog | `GET /offerings?courseCode=` | List offerings with seat counts | Any | 200 | — |
| Catalog | `GET /offerings/{offeringId}` | Offering detail: capacity, enrolled, waitlisted, seats available | Any | 200 | 404 `OFFERING_NOT_FOUND` |
| Learners | `POST /learners` | Create a learner (email, display name, completed courses) | Admin | 201 | 400, 409 `LEARNER_EMAIL_EXISTS` |
| Learners | `GET /learners?email=` | Look up a learner by email | Admin | 200 (array, 0 or 1 item) | 400 |
| Learners | `GET /learners/me` | The caller's own learner record, resolved from the token email | Any | 200 | 404 `LEARNER_NOT_FOUND` (no learner record for this email) |
| Learners | `GET /learners/{learnerId}` | Get a learner | Self/Admin | 200 | 404 `LEARNER_NOT_FOUND` |
| Learners | `PUT /learners/{learnerId}/completed-courses` | Replace the completed-course set (can revoke eligibility) | Admin | 200 | 400, 404 |
| **Registration** | `POST /offerings/{offeringId}/registrations` | **Enroll** the learner, or waitlist them if the offering is full | Self/Admin (by `learnerId` in body) | 201 (`status` = `Enrolled` or `Waitlisted`) | 400, 404, 409 `ALREADY_ENROLLED` / `ALREADY_WAITLISTED`, 422 `PREREQUISITES_NOT_MET` |
| **Registration** | `DELETE /offerings/{offeringId}/registrations/{learnerId}` | **Drop** an enrolled learner (promotes the next) or remove a learner from the waitlist | Self/Admin | 200 `DropResult` | 404 `NOT_REGISTERED` / `OFFERING_NOT_FOUND` / `LEARNER_NOT_FOUND` |
| Registration | `GET /offerings/{offeringId}/registrations/{learnerId}` | The learner's active registration and waitlist position | Self/Admin | 200 | 404 `NOT_REGISTERED` |
| Registration | `GET /offerings/{offeringId}/registrations?status=` | Roster and history, filterable by status | Admin | 200 | 404 |
| Registration | `GET /offerings/{offeringId}/waitlist` | Waitlist in FIFO order with positions | Admin | 200 | 404 |

**Error model.** Every error uses RFC 9457 `application/problem+json` and carries a machine-readable `code` extension. Where useful, it also carries `missingPrerequisites`, `currentRegistration`, or field-level `errors`. A `401` also returns a `WWW-Authenticate: Bearer` header.

**Order of checks** (decides which error wins):
1. Authentication → 401.
2. Role policy → 403.
3. Request validation → 400.
4. Ownership (Self/Admin) → 403.
5. Resource existence → 404.
6. Business rules → 409 or 422.

Ownership is checked **before** existence, so a learner cannot use 404 responses to discover other learners' ids.

**Route identifiers are validated, not route-constrained.** `{offeringId}` and `{learnerId}` carry no route constraints (for example, no `:int` constraint). A non-integer or non-positive id therefore returns `400 VALIDATION_FAILED` rather than a routing `404`, so a malformed id is never mistaken for a missing resource.

**The drop response is explicit about side effects.** It reports the previous and new status, the learner promoted (if any), each learner skipped with their reason, and the resulting seat counts.

**Personal data in responses.** `email` appears only in `Learner` responses, which only the learner themself or an Admin can read. Registration, waitlist, and drop responses identify learners by `learnerId` only.

---

## 6. Core algorithms

The rules are split along the onion (D-033):
- **Core decides.** `PrerequisitePolicy`, `WaitlistPromotion`, and the entity transition methods are pure and perform no I/O.
- **Service orchestrates.** `RegistrationService` loads data, calls the Core rules, applies their decisions, and saves.

Each operation runs **inside the offering's lock** and commits with **a single `IUnitOfWork.SaveChangesAsync`** call. Infrastructure implements that call as one EF Core `SaveChanges`, which is atomic on SQL Server (EF wraps it in a transaction) and applied as one batch on InMemory. Either every change is committed or none is.

By the time the service is called, the API layer has already **authorized** the caller for the given `learnerId` (§8.4). The service applies the same rules whoever the caller is.

### 6.1 Enroll

```
Enroll(offeringId, learnerId):              -- caller already authorized for learnerId
  validate input                       → 400 VALIDATION_FAILED
  load offering                        → 404 OFFERING_NOT_FOUND
  load learner                         → 404 LEARNER_NOT_FOUND
  active = active registration (offering, learner)
  if active.Status == Enrolled         → 409 ALREADY_ENROLLED   (no write)
  if active.Status == Waitlisted       → 409 ALREADY_WAITLISTED (no write)
  missing = PrerequisitePolicy.Missing(course.prerequisites, learner.completed)   -- Core
  if missing not empty                 → 422 PREREQUISITES_NOT_MET (no write)
  if offering.HasFreeSeat(enrolledCount):                                         -- Core
      add Registration.Enroll(offering, learner)
  else:
      add Registration.Waitlist(offering, learner, offering.IssueQueueNumber())
  offering.Version++
  unitOfWork.SaveChangesAsync          → 201 Registration
```

### 6.2 Drop and promote

```
Drop(offeringId, learnerId):                -- caller already authorized for learnerId
  load offering / learner              → 404 when unknown
  active = active registration          → 404 NOT_REGISTERED when none (repeat drop)
  if active.Status == Waitlisted:
      active.LeaveWaitlist()           (no seat opened, no promotion)
  else:
      active.Drop()
      seats    = capacity − enrolledCount                    (≥ 1 now)
      waitlist = waitlisted registrations by QueueNumber, with each learner's completed courses
      plan     = WaitlistPromotion.Plan(seats, waitlist, course.prerequisites)   -- Core, pure
      for each p in plan.Promoted: p.Registration.Promote()          -- reason PromotedFromWaitlist
      for each k in plan.Skipped:  k.Registration.RemoveIneligible(k.Missing)
  offering.Version++
  unitOfWork.SaveChangesAsync          → 200 DropResult (built from plan)

WaitlistPromotion.Plan(seats, waitlist, prerequisites):   -- Core/DomainServices, no I/O
  promoted = [], skipped = []
  for candidate in waitlist (FIFO order):
      if seats == 0: stop
      missing = PrerequisitePolicy.Missing(prerequisites, candidate.completed)
      if missing empty: promoted += candidate; seats--
      else:             skipped  += (candidate, missing)
  return PromotionPlan(promoted, skipped)
```

The plan handles any number of ineligible learners at the head of the queue in one drop. A drop normally frees exactly one seat, so at most one learner is promoted. Because `WaitlistPromotion` is a pure function, skip-and-remove and FIFO order are unit-tested directly, without a database. The service loads the whole waitlist for planning, which keeps the domain service free of I/O. Waitlist length is **not** bounded by capacity, but for one offering it is expected to stay small (hundreds at most). See §12 for the follow-up if that assumption fails.

### 6.3 Drop with a skip (sequence)

```mermaid
sequenceDiagram
    autonumber
    participant C as Client (Learner 101)
    participant A as AuthN / AuthZ
    participant RC as RegistrationsController
    participant RS as RegistrationService
    participant L as OfferingLock
    participant WP as WaitlistPromotion (Core)
    participant DB as Repositories + IUnitOfWork (Infrastructure, EF Core)

    C->>A: DELETE /api/offerings/7/registrations/101<br/>Authorization: Bearer token
    A->>A: validate token → email, roles=[Learner]
    A->>DB: resolve learnerId by email → 101
    A->>A: Self/Admin check: 101 == 101 ✓
    A->>RC: authorized request
    RC->>RS: Drop(7, 101)
    RS->>L: acquire(offering 7)
    RS->>DB: load offering, active registration, waitlist (FIFO)
    RS->>RS: registration 101.Drop() (seat opens)
    RS->>WP: Plan(seats=1, waitlist=[205, 206, …], prerequisites)
    WP-->>RS: promoted [206], skipped [205: missing CS101]
    RS->>RS: 205.RemoveIneligible(CS101) · 206.Promote()
    RS->>DB: SaveChangesAsync (single unit, Version check)
    RS->>L: release
    RS-->>RC: DropResult {promoted: 206, skipped: [205]}
    RC-->>C: 200 OK
```

---

## 7. Invariants

The service must hold these after every request, including failed and unauthorized ones.

| ID | Invariant | Enforced by |
|---|---|---|
| I1 | `enrolledCount ≤ capacity` | Capacity check inside the lock, plus the optimistic `Version` check (§9) |
| I2 | At most one active registration per (offering, learner) | Duplicate check inside the lock. **SQL Server:** filtered unique index |
| I3 | No learner is both enrolled and waitlisted | Same as I2: one active row with one status |
| I4 | When `enrolledCount < capacity`, the waitlist is empty | Enroll waitlists only when full. Every seat release runs promotion before commit. Capacity is immutable (A9) |
| I5 | Promotion order follows `QueueNumber` ascending (FIFO) | Head selection by `QueueNumber`. Numbers are issued monotonically under the lock |
| I6 | Every `Enrolled` row was eligible when it entered that state | Prerequisite check at request (A3) and promotion (A4) |
| I7 | Failed, rejected, or unauthorized requests change nothing | Authorization and checks run before any write. One `SaveChanges` per operation |
| I8 | Learner emails are unique (case-insensitive) | Normalization plus a check under the creation lock. **SQL Server:** unique index |

The test suite includes an **invariant checker**. It asserts I1–I5 and I8 against the database after every step of a scenario and after the concurrency test.

---

## 8. Authentication and authorization

### 8.1 Principal model

After authentication, every request has a `ClaimsPrincipal` with:
- `email`: normalized to lower-case.
- one or more `role` claims: `Admin` and/or `Learner`.

`CurrentUser` exposes the email and roles, and resolves the caller's **learnerId** by looking up `Learner.Email`. The lookup is cached for the duration of the request. Both schemes below produce this same principal shape, so controllers and policies do not depend on the environment.

### 8.2 Development: static bearer tokens

- A small custom `AuthenticationHandler` (`DevBearerToken` scheme) reads `Authorization: Bearer <token>`. It looks the token up in configuration and builds the principal from the configured email and roles.
- Tokens are fake values for local use only, with emails on the reserved `example.test` domain. They are **not secrets** and must never be valid outside Development.

```json
// appsettings.Development.json (illustrative)
"Authentication": {
  "Scheme": "DevBearerToken",
  "DevTokens": [
    { "Token": "dev-admin-token",     "Email": "registrar@example.test", "Roles": ["Admin"] },
    { "Token": "dev-learner-a-token", "Email": "learner.a@example.test", "Roles": ["Learner"] },
    { "Token": "dev-learner-b-token", "Email": "learner.b@example.test", "Roles": ["Learner"] },
    { "Token": "dev-learner-c-token", "Email": "learner.c@example.test", "Roles": ["Learner"] },
    { "Token": "dev-learner-d-token", "Email": "learner.d@example.test", "Roles": ["Learner"] }
  ]
}
```

**Safeguards**
- The handler is **registered only when `IHostEnvironment.IsDevelopment()`** or the test host is running.
- At startup, if the environment is Production and any `DevTokens` configuration is present, the app **refuses to start**.
- Tokens are compared in constant time and never logged.
- The Development seed data creates matching learner records for the learner emails. It creates:
  - courses CS101, CS201 and CS401 (both of the latter require CS101);
  - offering 1 (CS201) and offering 2 (CS401), both 2027-Spring with capacity 2;
  - learners A, C and D, who have completed CS101, and learner B, who has completed nothing.
- Each learner token signs in as the learner with the same email: `dev-learner-a-token` to `dev-learner-d-token` map to learners 1 to 4. The registrar (`dev-admin-token`) has no learner record.

### 8.3 Production: JWT bearer tokens from an OIDC provider

- Uses the standard `Microsoft.AspNetCore.Authentication.JwtBearer` handler. Configuration comes from settings or a secret store:
  - `Authority`, for example `https://login.microsoftonline.com/{tenant}/v2.0`
  - `Audience`, for example `api://course-registration`
- Validates signature (keys fetched from the authority's discovery document), issuer, audience, and lifetime, with a small clock skew.
- **Claim mapping:**
  - `email`, or `preferred_username` as a fallback, becomes the normalized email.
  - The provider's `roles` claim becomes role claims.
- Tokens are issued by the external provider. **The API never issues tokens.**
- HTTPS is required, with no plain-HTTP endpoint.

### 8.4 Authorization policies

| Policy | Rule | Applied to |
|---|---|---|
| `Authenticated` (fallback policy) | Any valid token | Every endpoint, unless a stricter policy applies |
| `AdminOnly` | Role `Admin` | Catalog writes, learner create, lookup by email, completed-courses update, roster, waitlist |
| `SelfOrAdmin` | Role `Admin`, **or** role `Learner` and `CurrentUser.LearnerId == {learnerId}` from the route or body | Enroll, drop, get active registration, get learner |

`SelfOrAdmin` is a **resource-based** check: an `IAuthorizationHandler` receives the target `learnerId`. A `Learner` whose email has no learner record fails it with `403` (A11).

### 8.5 Security notes

- No credentials or real personal data appear in source, tests, prompts, or the AI-use record.
- Tokens and emails are excluded from logs. Logs refer to learners by `learnerId`.
- Authorization is enforced in the API layer. The **Service** layer trusts the `learnerId` it receives, so the services must not be exposed through any other entry point without the same checks.

---

## 9. Concurrency and persistence

Race to prevent: two requests read "one seat left" and both enroll, or two drops promote the same learner twice.

1. **Per-offering in-process lock.** `OfferingLockProvider` keeps a `SemaphoreSlim(1,1)` per offering id, and enroll and drop hold it from first read to commit. Requests are serialized per offering, while different offerings run in parallel. This is the primary guard, and it works on the InMemory provider, which has no transactions. A separate lock serializes learner creation, which protects email uniqueness on InMemory.
2. **Optimistic concurrency token.** `Offering.Version` is configured as an EF Core concurrency token and incremented by every enroll or drop. If two app instances share SQL Server, the in-process lock no longer covers both. The second writer's save then fails. Infrastructure catches EF's `DbUpdateConcurrencyException` and rethrows it as Core's `ConcurrencyConflictException`, so the Service layer never sees an EF type. `RegistrationService` retries the whole operation a bounded number of times (3) and returns `409 CONCURRENCY_CONFLICT` if it still fails. The token is application-managed rather than a SQL `rowversion`, so it behaves the same on both providers.
3. **Database constraints (SQL Server only).** The filtered unique index on active registrations, the unique email index, and the capacity `CHECK` are a last line of defence if the application has a bug.

**Concurrency test.** One offering with 10 seats receives 50 parallel enroll requests from distinct eligible learners. The test asserts exactly 10 `Enrolled`, 40 `Waitlisted` with distinct, gap-free FIFO positions, and that I1–I5 hold. A second test runs parallel drops and enrolls and checks the invariants afterwards. A focused test of the `Version` token uses two independent unit-of-work instances (two `DbContext`s underneath) to prove that a stale write is rejected with `ConcurrencyConflictException`.

---

## 10. Testing strategy

> The detailed test documentation is in `Docs/Testing/`: [Test_Strategy.md](../Testing/Test_Strategy.md) (levels, techniques, oracles, entry and exit criteria), [Test_Cases.md](../Testing/Test_Cases.md) (71 cases and 59 scenarios), and [Traceability_Matrix.md](../Testing/Traceability_Matrix.md) (requirements → design → stories → tests). This section is the summary.

| Acceptance criterion or concern | Tests |
|---|---|
| AC1: enroll with capacity and prerequisites met | Enroll succeeds; status `Enrolled`; seat count decreases |
| AC2: waitlist when full; duplicates create nothing | Full offering → `Waitlisted` with position. Repeat request → 409, row count unchanged (both while enrolled and while waitlisted) |
| AC3: drop promotes earliest eligible | Three waitlisted learners; drop → the first is promoted and the others shift up one position |
| AC4: ineligible not enrolled or promoted; policy consistent | Ineligible request → 422 and not waitlisted. Waitlisted learner's prerequisite revoked → skipped and `RemovedIneligible`, next promoted. Several consecutive ineligible learners at the head. Ineligible learner with an empty queue behind → seat stays open |
| AC5: invalid requests and duplicate drops are safe | Unknown offering or learner, malformed body, drop when not registered, second drop → error code returned and state snapshot unchanged |
| AC6: concurrency | The parallel tests in §9 |
| Learner email | Duplicate email (including different case) → 409. Invalid email format → 400. Lookup by email is case-insensitive |
| Authentication | No token, unknown token, malformed header → 401 with `WWW-Authenticate`. The dev scheme is not registered when the host environment is Production |
| Authorization | Learner enrolls or drops self → allowed. Learner targets another learnerId → 403 and state unchanged. Learner calls Admin endpoints → 403. Admin acts for any learner → allowed. Learner token with no learner record → 403 on enroll, 404 on `/learners/me` |

Test layers:
- **Service tests** call `RegistrationService` against an isolated InMemory database, with no authentication involved.
- **API tests** use `WebApplicationFactory` with the `DevBearerToken` scheme and fixed test tokens. They check status codes, ProblemDetails `code` values, and response shapes against the contract.
- **BDD acceptance tests** express each acceptance criterion as Gherkin scenarios and run them end to end through the HTTP API (§10.1).
- An optional **SQL Server and JWT integration run** is a follow-up item, not part of the default `dotnet test`. It would use LocalDB or a container, and locally signed test JWTs.

### 10.1 BDD acceptance tests (Gherkin)

The acceptance criteria are written as executable Gherkin specifications in [tests/CourseRegistration.AcceptanceTests/Features](../../Code/tests/CourseRegistration.AcceptanceTests/Features). Product owners and reviewers can read them as plain-language behaviour; the test runner executes them against the API.

**Runner: Reqnroll with xUnit** (D-029). SpecFlow was originally requested, but it reached end of life on 2024-12-31 and is no longer maintained. Reqnroll is its open-source successor: it reads the same Gherkin and keeps SpecFlow-compatible binding attributes (`[Binding]`, `[Given]`, `[When]`, `[Then]`). Moving to or from SpecFlow would change only package references and namespaces, never the feature files.

**Feature files and coverage**

| Feature file | Acceptance criteria and rules | Scenarios | Key behaviours |
|---|---|---|---|
| `Enrollment.feature` | AC1, AC2, A5, A6 | 9 | Enroll with seats free; last seat; registrar on behalf; waitlist when full; FIFO positions; duplicate requests while enrolled or waitlisted (409, state unchanged); re-registration after a drop |
| `Prerequisites.feature` | AC1, AC4, A1, A3 | 6 (2 outlines) | Rejected (422) with missing codes, with seats free or full, and never waitlisted; all-of rule; case-insensitive codes; courses without prerequisites; eligible after the registrar records a completion |
| `DropAndPromotion.feature` | AC3, AC4, A4, A7 | 10 | Drop with an empty waitlist; FIFO promotion; successive drops; registrar drops; **skip-and-remove** of an ineligible head; several skipped in one drop; seat stays open when nobody is eligible; a removed learner is never promoted later; re-request joins the back; leaving the waitlist |
| `InvalidRequests.feature` | AC5, A8 | 9 (2 outlines) | Repeated drop; drop when never registered; repeated drop never promotes twice; unknown offering or learner on enroll and drop; malformed bodies; malformed URL ids. **Every scenario asserts the state is unchanged** |
| `Concurrency.feature` | AC6, I1–I5 | 4 | 50 parallel enrolls for 10 seats; parallel duplicate enrolls from one learner; parallel repeated drops promote exactly once; mixed parallel drops and enrolls keep FIFO and the invariants |
| `Authentication.feature` | §8.2, §8.3 | 5 (1 outline) | Missing, empty, unknown, or wrong-scheme tokens → 401 with a challenge; reads also need a token; development tokens rejected in Production; startup fails in Production if development tokens are configured |
| `Authorization.feature` | §8.4, D-013, D-014 | 9 (2 outlines) | Learner cannot enroll, drop, or view others (403, state unchanged); 403 rather than 404 for unknown ids; own record and registration readable; registrar-only operations; signed-in user with no learner record |
| `LearnerIdentity.feature` | A10, D-011 | 7 (2 outlines) | Email normalization; duplicates rejected regardless of case or surrounding whitespace; invalid emails; case-insensitive lookup; token email matched to the record case-insensitively |

**Tags.**
- Every scenario is tagged with its acceptance criterion (`@AC1` … `@AC6`) or area (`@security`, `@authentication`, `@authorization`, `@learner-identity`, `@concurrency`).
- `@smoke` marks a fast subset.
- `@production` marks scenarios that start the host in the Production environment.
- `@D-0xx` marks scenarios that test a policy going beyond the brief, recorded in the decision log (D-008 leaving the waitlist, D-024 re-registration). If that decision is ever revisited, these are the scenarios to update.
- With the xUnit integration, tags become test traits, so a subset can be run with, for example, `dotnet test --filter Category=AC3`.

**How the steps run**

```mermaid
flowchart LR
    F["Gherkin .feature files"] --> SD["Step definitions<br/>(Catalog, Learner, Registration,<br/>RegistrationOutcome, OfferingState,<br/>Response, Security, Concurrency steps)"]
    SD --> CTX["Scenario context<br/>(name → learnerId / offeringId,<br/>last response, state snapshot)"]
    SD --> HC["One HttpClient per scenario<br/>(each request carries the actor's token)"]
    HC --> WAF["WebApplicationFactory&lt;Program&gt;<br/>Development scheme + unique InMemory DB"]
    WAF --> API["CourseRegistration.Api"]
    H["Hooks: BeforeScenario (new host + DB)<br/>AfterScenario (invariant check I1–I5, I8)"] --> WAF
```

**Step-binding conventions**
- **Actors are named.** `"Ava"` is a learner created in `Background`. The step layer gives each learner a development token mapped to their email, and keeps a separate registrar token with the `Admin` role. Tokens are issued while the scenario runs: a post-configure step adds them to the development scheme's options, and the cached options are evicted, so the real `DevBearerTokenHandler` authenticates them (D-044). `When "Ava" requests …` sends Ava's own token; `When the registrar …` sends the Admin token.
- **Names are mapped to ids.** Offerings (`"CS201-A"`) and learners are referred to by readable names. The scenario context keeps the name-to-id map, so feature files never contain generated ids. The exceptions are deliberate unknown ids such as `99999`.
- **Setup goes through the API.** `Given` steps such as `"Ava" is enrolled in "CS201-A"` call the real endpoints rather than writing to the database directly, and assert that the call succeeded. A scenario therefore never starts from a state the API could not produce.
- **"No change" is checked against a snapshot.** `I record the state of "X"` captures what is stored about the offering: its capacity, queue counter and version, and every registration row with its status, queue number and timestamp. `the state of "X" is unchanged` compares against that snapshot, so any write at all fails the check.
- **Each scenario gets its own host and InMemory database**, so scenarios are independent and can run in any order.
- **An `AfterScenario` hook runs the invariant checker** (§7: I1–I5, I8) on every offering in the scenario, so each scenario also checks the invariants.
- **Concurrency steps** start all requests and release them together from a shared barrier, then await them all. In-process parallel requests exercise the per-offering lock (§9).
- **Production steps** start a separate host in the Production environment. Its JWT settings point to a local test signing key, and SQL Server is replaced by InMemory. This is the same `ProductionHost` the xUnit API tests use.

---

## 11. Trade-offs and alternatives considered

| Decision | Alternative | Why this choice |
|---|---|---|
| Skip **and remove** an ineligible head (A4) | Skip but keep their place | A learner can't block the head indefinitely, FIFO stays easy to reason about, and the history row explains the removal. The cost: a learner who regains eligibility must request again and joins at the back. |
| Reject ineligible learners at request time (A3) | Waitlist them anyway | The brief says *eligible* learners join the waitlist, and rejecting early gives immediate feedback. |
| One `Registration` table with a status column | Separate `Enrollment` and `WaitlistEntry` tables | A single active row makes "only once" a single check and a single index, and keeps the history. |
| Derived counts and positions | Stored counters and positions | Nothing to keep in sync, so no drift. The cost is a count query per request, which is fine at this scale. |
| In-process lock plus optimistic `Version` | `SERIALIZABLE` or `UPDLOCK` transactions | Works identically on InMemory, which has no transactions, and still protects a multi-instance SQL Server deployment. |
| Email as the link between a token and a learner | Provider's immutable subject id (`sub` or `oid`) | Requested, and simple to set up for both schemes. The risk is that an email can change or be reassigned at the provider; see §12. |
| Integer `learnerId` in URLs, email as a unique attribute | Email in URLs | Keeps personal data out of URLs, logs, and caches. |
| Static config tokens in Development | Locally signed JWTs | Simplest possible developer and test experience, and it exercises the same policies. JWT validation itself is covered by the optional integration run. |
| Duplicate enroll → 409 | 200 idempotent replay | 409 with `currentRegistration` makes "nothing new was created" explicit while still returning the state. |
| Repeat drop → 404 `NOT_REGISTERED` | 204 idempotent | The brief asks for a *clear result* on a duplicate drop. 404 with a code says exactly what happened. |

---

## 12. Known limitations and risks (initial)

A fuller list will accompany the implementation.

- **The InMemory provider differs from SQL Server.** It has no constraints, transactions, or unique indexes, so tests on it cannot prove SQL Server behaviour. Mitigations: the rules don't depend on the database, plus the optional SQL Server integration run.
- **The in-process locks cover one instance only.** Multi-instance correctness relies on the `Version` token and retries, which under heavy contention could return `409 CONCURRENCY_CONFLICT`. On SQL Server, email uniqueness relies on the unique index.
- **Linking identities by email depends on the provider** issuing a verified, stable email claim. If an email is reassigned at the provider, the new owner would gain the old learner's access. A follow-up would store the provider's immutable subject id alongside the email.
- **Static development tokens never expire and are shared in configuration.** This is acceptable only because they are fenced to Development (§8.2).
- **There is no token revocation or rate limiting** in this slice.
- **Capacity and prerequisites cannot change** after creation. Allowing that later would need promotion on capacity increase and a policy for already-enrolled learners.
- **Eligibility is checked lazily** for waitlisted learners: a revoked prerequisite is detected only when that learner reaches the head of the queue.
- **There is no pagination** on list endpoints.
- **Promotion loads the entire waitlist** of an offering into memory (D-033). This is fine for expected sizes. A very long waitlist would need the service to pass candidates to `WaitlistPromotion` in FIFO batches.

---

## 13. Points to verify during implementation

- That the EF Core InMemory provider enforces a `[ConcurrencyCheck]` token on `SaveChanges` in the targeted EF version. If not, Development relies on the in-process lock alone; that is acceptable for a single instance and must be documented.
- That the filtered unique index, the unique email index, and the `CHECK` constraint are generated correctly in the SQL Server migration.
- That the Production JWT claim mapping yields `email` and `role` claims, with `MapInboundClaims` set appropriately, for the chosen provider.
- That the code-first OpenAPI document generated at runtime matches [openapi.yaml](openapi.yaml), including the security scheme. That file is the source of truth.
- That Reqnroll's xUnit integration (D-029) supports .NET 10 and the xUnit version in use, and that its tags map to xUnit traits for `--filter`.
- That unknown JSON properties are rejected (`JsonUnmappedMemberHandling.Disallow`), as the contract's `additionalProperties: false` and `InvalidRequests.feature` require.

**Outcomes (2026-12-05, implementation):**

| Point | Outcome |
|---|---|
| InMemory concurrency token | Enforced, but InMemory is not transactional. See D-042 and [LIMITATIONS.md](../../Code/LIMITATIONS.md). |
| Migration constraints and indexes | Present in the generated script (`Docs/Testing/Evidence/InitialCreate.sql`). Not yet applied to a live SQL Server. |
| JWT claim mapping | `MapInboundClaims = false`; `email` (falling back to `preferred_username`) and `roles` are verified by tests with locally signed tokens (D-040). |
| Runtime OpenAPI document matches the contract | Checked automatically by API-10. |
| Reqnroll on .NET 10 | Verified: Reqnroll.xUnit 3.3.4 runs on .NET 10 with xUnit 2.9.3, and tags map to the `Category` trait. 90 of 90 scenario runs pass. |
| Unknown JSON properties rejected | Yes, covered by an API test. |
