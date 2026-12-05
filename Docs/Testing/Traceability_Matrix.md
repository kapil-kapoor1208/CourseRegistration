# Traceability Matrix

This matrix links each requirement to its design, decisions, user stories, and tests. It works in both directions:
- **Forward:** every requirement has tests.
- **Backward:** every test exists for a requirement.

Test IDs are defined in [Test_Cases.md](Test_Cases.md), and the approach in [Test_Strategy.md](Test_Strategy.md).

**Sources:**
- Brief: [Course-Registration-AI-Assisted-Assessment.pdf](<../Requirement Specification/Course-Registration-AI-Assisted-Assessment.pdf>)
- Design: [DESIGN.md](../Design/DESIGN.md)
- Decisions: [DECISION_LOG.md](<../Decision Log/DECISION_LOG.md>)
- Stories: [Feature_and_UserStories.md](<../Implementation Plan/Feature_and_UserStories.md>)

**Status:** all tests are *Planned*. The **Result** column is filled in from `dotnet test` output at milestones M5 and M7.

---

## 1. Requirements

| Req ID | Requirement | Source |
|---|---|---|
| AC1 | Enrollment succeeds when capacity remains and the learner meets the prerequisite rule | Brief |
| AC2 | When full, an eligible learner joins the waitlist once; duplicate requests create no duplicate records | Brief |
| AC3 | Dropping an enrolled learner opens a seat and promotes the earliest eligible waitlisted learner | Brief |
| AC4 | An ineligible learner is never enrolled or promoted; the skip/retain policy is applied consistently | Brief |
| AC5 | Invalid requests and duplicate drops return clear results without corrupting state | Brief |
| AC6 | Tests cover capacity, full, duplicates, FIFO, prerequisite failure, invalid/repeated drops, and concurrency | Brief |
| AC7 | AI use is recorded, with outcomes and verification | Brief |
| DEL-1 | Runnable code and focused automated tests | Brief: deliverables |
| DEL-2 | Design specification | Brief: deliverables |
| DEL-3 | AI prompt and use record | Brief: deliverables |
| DEL-4 | Setup and run instructions, including test commands | Brief: deliverables |
| DEL-5 | Limitations and follow-up risks | Brief: deliverables |
| PO-1 | Course catalog API | Product owner (D-007) |
| PO-2 | Learner identified by a unique email | Product owner (D-011) |
| PO-3 | Simple bearer-token authentication in Development | Product owner (D-012) |
| PO-4 | Separate authentication for Production (JWT/OIDC) | Product owner (D-012) |
| PO-5 | Role- and ownership-based authorization | Product owner (D-013, D-014) |
| PO-6 | EF Core InMemory (Development) and Microsoft SQL Server (Production) | Product owner (D-006, AS-13) |
| PO-7 | Service layer and Onion architecture | Product owner (D-032, D-033) |
| PO-8 | BDD acceptance tests in Gherkin (Reqnroll) | Product owner (D-028, D-029) |
| PO-9 | API contract and error model as specified (OpenAPI, ProblemDetails) | Design (D-010, D-021, D-031) |
| NFR-1 | No unnecessary personal data or secrets; email exposure limited | Brief expectations, AS-15, D-023 |

---

## 2. Forward traceability: requirement → design → stories → tests

