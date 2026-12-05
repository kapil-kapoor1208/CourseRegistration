# AI Prompt and Use Record

This record lists the prompts given to the AI assistant, what it produced, what the candidate accepted, edited, or rejected, and how the results were verified. It meets acceptance criterion 7 and the "AI prompt and use record" deliverable of the assessment.

| | |
|---|---|
| AI tool | Claude Code (VS Code extension), model Claude Opus 5.5 |
| Period covered | 2026-12-05: requirement analysis, design, and implementation |
| Phase status | Design and implementation complete (F0–F10), including the Reqnroll step definitions (F8), which were added at the candidate's later request (P-23). |
| Related records | [DECISION_LOG.md](<Decision Log/DECISION_LOG.md>) records every decision and assumption, with origin (User, AI → User, or AI) and status |

---

## 1. How AI was used

| Engineering activity | AI role | Candidate role |
|---|---|---|
| Requirement analysis | Read the brief, inspected the workspace, identified ambiguities, and proposed default policies and open questions | Answered the questions and chose the stack, the interface, and the waitlist policy |
| Architecture and design specification | Drafted [DESIGN.md](Design/DESIGN.md): component, data-model, state, and sequence diagrams; algorithms; invariants; concurrency approach; trade-offs | Set the scope and stack; directed changes for the catalog, persistence, email identity, and authentication; reviewed and accepted every decision |
| API contract | Drafted [openapi.yaml](Design/openapi.yaml) (OpenAPI 3.0.3) | Directed the endpoint scope; reviewed the result |
| Decision tracking | Created and maintained [DECISION_LOG.md](<Decision Log/DECISION_LOG.md>), recording which side originated each decision | Accepted, clarified, or overrode each entry |
| Acceptance test design | Wrote 8 Gherkin feature files (59 scenarios) mapped to AC1–AC6 and the security rules, and documented them in DESIGN.md §10.1 | Requested BDD coverage and chose the runner after the AI flagged SpecFlow's end of life |
| Implementation | Wrote the .NET 10 solution (4 source projects, 164 xUnit tests, Reqnroll step definitions for 59 scenarios), the SQL Server migration, README.md and LIMITATIONS.md; ran the app and the checks listed in §6 | Set the scope and order (BDD steps deferred, then requested) and the quality bar; the code review is still to come |

---

## 2. Prompt log

Prompts are quoted **verbatim**, including original spelling. The attached requirement PDF is referenced, not reproduced. No credentials, secrets, or personal data were included in any prompt.

### P-01: Requirement analysis
> Analyse the attached requirement and ask any open questions if you have
>
> *(attachment: Course-Registration-AI-Assisted-Assessment.pdf)*

- **AI response (summary):**
  - Found that `Code/` was empty, so no starter project existed, and that the rubric file referenced by the brief was missing.
  - Summarised the scope, the invariants, and the deliverables.
  - Proposed defaults:
    - the "all prerequisites" rule
    - rejecting ineligible learners at request time
    - "skip and remove" for an ineligible learner at the head of the waitlist
    - a per-offering lock
    - duplicate handling
    - leaving the waitlist through the drop endpoint
  - Asked four questions: stack, interface, ineligible-head policy, and rubric availability.
