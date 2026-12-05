# Implementation Plan

This plan sets out how to build the design in [DESIGN.md](../Design/DESIGN.md), and in what order. The features and user stories are in [Feature_and_UserStories.md](Feature_and_UserStories.md). All design decisions are accepted in [DECISION_LOG.md](<../Decision Log/DECISION_LOG.md>).

---

## 1. Approach

1. **Business rules first.** The enroll, waitlist, drop and promotion rules, with their concurrency guard, are what the brief grades most heavily. They are built and tested in `CourseRegistration.Service`, on top of the entities and abstractions in `CourseRegistration.Core` and the EF implementations in `CourseRegistration.Infrastructure`, before any HTTP or authentication work. This proves them without the web layer.
2. **Outside-in after that.** The catalog, learners and registration endpoints come next, then security, then the Reqnroll steps that make the 59 Gherkin scenarios executable.
3. **Each milestone ends green.** Every milestone finishes with `dotnet build` and `dotnet test` passing, and an entry in [AI-Usage.md](../AI-Usage.md) recording the prompts and verification for that milestone.
4. **Scope is fixed.** There are no new endpoints or features beyond the accepted design. Any new decision goes into the decision log before it is coded.

---

## 2. Milestones

| # | Milestone | Features and stories | Est. (h) | Exit criteria |
|---|---|---|---|---|
| M1 | **Foundation** | F0: US-0.1 to US-0.6 | 1.75 | Solution builds with the Api → Service → Core ← Infrastructure references; the API starts in Development with seed data; Swagger UI loads; the reference-rule test passes |
| M2 | **Registration business rules (Service)** | F4: US-4.1 to US-4.4 · F5: US-5.1 to US-5.4 · F7: US-7.1, US-7.3 | 3.25 | Pure Core domain tests (`PrerequisitePolicy`, `WaitlistPromotion`, `Registration` transitions) and Service-level xUnit tests for AC1–AC5 pass on InMemory; the invariant checker runs after each test; a service-level parallel enroll test passes |
| M3 | **API surface** | F1: US-1.1 to US-1.3 · F2: US-2.1 to US-2.4 · F6: US-6.1 to US-6.3 · registration controllers | 2.25 | All 16 operations respond as defined in `openapi.yaml`; ProblemDetails `code` values verified by `WebApplicationFactory` tests |
| M4 | **Security** | F3: US-3.1 to US-3.5 | 1.5 | Development tokens work; 401 and 403 rules enforced; the Production host rejects development tokens and refuses to start if they are configured |
| M5 | **Acceptance automation** | F8: US-8.1 to US-8.4 · F7: US-7.2 | 2.5 | All 59 Gherkin scenarios pass; `Concurrency.feature` passes 10 runs in a row; the `Version`-token test passes, or its InMemory limitation is documented |
| M6 | **Production persistence** | F9: US-9.1, US-9.2 (US-9.3 optional) | 0.75 (+0.25) | Migration generated; constraints verified in the generated SQL |
| M7 | **Documentation and submission** | F10: US-10.1 to US-10.3 | 0.75 | README, LIMITATIONS and the AI-use record complete; a fresh clone builds and tests with the documented commands |
| | **Total** | 42 stories | **12.75 (+0.25)** | |

```mermaid
flowchart LR
    M1["M1 Foundation"] --> M2["M2 Core rules"]
    M2 --> M3["M3 API surface"]
    M3 --> M4["M4 Security"]
    M4 --> M5["M5 Acceptance automation"]
    M3 --> M6["M6 Production persistence"]
    M5 --> M7["M7 Docs & submission"]
    M6 --> M7
```

M6 depends only on the EF model, which is settled after M3, so it can be built alongside M4 and M5.

---

## 3. Timebox and cut line

The brief suggests **7–8 hours**. The full accepted scope is estimated at **about 12.75 hours**, because the catalog, learner identity, authentication, SQL Server and BDD automation were all added at the product owner's request. If the timebox is binding, build in this order and stop at the cut line:

| Order | Work | Why |
|---|---|---|
| 1 | M1, M2 | Covers AC1–AC6 at service level. This is the brief's core. |
| 2 | M3 (registration endpoints, F6, and the minimum of F1 and F2 needed to set up data) | Makes the slice runnable through the API |
| 3 | M5 (US-8.1, US-8.2, US-8.4: the core feature files) | Executable acceptance criteria |
| 4 | M7 | Required deliverables |
| — | **Cut line (about 9 h)** | |
| 5 | M4 (security) and US-8.3 | Product-owner addition |
| 6 | M6 (SQL Server migration and constraints) | Product-owner addition |