| Req | Design | Decisions | User stories | Unit (Core) | Service / Infra | API | Acceptance (Gherkin) | Result |
|---|---|---|---|---|---|---|---|---|
| **AC1** | §6.1, §2 A1–A3 | D-015, D-016 | US-4.1, US-4.4, US-1.2, US-2.1 | UT-PRE-01, 05, 06 · UT-OFF-01 · UT-REG-01 | SVC-ENR-01 | API-01 | AT-ENR-01–03 · AT-PRE-03, 05, 06 | Planned |
| **AC2** | §6.1, §4 | D-017, D-018, D-024 | US-4.2, US-4.3, US-6.3 | UT-OFF-01, 02 · UT-REG-01 | SVC-ENR-02, 03, 04, 07 · SVC-CON-02 · INF-03 | API-07 | AT-ENR-04–09 · AT-CONC-02 | Planned |
| **AC3** | §6.2, §6.3 | D-008, D-018, D-020 | US-5.1, US-5.2, US-6.1 | UT-WP-01, 05, 06 · UT-REG-01, 03 | SVC-DRP-01, 02, 04 | API-01 | AT-DROP-01–04, 10 | Planned |
| **AC4** | §6.2, §2 A4 | D-009, D-015, D-016 | US-4.4, US-5.3, US-2.2 | UT-PRE-02, 03, 04 · UT-WP-02, 03, 04, 07, 08, 09 | SVC-ENR-05 · SVC-DRP-03 | API-02 | AT-PRE-01, 02, 04 · AT-DROP-05–09 | Planned |
| **AC5** | §5, §6, §7 I7 | D-021, D-022, D-031 | US-0.3, US-4.3, US-5.4 | UT-REG-02 · UT-RES-01 | SVC-ENR-03, 04, 06 · SVC-DRP-05, 06 · SVC-CON-03 | API-02, 03, 04 | AT-INV-01–09 | Planned |
| **AC6** | §9, §10 | D-019, D-020, D-027, D-030 | US-7.1–7.3, US-8.1–8.4, US-0.5 | (whole Core suite) | SVC-CON-01–07 · INF-02 · SUP-01 | (whole API suite) | AT-CONC-01–04, plus the invariant hook on all 59 | Planned |
| **AC7** | — | — | US-10.3 | — | NF-02 (fault injection) | — | — | Planned (documentary: [AI-Usage.md](../AI-Usage.md)) |
| DEL-1 | §3.4 | D-026 | US-0.1, US-0.5 | all | all | all | all | Planned |
| DEL-2 | DESIGN.md | — | — | — | — | — | — | Delivered (document) |
| DEL-3 | — | — | US-10.3 | — | NF-02 | — | — | In progress ([AI-Usage.md](../AI-Usage.md)) |
| DEL-4 | — | — | US-10.1 | — | NF-03 | — | — | Planned |
| DEL-5 | §12 | — | US-10.2 | — | — | — | — | Planned (document review) |
| PO-1 | §5 | D-007, D-025 | US-1.1–1.3 | UT-NRM-02 · UT-OFF-02 | SVC-CAT-01, 02 | API-05, 06 | AT-AUTHZ-06, 07, 09 | Planned |
| PO-2 | §2 A10–A11, §4 | D-011 | US-2.1–2.4 | UT-NRM-01 | SVC-LRN-01, 03 · SVC-CON-05 · INF-04 | API-08 | AT-LID-01–07 · AT-AUTHZ-08 | Planned |
| PO-3 | §8.2 | D-012 | US-3.1, US-3.5 | — | — | API-13 | AT-AUTHN-01–03 | Planned |
| PO-4 | §8.3 | D-012, AS-12 | US-3.2 | — | INF-05 (optional) | API-11, 13 | AT-AUTHN-04, 05 | Planned |
| PO-5 | §8.4 | D-013, D-014, D-022 | US-3.3, US-3.4, US-3.5 | — | SVC-LRN-02 | API-04 | AT-AUTHZ-01–09 | Planned |
| PO-6 | §3.3, §4, §9 | D-006, AS-13 | US-0.2, US-9.1–9.3 | — | INF-01, 03, 04, 05 · SVC-CON-06 | — | — | Planned |
| PO-7 | §3.2, §3.2.1, §3.2.2 | D-032, D-033 | US-0.1, US-0.6 | the whole Core suite is pure (no I/O) | ARCH-01 · INF-02 · SVC-DRP-06 · SVC-CON-07 | — | — | Planned |
| PO-8 | §10.1 | D-028, D-029, D-030 | US-8.1–8.4 | — | NF-01 | — | all 59 scenarios | Planned |
| PO-9 | §5, openapi.yaml | D-010, D-021, D-031 | US-0.3, US-0.4 | UT-RES-01 | — | API-01, 02, 03, 09, 10, 11 | AT-INV-08, 09 | Planned |
| NFR-1 | §5, §8.5 | D-023, AS-15 | US-2.1, US-3.1 | — | — | API-08, 12 | AT-AUTHZ-03, 04 | Planned |

---

## 3. Brief AC6 checklist: each required test topic

AC6 lists specific topics the tests must cover. Each one maps to tests at several levels:

| Topic required by AC6 | Core | Service | API | Acceptance |
|---|---|---|---|---|
| Available capacity | UT-OFF-01 | SVC-ENR-01 | API-01 | AT-ENR-01, 02 |
| Full capacity | UT-OFF-01 | SVC-ENR-02 | — | AT-ENR-04, AT-PRE-02 |
| Duplicate requests | — | SVC-ENR-03, 04 · SVC-CON-02 | API-02 | AT-ENR-06–08 · AT-CONC-02 |
| FIFO promotion | UT-WP-01, 06 · UT-OFF-02 | SVC-DRP-02 | API-07 | AT-DROP-02, 03 · AT-ENR-05 |
| Prerequisite failure | UT-PRE-02, 03 · UT-WP-02–04 | SVC-ENR-05 · SVC-DRP-03 | API-02 | AT-PRE-01, 02, 04 · AT-DROP-05–07 |
| Invalid or repeated drops | UT-REG-02 | SVC-DRP-05, 06 · SVC-CON-03 | API-03 | AT-INV-01–03, 06, 07, 09 · AT-CONC-03 |
| Concurrency (the starter has none, but the design adds locking) | — | SVC-CON-01–07 | — | AT-CONC-01–04 · NF-01 |

