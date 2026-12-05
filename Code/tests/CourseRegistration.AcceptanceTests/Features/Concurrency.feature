@AC6 @concurrency
Feature: Concurrent enrollment and drops
  In order to never oversell seats or corrupt the waitlist
  As the registrar
  I want simultaneous requests for the same offering to be applied one at a time

  # Requests are sent in parallel through the HTTP API (WebApplicationFactory client).
  # "At the same time" means: all requests are started together and released by a shared
  # barrier, then awaited. Each scenario finishes with the invariant check (I1-I5).

  Background:
    Given the catalog contains the following courses:
      | code  | title       | prerequisites |
      | CS101 | Intro to CS |               |

  @smoke
  Scenario: Parallel enrollment never exceeds capacity
    Given an offering "CS101-BIG" of course "CS101" for term "2027-Spring" with capacity 10
    And 50 eligible learners exist
    When all 50 learners request enrollment in "CS101-BIG" at the same time
    Then every request succeeds with status 201
    And exactly 10 learners are enrolled in "CS101-BIG"
    And exactly 40 learners are waitlisted for "CS101-BIG" with positions 1 to 40 and no gaps
    And no learner has more than one active registration in "CS101-BIG"

  Scenario: Parallel duplicate requests from one learner create a single registration
    Given an offering "CS101-A" of course "CS101" for term "2027-Spring" with capacity 5
    And a learner "Ava" with email "ava@example.test" who has completed ""
    When "Ava" sends 10 enrollment requests to "CS101-A" at the same time
    Then exactly 1 request succeeds with status 201
    And exactly 9 requests are rejected with status 409 and code "ALREADY_ENROLLED"
    And "Ava" has exactly one active registration in "CS101-A"

  Scenario: Parallel repeated drops promote exactly one learner
    Given an offering "CS101-A" of course "CS101" for term "2027-Spring" with capacity 1
    And the following learners exist:
      | name | email             | completedCourses |
      | Ava  | ava@example.test  |                  |
      | Ben  | ben@example.test  |                  |
      | Cara | cara@example.test |                  |
    And "Ava" is enrolled in "CS101-A"
    And "Ben" and "Cara" are waitlisted for "CS101-A" in that order
    When "Ava" sends 10 drop requests to "CS101-A" at the same time
    Then exactly 1 request succeeds with status 200
    And exactly 9 requests are rejected with status 404 and code "NOT_REGISTERED"
    And the enrolled learners in "CS101-A" are "Ben"
    And the waitlist for "CS101-A" is:
      | position | learner |
      | 1        | Cara    |

  Scenario: Mixed parallel drops and enrollments keep the registration invariants
    Given an offering "CS101-MIX" of course "CS101" for term "2027-Spring" with capacity 10
    And 30 eligible learners exist
    And the first 20 of those learners have requested enrollment in "CS101-MIX" in order
    When the first 10 learners drop "CS101-MIX" while the remaining 10 learners request enrollment, all at the same time
    Then exactly 10 learners are enrolled in "CS101-MIX"
    And the enrolled learners in "CS101-MIX" are learners 11 to 20
    And exactly 10 learners are waitlisted for "CS101-MIX" with positions 1 to 10 and no gaps
    And no learner has more than one active registration in "CS101-MIX"
