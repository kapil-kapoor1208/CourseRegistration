@AC3 @AC4
Feature: Drop a registration and promote from the waitlist
  In order to fill every seat fairly
  As the registrar
  I want a dropped seat to go to the earliest eligible waitlisted learner

  # Policy (D-009): an ineligible learner who reaches the head of the waitlist is SKIPPED AND
  # REMOVED (status RemovedIneligible) and promotion continues with the next learner.
  # Policy (D-008): a waitlisted learner who drops leaves the waitlist; no seat opens.

  Background:
    Given the catalog contains the following courses:
      | code  | title           | prerequisites |
      | CS101 | Intro to CS     |               |
      | CS201 | Data Structures | CS101         |
    And an offering "CS201-A" of course "CS201" for term "2027-Spring" with capacity 2
    And the following learners exist:
      | name | email             | completedCourses |
      | Ava  | ava@example.test  | CS101            |
      | Ben  | ben@example.test  | CS101            |
      | Cara | cara@example.test | CS101            |
      | Dev  | dev@example.test  | CS101            |
      | Eli  | eli@example.test  | CS101            |

  @AC3
  Scenario: Dropping with an empty waitlist opens a seat
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    When "Ava" drops "CS201-A"
    Then the response status is 200
    And the drop result shows previous status "Enrolled" and new status "Dropped"
    And the drop result shows no learner was promoted
    And "CS201-A" has 1 enrolled, 0 waitlisted and 1 seat available

  @AC3 @smoke
  Scenario: Dropping promotes the earliest waitlisted learner
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara", "Dev" and "Eli" are waitlisted for "CS201-A" in that order
    When "Ava" drops "CS201-A"
    Then the response status is 200
    And the drop result shows previous status "Enrolled" and new status "Dropped"
    And the drop result shows "Cara" was promoted
    And the drop result shows no learners were skipped
    And "Cara" is enrolled in "CS201-A"
    And the waitlist for "CS201-A" is:
      | position | learner |
      | 1        | Dev     |
      | 2        | Eli     |
    And "CS201-A" has 2 enrolled, 2 waitlisted and 0 seats available

  @AC3
  Scenario: Successive drops promote learners in FIFO order
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara", "Dev" and "Eli" are waitlisted for "CS201-A" in that order
    When "Ava" drops "CS201-A"
    And "Ben" drops "CS201-A"
    Then the enrolled learners in "CS201-A" are "Cara, Dev"
    And the waitlist for "CS201-A" is:
      | position | learner |
      | 1        | Eli     |

  @AC3
  Scenario: The registrar drops a learner on their behalf
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara" is waitlisted for "CS201-A"
    When the registrar drops "Ava" from "CS201-A"
    Then the response status is 200
    And the drop result shows "Cara" was promoted

  @AC4 @smoke
  Scenario: An ineligible learner at the head of the waitlist is skipped and removed
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara" and "Dev" are waitlisted for "CS201-A" in that order
    And the registrar sets the completed courses of "Cara" to ""
    When "Ava" drops "CS201-A"
    Then the response status is 200
    And the drop result shows "Dev" was promoted
    And the drop result shows these learners were skipped:
      | learner | reason                | missingPrerequisites |
      | Cara    | PREREQUISITES_NOT_MET | CS101                |
    And "Cara" has registration status "RemovedIneligible" in "CS201-A"
    And "Cara" has no active registration in "CS201-A"
    And "Dev" is enrolled in "CS201-A"
    And the waitlist for "CS201-A" is empty

  @AC4
  Scenario: Several ineligible learners at the head are all skipped in a single drop
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara", "Dev" and "Eli" are waitlisted for "CS201-A" in that order
    And the registrar sets the completed courses of "Cara" to ""
    And the registrar sets the completed courses of "Dev" to ""
    When "Ava" drops "CS201-A"
    Then the drop result shows "Eli" was promoted
    And the drop result shows these learners were skipped:
      | learner | reason                | missingPrerequisites |
      | Cara    | PREREQUISITES_NOT_MET | CS101                |
      | Dev     | PREREQUISITES_NOT_MET | CS101                |
    And "CS201-A" has 2 enrolled, 0 waitlisted and 0 seats available

  @AC4
  Scenario: The seat stays open when no waitlisted learner is eligible
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara" and "Dev" are waitlisted for "CS201-A" in that order
    And the registrar sets the completed courses of "Cara" to ""
    And the registrar sets the completed courses of "Dev" to ""
    When "Ava" drops "CS201-A"
    Then the drop result shows no learner was promoted
    And the drop result shows these learners were skipped:
      | learner | reason                | missingPrerequisites |
      | Cara    | PREREQUISITES_NOT_MET | CS101                |
      | Dev     | PREREQUISITES_NOT_MET | CS101                |
    And "CS201-A" has 1 enrolled, 0 waitlisted and 1 seat available

  @AC4
  Scenario: A removed learner is not promoted later, even after regaining eligibility
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara", "Dev" and "Eli" are waitlisted for "CS201-A" in that order
    And the registrar sets the completed courses of "Cara" to ""
    And "Ava" has dropped "CS201-A"
    When the registrar sets the completed courses of "Cara" to "CS101"
    And "Ben" drops "CS201-A"
    Then the drop result shows "Eli" was promoted
    And "Cara" has no active registration in "CS201-A"

  @AC4 @D-024
  Scenario: A removed learner who regains eligibility must request again and joins the back
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara" and "Dev" are waitlisted for "CS201-A" in that order
    And the registrar sets the completed courses of "Cara" to ""
    And "Ava" has dropped "CS201-A"
    And "Eli" is waitlisted for "CS201-A"
    When the registrar sets the completed courses of "Cara" to "CS101"
    And "Cara" requests enrollment in "CS201-A"
    Then the registration status is "Waitlisted" with waitlist position 2
    And the waitlist for "CS201-A" is:
      | position | learner |
      | 1        | Eli     |
      | 2        | Cara    |

  @AC3 @D-008
  Scenario: A waitlisted learner leaves the waitlist without anyone being promoted
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara" and "Dev" are waitlisted for "CS201-A" in that order
    When "Cara" drops "CS201-A"
    Then the response status is 200
    And the drop result shows previous status "Waitlisted" and new status "LeftWaitlist"
    And the drop result shows no learner was promoted
    And the waitlist for "CS201-A" is:
      | position | learner |
      | 1        | Dev     |
    And "CS201-A" has 2 enrolled, 1 waitlisted and 0 seats available