---

## 4. Invariants → tests

| Invariant (DESIGN §7) | Tests that assert it directly | Also checked by |
|---|---|---|
| I1: enrolled ≤ capacity | UT-OFF-01 · SVC-CON-01 · AT-CONC-01, 04 · SUP-01 | the invariant checker after every Service test and every scenario |
| I2: at most one active registration per learner and offering | SVC-ENR-03, 04 · SVC-CON-02 · AT-ENR-06–08 · AT-CONC-02 · INF-04 (filtered unique index) · SUP-01 | the invariant checker |
| I3: never both enrolled and waitlisted | same as I2 (one active row with one status) | the invariant checker |
| I4: a free seat means an empty waitlist | UT-WP-04, 06 · SVC-DRP-02, 03 · AT-DROP-07 · SUP-01 | the invariant checker |
| I5: FIFO by `QueueNumber`; gap-free positions | UT-WP-01 · UT-OFF-02 · SVC-CON-01 · INF-03 · API-07 · AT-ENR-05 · AT-DROP-03 · AT-CONC-04 · SUP-01 | the invariant checker |
| I6: every `Enrolled` row was eligible on entry | UT-PRE-01–06 · UT-WP-02–04, 08 · SVC-ENR-05 · AT-PRE-01–04 · AT-DROP-05–08 | — |
| I7: failed or unauthorized requests change nothing | SVC-ENR-03–06 · SVC-DRP-05, 06 · API-03 · AT-INV-01–09 · AT-AUTHZ-01, 02 · AT-AUTHN-01 | state snapshot in every negative test |
| I8: unique learner emails | SVC-LRN-01 · SVC-CON-05 · INF-04 · AT-LID-02, 03 · SUP-01 | the invariant checker |

---

## 5. User stories → tests (story coverage)

| Story | Tests | Covered |
|---|---|---|
| US-0.1 Solution and project structure | ARCH-01 · NF-03 | ✅ |
| US-0.2 Environment-based EF provider | INF-01 | ✅ |
| US-0.3 Error model and result mapping | UT-RES-01 · API-02, 03, 09 | ✅ |
| US-0.4 OpenAPI and Swagger UI | API-01, 10, 11 | ✅ |
| US-0.5 Test harness | (enabler) exercised by every API and AT test | ✅ indirect |
| US-0.6 Persistence abstractions | ARCH-01 · INF-02, 03 · SVC-DRP-06 | ✅ |
| US-1.1 Courses | UT-NRM-02 · SVC-CAT-01 · API-05 | ✅ |
| US-1.2 Offerings | UT-OFF-02 · SVC-CAT-02 · API-05 | ✅ |
| US-1.3 Offering seat counts | SVC-CAT-02 · API-06 | ✅ |
| US-2.1 Create learner with unique email | UT-NRM-01 · SVC-LRN-01 · SVC-CON-05 · AT-LID-01–04 | ✅ |
| US-2.2 Set completed courses | SVC-LRN-02 · AT-PRE-06 · AT-DROP-05–09 | ✅ |
| US-2.3 Look up learner | SVC-LRN-03 · AT-LID-05, 06 | ✅ |
| US-2.4 My own learner record | AT-LID-07 · AT-AUTHZ-05, 08 | ✅ |
| US-3.1 Development bearer tokens | API-13 · AT-AUTHN-01–03 | ✅ |
| US-3.2 Production JWT | API-13 · AT-AUTHN-04, 05 · INF-05 | ✅ (JWT validation proper: optional INF-05) |
| US-3.3 Role policies | API-04 · AT-AUTHZ-06, 07, 09 | ✅ |
| US-3.4 Self-or-admin ownership | API-04 · AT-AUTHZ-01–04, 08 | ✅ |
| US-3.5 Current user accessor | AT-AUTHZ-05 · AT-LID-07 | ✅ |
| US-4.1 Enroll when a seat is available | UT-OFF-01 · SVC-ENR-01 · AT-ENR-01–03 | ✅ |
| US-4.2 Join the waitlist when full | UT-OFF-02 · SVC-ENR-02 · AT-ENR-04, 05 | ✅ |
| US-4.3 Reject duplicates | SVC-ENR-03, 04, 07 · SVC-CON-02 · AT-ENR-06–09 | ✅ |
| US-4.4 Prerequisites at request time | UT-PRE-01–06 · SVC-ENR-05 · AT-PRE-01–06 | ✅ |
| US-5.1 Drop an enrollment | UT-REG-01 · SVC-DRP-01 · AT-DROP-01, 04 | ✅ |
| US-5.2 Promote the earliest waitlisted | UT-WP-01, 06 · UT-REG-01, 03 · SVC-DRP-02 · AT-DROP-02, 03 | ✅ |
| US-5.3 Skip and remove ineligible | UT-WP-02–05, 07–09 · SVC-DRP-03 · AT-DROP-05–09 | ✅ |
| US-5.4 Leave waitlist; safe invalid drops | UT-REG-02 · SVC-DRP-04–06 · AT-DROP-10 · AT-INV-01–07 | ✅ |
| US-6.1 My active registration | API-01 · AT-AUTHZ-05 | ✅ |
| US-6.2 Roster and history | API-07 | ✅ |
| US-6.3 Waitlist in FIFO order | API-07 · AT-ENR-05 | ✅ |
| US-7.1 Per-offering serialization | SVC-CON-01–04 · AT-CONC-01–04 | ✅ |
| US-7.2 Optimistic concurrency | SVC-CON-06, 07 · INF-02 | ✅ (SVC-CON-06 depends on the InMemory check) |
| US-7.3 Invariant checker | SUP-01 (and used throughout) | ✅ |
| US-8.1 Reqnroll project and hooks | all AT · NF-01 | ✅ |
| US-8.2 Catalog, learner, registration steps | AT-ENR, AT-PRE, AT-DROP, AT-INV, AT-LID | ✅ |
| US-8.3 Security steps | AT-AUTHN, AT-AUTHZ | ✅ |
| US-8.4 Concurrency steps | AT-CONC-01–04 · NF-01 | ✅ |
| US-9.1 SQL Server migrations | INF-04 | ✅ |
| US-9.2 Database constraints | INF-04 | ✅ |
| US-9.3 Optional SQL Server and JWT run | INF-05 | ✅ (optional) |
| US-10.1 README | NF-03 | ✅ |
| US-10.2 Limitations | — | ⚪ Document review only |
| US-10.3 AI-use record | NF-02 | ✅ |