**Recommendation:** build the full scope only if the timebox is flexible. Otherwise follow the order above, and list anything left undone in `LIMITATIONS.md`. The Service layer and repository abstractions (D-032) add about 0.5 h, and the Onion domain services (D-033) about 0.25 h, so even the cut line is about 9 h. To get to about 8.5 h, drop US-8.4 (the Reqnroll concurrency steps): the service-level parallel test in M2 still covers AC6.

---

## 4. Definition of Done (each story)

- [ ] The code matches the accepted design and contract. Any deviation is logged in DECISION_LOG.md first.
- [ ] xUnit tests cover the story's acceptance conditions, including failure paths and the "state unchanged" checks.
- [ ] The story's Gherkin scenarios pass, once M5 is in place.
- [ ] The invariant checker passes after every test that writes data.
- [ ] `dotnet build` produces no warnings, and `dotnet test` passes.
- [ ] Any AI-generated code was read and understood before acceptance, and recorded in AI-Usage.md as accepted, edited or rejected, with how it was verified.
- [ ] No secrets, real personal data or tokens appear in code, logs or prompts.

---

## 5. Target repository layout

```text
Assignment/
├── Docs/
│   ├── Requirement Specification/  Course-Registration-AI-Assisted-Assessment.pdf
│   ├── Design/                     DESIGN.md · openapi.yaml
│   ├── Decision Log/               DECISION_LOG.md
│   ├── Implementation Plan/        Implementation_Plan.md · Feature_and_UserStories.md
│   ├── Testing/                    test evidence, such as dotnet test output (M5, M7)
│   └── AI-Usage.md
└── Code/
    ├── CourseRegistration.sln
    ├── README.md                   (M7)
    ├── LIMITATIONS.md              (M7)
    ├── src/
    │   ├── CourseRegistration.Api/             controllers, contracts, auth, ProblemDetails mapping, seeding
    │   ├── CourseRegistration.Service/         application services (orchestration), locks, retries
    │   ├── CourseRegistration.Core/            entities with transitions, domain services (PrerequisitePolicy, WaitlistPromotion), Result/ErrorCode, repository + unit-of-work interfaces
    │   └── CourseRegistration.Infrastructure/  DbContext, configurations, EF repositories, provider selection, migrations
    └── tests/
        ├── CourseRegistration.Tests/           Core/, Service/, Api/, Support/ (InvariantChecker)
        └── CourseRegistration.AcceptanceTests/ Features/ (existing), StepDefinitions/, Hooks/, Support/
```

The full folder tree inside each project is in [DESIGN.md §3.4](../Design/DESIGN.md). Dependency direction (Onion, D-033): **Api → Service → Core ← Infrastructure**. The Api references Infrastructure only to register it.

Documentation stays under `Docs/`, and the buildable solution under `Code/`. This matches the current folder structure.

---

## 6. Risks and mitigations

| Risk | Impact | Mitigation | When |
|---|---|---|---|
| EF Core InMemory may not enforce the `Version` concurrency token | The multi-instance protection can't be shown in Development | Check this first in M5 (US-7.2). If unsupported, rely on the lock in Development, test the token against SQL Server (US-9.3), and document it | M5 |
| Reqnroll and xUnit compatibility on .NET 10 | Acceptance tests won't run | Spike the Reqnroll setup at the start of M5, and pin package versions | M5 |
| Flaky concurrency tests | False failures, lost trust in the suite | Barrier-based start; assert counts and invariants, not timing; 10-run check | M5 |
| A Production-mode host in tests needs JWT settings | `@production` scenarios fail to start | A test signing key and authority override in the test host; these scenarios touch no database | M4/M5 |
| The scope exceeds the suggested timebox | Incomplete submission | The cut line in §3; record any deferred stories in LIMITATIONS.md | Throughout |
| Production identity provider unconfirmed (open item) | Claim mapping may differ | Claim names are configurable; Entra ID is used as the example | M4 |

---

## 7. Commands (to be confirmed in the README)

```bash
dotnet build
dotnet test                                    # all tests
dotnet test --filter Category=smoke            # Reqnroll smoke subset
dotnet test --filter Category=AC3              # one acceptance criterion
dotnet run --project src/CourseRegistration.Api   # Development: InMemory + development tokens + Swagger UI
```