- **Candidate answers:** C# .NET with xUnit; service with a minimal REST API; **skip and remove**; no rubric, so proceed.
- **Outcome:**
  - The AI's recommendation for the ineligible-head policy was **accepted**.
  - Its interface recommendation (a service with a small CLI) was **rejected** in favour of a REST API.
  - Its stack question was answered with a choice the AI had listed (C# .NET).
- **Informed:** D-001 to D-004, D-009.

### P-02: Design spec and Swagger (first version, interrupted)
> For #1 - Include api for course catalog, For 2 - Yes, Update the list of endpoints needed for this specification and create the design spec with high level component diagram, and swagger definition for APIs, Tech stack will .Net Web API, with EF core and SQLlite, don't implement or write any code yet.

- **AI response:** Began by pointing out that the brief excludes a course catalog and a new database unless required. The candidate interrupted before any file was written ("wait").
- **Outcome:** Superseded by P-03. SQLite is recorded as D-005 (Superseded).

### P-03: Design spec and Swagger
> For #1 - Include api for course catalog, For 2 - Yes, Update the list of endpoints needed for this specification and create the design spec with high level component diagram, and swagger definition for APIs, Tech stack will .Net Web API, with EF core (in memory database) for dev configuration and SQL for Prod , don't implement or write any code yet.

- **AI response (summary):**
  - Wrote `DESIGN.md`. It includes a component diagram, a data model, the registration lifecycle, enroll and drop algorithms, invariants I1–I7, a concurrency plan, a testing plan, and trade-offs.
  - Wrote `openapi.yaml` with 14 operations.
  - Recorded the catalog as a deliberate deviation from the brief.
  - Flagged that the EF Core InMemory provider has no transactions or constraints, and designed the concurrency approach around that: an in-process lock plus an application-managed `Version` token.
- **Outcome:**
  - The catalog API and the InMemory/SQL Server split are candidate directives, **accepted**.
  - The AI's earlier suggestion to seed one offering from configuration was **rejected**: the candidate wanted a catalog API.
  - The AI's design details were reviewed later through the decision log; see P-07 to P-12.
- **Informed:** DESIGN.md, openapi.yaml; D-006, D-007, D-008, D-010, D-017 to D-021.

### P-04: Learner email, authentication, and authorization
> Add emailid attribute for learner to uniquely identify the learner, Include authorization and authentication, keep simple bearer token authetication for development enviornment and seperate for production, update the design sepc and open api documentation to reflect

*(An earlier, shorter form of this prompt was interrupted before any work was done.)*

- **AI response (summary):**
  - Added a unique, normalized, unchangeable learner email.
  - Development authentication uses static configuration tokens, fenced to the Development environment, and startup fails in Production if they are present.
  - Production authentication validates JWT bearer tokens from an OIDC provider.
  - Roles are `Admin` and `Learner`, with `AdminOnly` and `SelfOrAdmin` policies.
  - Ownership is checked before existence, so 403 responses do not reveal which learner ids exist.
  - Added `GET /learners/me` and lookup by email.
  - Updated both documents.
  - Flagged as a risk that linking accounts by email lets a reassigned email inherit access.
- **Outcome:**
  - The two-scheme approach is a candidate directive, **accepted**.
  - The AI-proposed roles, policies, and Admin-only learner management were **accepted** later (P-07).
- **Informed:** DESIGN.md §8; openapi.yaml security scheme; D-011 to D-014, D-022, D-023.

### P-05: Decision log
> Create a DECISION_LOG.md to capture the design decision and assumption taken, don't update or remove anything from the Design.md

- **AI response:** Created `DECISION_LOG.md` with 27 decisions and 15 assumptions. Each has an *origin* (User, AI → User, or AI), so it is clear which ideas came from the AI. `DESIGN.md` was left untouched, as instructed.
- **Outcome:** Accepted.
- **Informed:** DECISION_LOG.md.

### P-06: BDD acceptance tests
> Add the specflow tests covering the acceptance criteria mentioned in the specification, with feature files in gherkin format include this in design

- **AI response (summary):**
  - Wrote 8 `.feature` files covering AC1–AC6, authentication, authorization, and learner identity.
  - Every scenario that sends an invalid request asserts that the offering state is unchanged.
  - Documented step conventions, tags, and execution in DESIGN.md §10.1.
  - Flagged that **SpecFlow reached end of life on 2024-12-31** and recommended Reqnroll, its successor, as D-029.
  - While writing the tests, found an unstated API behaviour: is a malformed URL id a 400 or a routing 404? It proposed 400 (D-031) and added 400 responses to six operations in `openapi.yaml`.
  - Wrote no step definitions or code, consistent with the earlier "no code yet" instruction.
- **Outcome:**
  - The feature files were **accepted**.
  - The runner recommendation was **accepted** (P-09).
  - The 400-for-malformed-ids proposal was **accepted** (P-12).
- **Informed:** `tests/CourseRegistration.AcceptanceTests/Features/*.feature`; DESIGN.md §3.2, §5, §10.1, §13; D-028 to D-031.

### P-07 to P-13: Decision and assumption review
| # | Prompt (verbatim) | Outcome |
|---|---|---|
| P-07 | `D13,D14,D-15, D-16 accepted, update the relevant documentation` | D-013 to D-016 and AS-01 to AS-03 accepted. The AI judged that DESIGN.md needed no change, because it already described these decisions. |
| P-08 | `D-26, D-28 accepted` | D-026 accepted. D-028 was already accepted, so the AI asked whether D-029 was meant rather than assuming. |
| P-09 | `D-29 accepted` | Reqnroll adopted. DESIGN.md header, §10.1, and §13 updated. |
| P-10 | `D-17 to D-25 Accepted` | Accepted, together with linked assumptions AS-05, AS-07, AS-08, and AS-14. The AI also corrected its own wording error in DESIGN.md §10.1 (see §4). |
| P-11 | `D-27, D-30, D-31 accepted` | All decisions D-001 to D-031 accepted (D-005 superseded). |
| P-12 | `AS-09, AS-10, AS-12, AS-13 means Microsoft SQL Server, AS-15 accepted` | All assumptions accepted. **AS-13 edited by the candidate:** the AI's wording "SQL Server or Azure SQL" was narrowed to **Microsoft SQL Server** in AS-13, D-006, and DESIGN.md A13. |
| P-13 | `create AI-Usage.md` | This document. Before writing it, the AI re-ran its checks and corrected a wrong scenario count (see §4). |

### P-14: Implementation plan, features and user stories
> Create an Implementation plan, Identify high level features and respective user stories to implement, create Feature_and_UserStories.md under the implementation plan folder

- **AI response (summary):**
  - Created [Feature_and_UserStories.md](<Implementation Plan/Feature_and_UserStories.md>): 11 features (F0–F10) and 41 user stories, each with priority, size, references and acceptance conditions, plus a traceability table from AC1–AC7 to the stories and feature files.
  - Created [Implementation_Plan.md](<Implementation Plan/Implementation_Plan.md>): 7 milestones with core rules first, exit criteria, a definition of done, the target layout, risks, and commands.
  - Flagged that the accepted scope is about **12 hours**, against the brief's suggested **7–8 hours**, and proposed a cut line.
- **Self-checks:**
  - Re-added the hours. M2 was mis-summed as 2.75 h (it should be 3.0 h) and was corrected before hand-over. Totals: 41 stories, 12.25 h by feature, which equals 12.0 h + 0.25 h optional by milestone.
  - The candidate had reorganised the documents into `Docs/` during this step, and the AI first wrote the plan to the old `Code/docs/` path. The AI then moved the files into `Docs/Implementation Plan/`, removed the stray folder, and fixed the 8 relative links that the move had broken in DESIGN.md, DECISION_LOG.md and this record. A link check afterwards found 0 broken links.
- **Outcome:** Awaiting the candidate's review. In particular, whether to build the full scope or stop at the cut line.

### P-15: Split Core and add a Service layer
> Split the  CourseRegistration.Core/          to have common  entities and generic stuff and have  CourseRegistration.Service layer between the API controller the Infrastructure, show the folder structure before confirming and update documentation

- **AI response (summary):**
  - Showed the proposed folder structure, with a sub-folder layout for each project and the dependency rules, **before** changing any documents, as instructed.
  - Asked two questions:
    - Should Service use interfaces defined in Core, or call Infrastructure and the `DbContext` directly? The AI recommended interfaces.
    - Is the structure acceptable?
- **Candidate answers:** interfaces in Core; structure approved.
- **Changes made:**
  - **DESIGN.md:**
    - Component diagram redrawn with separate Service, Core and Infrastructure layers.
    - Projects table rewritten.
    - New §3.2.1 (dependency rules and diagram) and §3.4 (full folder structure).
    - §6, §6.3, §8.5 and §9 now refer to `IUnitOfWork`, the Service layer, and `ConcurrencyConflictException`.
  - **Plan files:** new story **US-0.6** for the persistence abstractions and EF implementations; US-0.1 to US-0.3 and US-7.1 to US-7.2 updated; M1 grows to 1.75 h; total now 42 stories and 12.5 h + 0.25 h. The plan states that the cut line is now about 8.75 h, and how to bring it back to about 8 h.
  - **DECISION_LOG.md:** D-032 added.
- **Self-checks:**
  - Mermaid syntax corrected in two places: the dotted-edge label form, and `<T>` escaped as `#lt;T#gt;`. The diagrams were not rendered.
  - Story and milestone hours re-added by script: 42 stories, 12.75 h by story, which equals 12.5 h + 0.25 h optional by milestone.
  - Searched the documents for stale descriptions of Core as holding the services.
- **Outcome:** Structure and abstraction style **accepted** by the candidate (D-032).

### P-16: Onion architecture review
> Does the solution structure align with Onion architecture

- **AI response (summary):**
  - Mapped each project to an Onion ring and checked the structure against seven principles.
  - **Aligned:** dependencies point inward; Core has no framework dependencies; the repository interfaces are defined inward and implemented by Infrastructure; EF exceptions don't leak inward; wiring happens at the edge.
  - **Gap:** the business rules sat in the Service (application) ring and the entities held only data, an "anemic domain".
  - Offered Option A (keep the structure and document the departure) and Option B (move the pure rules into Core, about +0.25 h). The AI recommended B and changed no documents before the candidate decided.
- **Outcome:** Analysis only; the decision followed in P-17.

### P-17: Apply Option B
> Go with Option B

- **Changes made:**
  - **DESIGN.md:**
    - Component diagram updated.
    - Projects table rewritten: Core is now the domain model plus domain services; Service is orchestration only.
    - New **§3.2.2** maps the solution to the Onion rings.
    - §3.4 tree now includes `Core/DomainServices` and pure `Tests/Core` suites.
    - §6 pseudo-code rewritten so Core decides and Service orchestrates; the `WaitlistPromotion.Plan` algorithm is added.
    - §6.3 sequence diagram updated; a new §12 limitation added.
  - **Plan files:** US-4.4, US-5.2 and US-5.3 updated (US-5.3 grows from 0.5 h to 0.75 h); M2 is now 3.25 h; the total is now 12.75 h + 0.25 h; the cut line is about 9 h.
  - **DECISION_LOG.md:** D-033 added, and D-032 annotated as amended.
- **Self-checks:**
  - **AI error caught:** the first draft justified loading the whole waitlist with "at capacity ≤ 1000 this is cheap". That reasoning is wrong, because waitlist length is not bounded by capacity. Corrected before hand-over, and recorded as a limitation in DESIGN §12.
  - One plan edit initially failed to apply, because the text to match was wrong. The edit was re-applied after reading the actual line.
  - Totals re-added by script: 42 stories, 13.0 h by story, which equals 12.75 h + 0.25 h optional by milestone.
- **Outcome:** **Accepted** (D-033).

### P-18: Testing strategy, traceability matrix, and test cases
> Create testing strategy, tracebility matrix and test cases under the testing folder

- **AI response (summary):** created three documents in `Docs/Testing/`.
  - **[Test_Strategy.md](Testing/Test_Strategy.md):**
    - Risk-based focus.
    - Test levels mapped to the Onion rings (architecture, pure Core, Service, Infrastructure, API, acceptance).
    - Design techniques, with decision tables for enroll and for drop and promotion.
    - Test oracles: the invariant checker, state snapshots, and the contract.
    - Approach to concurrency, security, and the contract, plus a **fault-injection check** to prove the tests catch real bugs.
    - Environments, entry and exit criteria with coverage targets, commands, and risks.
  - **[Test_Cases.md](Testing/Test_Cases.md):** 71 designed cases (ARCH 1, UT 23, SVC 25, INF 5, API 13, SUP 1, NF 3), plus IDs assigned to all 59 Gherkin scenarios.
  - **[Traceability_Matrix.md](Testing/Traceability_Matrix.md):** forward links (22 requirements → design → decisions → stories → tests at each level); the AC6 topic checklist; invariants → tests; story coverage; backward links; and known gaps.
- **Self-checks (scripted):**
  - Every test ID referenced in the matrix and strategy is defined: 130 of 130.
  - Every test is traced to at least one requirement.
  - All 42 stories appear in the coverage table (41 tested; US-10.2 is checked by document review).
  - All links resolve.
  - **AI error caught:** the first draft said "about 95" acceptance executions. A script counted 50 plain scenarios plus 40 outline example rows, giving **90**. Corrected.
  - The strategy first counted the optional SQL Server run twice. Corrected.
- **Outcome:** Awaiting the candidate's review. The new test policies are proposed as **D-034**.

### P-19: Implementation
> Implement the code based on the Design, implementation plan and Feature & User Stories document, Don't implement the BDD tests for now. Follow the .net best practices during implementation and add comments and code documentation. Include swagger documentation for API endpoints, ask for confirmation if any queries.

- **AI response (summary):** built the solution in `Code/`, following DESIGN.md and the user stories.
  - **Build settings:**
    - .NET 10 SDK pinned in `global.json`.
    - Central package management.
    - Nullable reference types on; warnings are errors.
    - Analyzers at `latest-recommended`, with code style enforced in the build.
    - XML documentation on all source projects.
  - **Core:** entities with lifecycle transitions, `PrerequisitePolicy`, `WaitlistPromotion`, `Result`/`Error`, and the repository interfaces.
  - **Service:** use cases that lock, load, apply Core rules, save once, and retry.
  - **Infrastructure:** EF Core configurations, repositories, and the SQL Server migration.
  - **Api:** controllers, ProblemDetails, development-token and JWT authentication, policies, and Swagger with XML comments, the security scheme and `x-access`.
  - **Tests:** 164 xUnit tests at the architecture, Core, Service, Infrastructure, API and contract levels.
  - **Documents:** README.md and LIMITATIONS.md.
- **Queries:** the AI found no point that needed the candidate's decision before coding; design gaps found while coding were decided by the AI and logged for review as **D-035 to D-043**.
- **Verification:** see §6. Highlights:
  - A live curl walkthrough.
  - A runtime Swagger document checked automatically against `openapi.yaml`.
  - 10 consecutive concurrency runs.
  - Coverage measured.
  - A fault-injection check in which 6 of 6 real mutants are detected.
- **AI errors caught along the way:** see §4. Two of them would have produced misleading evidence if they had gone unnoticed.
- **Outcome:** Awaiting the candidate's code review.

### P-20: More Development seed data
> Add this seed data in addition to the existing one
> Courses: CS401, which requires CS101. Offering 2: CS401, term 2027-Spring, capacity 2. Learner 3: learner.c@example.test, who has completed CS101. Learner 4: learner.d@example.test, who has completed CS101.
> Also create dev tokens for learner3 and learner4
> Update documentation

- **AI response:**
  - Extended `DevelopmentDataSeeder` and added `dev-learner-c-token` and `dev-learner-d-token` to `appsettings.Development.json`.
  - The prompt gave no title for CS401, so the AI chose **"Advanced Algorithms"**.
  - Updated README.md (tokens, seeded data, walkthrough), DESIGN.md §3 and §8.2, the `openapi.yaml` security description, and US-0.2.
- **Issue found:** the README walkthrough created `learner.c@example.test` through the API. With C now seeded, that step would fail with `409 LEARNER_EMAIL_EXISTS`. The walkthrough was rewritten to use the seeded learners C and D, and to enroll B in offering 2 once the registrar records CS101.
- **Verification:**
  - The build has 0 warnings.
  - 164 of 164 tests pass.
  - The new walkthrough was run against the live app and every step returned the documented status.
  - The app log contains no tokens or emails.

### P-21: Authentication section and missed references
> I don't see Authentication in Development section is update in read me, update the same with new seed information and related docs if missed anywhere

- **AI response:**
  - **README.md:** the token table already listed the new tokens, but it didn't say which seeded learner each token signs in as. The "Authentication in Development" table now gives each token's learner id and seeded completed courses. It also notes that the registrar has no learner record, and that a Learner token may act only on its own id.
  - **Missed reference found:** the runtime Swagger description in `SwaggerSetup.cs` still named only `dev-admin-token` and `dev-learner-a-token`. It now lists all five tokens, matching `openapi.yaml`.
  - **DESIGN.md §8.2:** now maps tokens to learner ids.
  - **Searched with no change needed:** the test documents use their own fixture names (Ava, Ben, `CS201-A`), not the Development seed data.
- **Verification:** the build has 0 warnings, all 164 tests pass, and the live app was checked: `/me` for C and D, 404 for the registrar, and the Swagger description.

### P-22: Root README
> Update the root level Readme file with the information about code and docs folder. Include all the information in code/Readme.md into the parent level readme also. Confirm before updating

- **AI response:**
  - Found that the root `README.md` was empty.
  - Proposed its structure and asked what should happen to `Code/README.md`. **The candidate chose to keep two full copies.**
  - Wrote the root README:
    - an overview and status;
    - a repository tree;
    - tables describing the `Code/` and `Docs/` folders;
    - a suggested reading order for reviewers;
    - all the content of `Code/README.md`, with links re-rooted and commands starting with `cd Code`.
  - Added a note to both READMEs saying they must be kept in sync.
- **Verification:** a script checked that every relative link in both READMEs points to an existing file or folder.

### P-23: BDD step definitions
> Now implement the BDD step definitions

- **AI response:**
  - Added Reqnroll.xUnit 3.3.4, which targets xUnit v2 and matches the pinned xUnit 2.9.3.
  - Wrote the step definitions without changing any feature file: 8 step classes, a scenario context, and hooks.
  - Linked the xUnit project's `ApiFactory`, `ProductionHost` and `InvariantChecker` into the new project as source files, so both suites share one host and one oracle.
  - Recorded the design choices as **D-044**.
- **Deviations from DESIGN §10.1, now documented there:**
  - one HTTP client per scenario instead of one per actor;
  - a stricter snapshot taken from the stored rows;
  - learner tokens issued at run time;
  - the Production scenarios use InMemory.
- **Verification:**
  - **90 of 90** scenario runs pass on the first execution. The AI did not take this at face value, because a run with nothing skipped can also mean the steps check nothing. Instead:
    - **Tag filters:** every tag selects the expected subset, and the counts add up.
    - **Invariant hook:** a deliberate violation made all 7 smoke scenarios fail, then the hook was restored.
    - **Fault injection:** each of 7 real bugs makes named scenarios fail (`fault-injection-acceptance.txt`). One is new: an ownership check that accepts any learner, which only HTTP-level tests can see. M4 survives again as the known equivalent mutant.
    - **Concurrency:** both suites' concurrency tests passed 10 consecutive runs.
    - **Full run:** 164 xUnit tests and 90 scenario runs pass, with 0 build warnings.
- **Outcome:** Awaiting the candidate's review, including D-044.

### P-24: Acceptance of the implementation-time decisions
> D-034 to D-044 accepted, update the documentation

- **AI response:**
  - **DECISION_LOG.md:** D-034 to D-044 changed to origin AI → User and status Accepted, and D-034's "Decision (proposed)" label removed. The review row was dropped from the open items, and a change-history entry was added.
  - **AI-Usage.md:** the summary in §3 now shows these decisions as accepted.
  - **Root README.md:** the status no longer lists them as awaiting review.
- **Outcome:** all decisions D-001 to D-044 are accepted (D-005 superseded). Still open: the production identity provider, the optional SQL Server and identity-provider run (INF-05), and the subject-id follow-up.

### P-25: Mark the assessment complete
> Remove Still Open section from Root Readme, mark the acessment complete and mention submitted by [Kapil Kapoor]

- **AI response:** In the root README.md:
  - removed the "Still open" line;
  - changed the status to **Complete (2026-12-05)**;
  - added "Submitted by: Kapil Kapoor", which the candidate supplied for this purpose.

  The remaining follow-ups are not deleted: they are still recorded in DECISION_LOG.md §4 and LIMITATIONS.md.

### P-26: Same status in Code/README.md
> Update Code/README.md with the same status

- **AI response:** added the same "Submitted by" line and "Status: Complete" block to `Code/README.md`. The decision-log link is adjusted for the `Code/` folder. The two READMEs stay in sync, as the candidate chose in P-22.

---

## 3. Summary of AI suggestions and their fate

| Suggestion (AI-originated) | Fate | Where |
|---|---|---|
| Skip-and-remove policy for an ineligible learner at the waitlist head | **Accepted** (chosen from the options) | D-009 |
| Service with a small CLI as the interface | **Rejected**: REST Web API chosen | D-004 |
| Seed a single offering from configuration instead of a catalog | **Rejected**: catalog API requested | D-007 |
| Leaving the waitlist through the drop endpoint | **Accepted** | D-008 |
| All-of prerequisite rule; reject ineligible requests with 422 | **Accepted** | D-015, D-016 |
| Roles, `SelfOrAdmin` policy, Admin-only learner management | **Accepted** | D-013, D-014 |
| Single `Registration` table; derived counts; `QueueNumber` FIFO | **Accepted** | D-017, D-018 |
| Per-offering lock, `Version` token, and SQL Server constraints | **Accepted** | D-019 |
| ProblemDetails error codes; 409 duplicate; 404 repeat drop; check order | **Accepted** | D-021, D-022 |
| Reqnroll instead of the requested SpecFlow | **Accepted** | D-029 |
| Repository interfaces in Core ("interfaces in Core") rather than Service calling the `DbContext` | **Accepted** | D-032 |
| Onion Option B: move eligibility and promotion rules into Core domain services | **Accepted** | D-033 |
| Malformed route ids → 400 | **Accepted** | D-031 |
| "SQL for Prod" read as "SQL Server or Azure SQL" | **Edited** to Microsoft SQL Server only | AS-13 |
| Test strategy policies (coverage targets, fault-injection check, invariant-checker self-test, concurrency stability, fake unit of work, check order) | **Accepted** (P-24) | D-034 |
| Microsoft Entra ID as the example Production identity provider | **Open**: awaiting confirmation | DECISION_LOG §4 |
| Implementation-time decisions (retry discard, extra locks, `CurrentState`, lenient course lookups, Swagger exposure, claim mapping, `x-access`, InMemory finding, coverage exclusions, acceptance step infrastructure) | **Accepted** (P-24) | D-035 to D-044 |

---

## 4. AI errors found and corrected

The AI's own output was not assumed correct. These errors were found by re-checking:

| Error | How it was found | Correction |
|---|---|---|
| A Gherkin example cell tried to express leading whitespace as `" ava@example.test"`. Gherkin trims cells, so the test would have passed the literal quotes. | AI self-review after writing the feature files | Moved the whitespace case into its own scenario, with the value inside the step text |
| The malformed-URL-id scenarios expected 400, but `:int` route constraints would make ASP.NET return a routing 404 | AI self-review against ASP.NET routing behaviour | Made the design explicit: no route constraints, so a malformed id returns 400 (D-031). Added 400 responses to the OpenAPI operations that take ids |
| DESIGN.md §10.1 said `@D-008` and `@D-024` tagged decisions "still under review", but D-008 was already accepted when this was written | AI, while recording the acceptance of D-017 to D-025 | Reworded as traceability tags and logged the fix in the decision log's change history |
| First draft justified loading the whole waitlist with "capacity ≤ 1000", but waitlist length isn't bounded by capacity | AI self-review before hand-over (P-17) | Reworded, and added as a limitation in DESIGN §12 |
| The AI reported **60 scenarios / 11 outlines** and listed `Enrollment.feature` as 10 scenarios. The actual figures are **59 / 9** and **9**. The first count used a loose `grep` match. | A stricter re-count while preparing this record | Corrected DESIGN.md §10.1. The figures in this document are the verified ones |
| A test of the 254-character email limit actually built a 252-character address, so it did not test the limit | The test failed, and the AI recounted the arithmetic instead of loosening the assertion | The test now builds the address to an exact length |
| The `EfUnitOfWork` documentation claimed InMemory rolls back a failed save | SVC-CON-06 failed on InMemory: the losing save's rows remained | Corrected the documentation and kept the test as a characterisation test (D-042, LIMITATIONS.md) |
| Error responses went out as `application/json` instead of `application/problem+json`, because a base-class `[Produces]` overrode them | API test failure | Removed `[Produces]` and declared the content type on each success response |
| Swagger returned 401 in the Testing environment because `appsettings.json` disabled it | API-10 failure | Removed the key, so the default follows the environment (D-039) |
| API-11 expected 404 for `/swagger` in Production, but the fallback policy returns 401 to anonymous callers | Test failure | Test now asserts 401 for anonymous and 404 for signed-in callers; documented (D-039, LIMITATIONS.md) |
| **The fault-injection script left mutants compiled in.** Restoring a file with `mv` kept the backup's older timestamp, so MSBuild's incremental build skipped recompiling it. | The live walkthrough enrolled a learner who lacked a prerequisite (201 instead of 422), even though the source and all tests were correct | Forced a full rebuild, made the script `touch` restored files, and **re-ran every mutation** from a clean build. Only the re-run results are recorded |
| A first-draft limitation said Development shows the developer exception page | AI check of `Program.cs` before hand-over: the explicit `UseExceptionHandler` handles exceptions first | Removed the claim from LIMITATIONS.md |
| Mutant M4 (`break` changed to `continue`) "survived" | Analysis: with no seats left, `continue` skips every remaining candidate, so the mutant behaves exactly like the original code (an equivalent mutant) | Recorded as equivalent; added M4b, the real version of the bug, which the tests detect |
| The acceptance fault-injection mutant M7 first "failed to build". In a sed replacement, a bare `&` means "the matched text", so `&& ownId > 0` produced invalid code rather than the intended bug. | The build failure was investigated instead of skipping the mutant | Escaped the `&` characters, regenerated the script, and re-ran all mutations. Only the clean results are recorded |
| The first probe of the invariant hook did not compile (CA1822), so the run that followed tested the old binary and "passed" | The build error appeared in the probe's output | Rewrote the probe so it still used the scenario context; the rerun failed all 7 smoke scenarios, as intended |

---

## 5. Verification evidence (design phase)

No code exists yet, so verification at this stage covers document and contract consistency plus the candidate's review. **No tests have been run, no OpenAPI validator has been run, and no Gherkin parser has been run.** Those are listed in §6.

### 5.1 Automated checks (re-run 2026-12-05 for this record)

The AI ran a Python script, using PyYAML, that parses `openapi.yaml`, resolves every `$ref`, and inspects each operation. It also checks that every Gherkin table row has the same number of columns as its header.

```text
openapi: version=3.0.3 paths=11 operations=16 refs=28 unresolved=0 ops_with_401=16 ops_with_x-access=16
gherkin: files=8 scenarios=59 (outlines=9) table_column_issues=0 AC_tags=['@AC1', '@AC2', '@AC3', '@AC4', '@AC5', '@AC6']
```

Per-file scenario counts (`grep -cE '^\s*Scenario( Outline)?:'`):

| Feature file | Scenarios | Outlines |
|---|---|---|
| Authentication | 5 | 1 |
| Authorization | 9 | 2 |
| Concurrency | 4 | 0 |
| DropAndPromotion | 10 | 0 |
| Enrollment | 9 | 0 |
| InvalidRequests | 9 | 2 |
| LearnerIdentity | 7 | 2 |
| Prerequisites | 6 | 2 |
| **Total** | **59** | **9** |

What this shows:
- The contract parses.
- Every reference resolves.
- Every operation declares a 401 response and an access level.
- Every acceptance criterion AC1–AC6 has at least one tagged scenario.

It does **not** show that the contract is valid against the OpenAPI schema in every respect, or that the feature files parse under Reqnroll.

### 5.2 Manual review

- **Scenario arithmetic:** the AI traced the expected state of each drop and promotion scenario by hand. For example, in "Several ineligible learners at the head": capacity 2, Ava and Ben enrolled, Cara, Dev, and Eli waitlisted, Cara and Dev made ineligible. After Ava drops, Cara and Dev are skipped and Eli is promoted, leaving 2 enrolled and 0 waitlisted.
- **Mixed concurrency scenario:** the AI reasoned that FIFO promotion makes the final enrolled set deterministic (learners 11 to 20) whatever the interleaving, and added that assertion.
- **Candidate review:** the candidate reviewed and explicitly accepted every decision (D-001 to D-031) and every assumption (AS-01 to AS-15), and edited one (AS-13). The trail is in DECISION_LOG.md §5.

---

## 6. Verification evidence (implementation phase)

Raw output is in [Testing/Evidence](Testing/Evidence).

| Check | Result |
|---|---|
| Prompts and outcomes | P-19 above. The AI errors are in §4. |
| `dotnet build` | 0 warnings and 0 errors, with warnings treated as errors. |
| `dotnet test` (xUnit) | **164 passed, 0 failed** ([test-run.txt](Testing/Evidence/test-run.txt)). |
| Reqnroll acceptance tests | **90 of 90 scenario runs pass** (59 scenarios, outlines expanded). Every tag filter works. Fault injection: 7 of 7 real bugs caught ([fault-injection-acceptance.txt](Testing/Evidence/fault-injection-acceptance.txt)). |
| Concurrency (NF-01) | `--filter Category=concurrency` passed **10 of 10 consecutive runs**: 9 xUnit tests and, after P-23, also the 4 acceptance scenarios. Both suites include 50 parallel enrolls for 10 seats, parallel duplicate enrolls, parallel repeated drops, and mixed parallel drops and enrolls. |
| InMemory concurrency token | **Enforced**, but the provider is not transactional (D-042, SVC-CON-06). |
| Coverage (D-034 targets) | Line coverage: Core 99%, Service 96%, Infrastructure 99% (migrations excluded), Api 92%; 95% overall ([coverage.cobertura.xml](Testing/Evidence/coverage.cobertura.xml)). |
| Fault injection (NF-02) | Each of 6 deliberate bugs makes named tests fail: overbooking, promotion ignoring prerequisites, LIFO order, no stop when seats run out, undetected duplicates, and the enroll prerequisite check skipped. One equivalent mutant is explained ([fault-injection.txt](Testing/Evidence/fault-injection.txt)). |
| OpenAPI contract | API-10 parses `openapi.yaml` and compares it with the runtime document: 16 operations, with ids, response codes, `x-access` and the security scheme all matching. The full schema validation of `openapi.yaml` from the design phase was not repeated. |
| Migration | Generated idempotent SQL ([InitialCreate.sql](Testing/Evidence/InitialCreate.sql)) contains the capacity CHECK, the unique code and email indexes, and the filtered unique active-registration index. A test checks that the migration matches the model. **Not applied to a live SQL Server** (INF-05 optional, not done). |
| Live run | A curl walkthrough in Development of 422, enroll, waitlist, 409 duplicate, drop with promotion, 404 repeat drop, roster and 403 ownership, all as documented in README.md. The app log was searched for tokens and emails: none found. |
| Candidate review of the AI-generated code | **Pending.** |

---

## 7. Data handling

- Prompts contained only the assessment brief and design instructions. No credentials, secrets, connection strings, or real personal data were included.
- All example emails use the reserved `example.test` domain. Development tokens such as `dev-admin-token` are deliberately fake placeholders and are valid only in the Development environment.
- The Production connection string and identity-provider settings are to come from a secret store, and are never committed or placed in prompts.