**Result:** 41 of 42 stories have at least one test. US-10.2 is a document and is checked by review.

---

## 6. Backward traceability: test groups → requirements

| Test group | Count | Requirements served |
|---|---|---|
| ARCH-01 | 1 | PO-7, DEL-1 |
| UT-PRE-* | 6 | AC1, AC4, AC6 |
| UT-WP-* | 9 | AC3, AC4, AC6, PO-7 |
| UT-REG-*, UT-OFF-* | 5 | AC1–AC5 |
| UT-NRM-*, UT-RES-* | 3 | PO-1, PO-2, PO-9 |
| SVC-ENR-* | 7 | AC1, AC2, AC4, AC5 |
| SVC-DRP-* | 6 | AC3, AC4, AC5 |
| SVC-CAT-*, SVC-LRN-* | 5 | PO-1, PO-2, PO-5 |
| SVC-CON-* | 7 | AC2, AC5, AC6, PO-2, PO-6 |
| INF-* | 5 | PO-6, PO-7, PO-2, AC2 |
| API-* | 13 | AC1–AC5, PO-1, PO-3–PO-5, PO-9, NFR-1 |
| SUP-01 | 1 | AC6 (oracle validity) |
| NF-* | 3 | AC6, AC7, DEL-1, DEL-4 |
| AT-* | 59 | AC1–AC6, PO-1–PO-5, PO-8, PO-9, NFR-1 |

**Every** test case maps to at least one requirement. None exist without a reason.

---

## 7. Coverage summary and known gaps

| Requirement | Core | Service | Infra | API | Acceptance | Levels covering it |
|---|---|---|---|---|---|---|
| AC1 | ✅ | ✅ | — | ✅ | ✅ | 4 |
| AC2 | ✅ | ✅ | ✅ | ✅ | ✅ | 5 |
| AC3 | ✅ | ✅ | — | ✅ | ✅ | 4 |
| AC4 | ✅ | ✅ | — | ✅ | ✅ | 4 |
| AC5 | ✅ | ✅ | — | ✅ | ✅ | 4 |
| AC6 | ✅ | ✅ | ✅ | ✅ | ✅ | 5 |
| AC7 | — | — | — | — | — | process (NF-02) + document |

**Known gaps (accepted):**
- **The catalog has no dedicated Gherkin feature.** Its behaviour is covered by SVC-CAT-*, API-05 and API-06, and its access rules by AT-AUTHZ-06, 07 and 09. The catalog is a supporting addition (D-007), not a brief criterion.
- **Real JWT validation and SQL Server constraint enforcement are tested only in the optional INF-05.** By default they are verified by configuration review (INF-04) and the Production-mode scenarios (AT-AUTHN-04, 05).
- **Concurrency across instances** is shown through the `Version` token (SVC-CON-06), not across real processes, and depends on InMemory enforcing the token (an open item).
- **US-10.2** (limitations) is verified by review, not by a test.
