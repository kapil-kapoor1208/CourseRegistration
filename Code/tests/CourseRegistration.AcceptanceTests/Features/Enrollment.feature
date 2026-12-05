@AC1 @AC2
Feature: Enroll in a course offering
  In order to secure a seat in a course
  As a learner
  I want to enroll when seats are available, and join the waitlist once when the offering is full

  # Acceptance criteria: AC1 (enroll with capacity and prerequisites met)
  #                      AC2 (waitlist when full; duplicates create no new records)
  # Every scenario also runs the registration invariant check (I1-I5) in an AfterScenario hook.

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

  @AC1 @smoke
  Scenario: Eligible learner enrolls when seats are available
    When "Ava" requests enrollment in "CS201-A"
    Then the response status is 201
    And the registration status is "Enrolled"
    And "CS201-A" has 1 enrolled, 0 waitlisted and 1 seat available

  @AC1
  Scenario: The last available seat can be taken
    Given "Ava" is enrolled in "CS201-A"
    When "Ben" requests enrollment in "CS201-A"
    Then the response status is 201
    And the registration status is "Enrolled"
    And "CS201-A" has 2 enrolled, 0 waitlisted and 0 seats available

  @AC1
  Scenario: The registrar enrolls a learner on their behalf
    When the registrar enrolls "Ava" in "CS201-A"
    Then the response status is 201
    And the registration status is "Enrolled"

  @AC2 @smoke
  Scenario: Eligible learner joins the waitlist when the offering is full
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    When "Cara" requests enrollment in "CS201-A"
    Then the response status is 201
    And the registration status is "Waitlisted" with waitlist position 1
    And "CS201-A" has 2 enrolled, 1 waitlisted and 0 seats available

  @AC2
  Scenario: Waitlist positions follow the order of requests
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    When "Cara" requests enrollment in "CS201-A"
    And "Dev" requests enrollment in "CS201-A"
    Then the waitlist for "CS201-A" is:
      | position | learner |
      | 1        | Cara    |
      | 2        | Dev     |

  @AC2
  Scenario: A duplicate request from an enrolled learner creates no new record
    Given "Ava" is enrolled in "CS201-A"
    And I record the state of "CS201-A"
    When "Ava" requests enrollment in "CS201-A"
    Then the request is rejected with status 409 and code "ALREADY_ENROLLED"
    And the error shows the current registration status "Enrolled"
    And the state of "CS201-A" is unchanged

  @AC2
  Scenario: A duplicate request from a waitlisted learner keeps a single entry and its position
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara" and "Dev" are waitlisted for "CS201-A" in that order
    And I record the state of "CS201-A"
    When "Cara" requests enrollment in "CS201-A"
    Then the request is rejected with status 409 and code "ALREADY_WAITLISTED"
    And the error shows the current registration status "Waitlisted" with waitlist position 1
    And the state of "CS201-A" is unchanged

  @AC2
  Scenario: A duplicate request made by the registrar is rejected the same way
    Given "Ava" is enrolled in "CS201-A"
    And I record the state of "CS201-A"
    When the registrar enrolls "Ava" in "CS201-A"
    Then the request is rejected with status 409 and code "ALREADY_ENROLLED"
    And the state of "CS201-A" is unchanged

  @AC2 @D-024
  Scenario: A learner who dropped may register again and joins the back of the waitlist
    Given "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara" is waitlisted for "CS201-A"
    And "Ava" has dropped "CS201-A"
    When "Ava" requests enrollment in "CS201-A"
    Then the response status is 201
    And the registration status is "Waitlisted" with waitlist position 1
    And "Ava" has exactly one active registration in "CS201-A"
    And the registration history of "Ava" in "CS201-A" is:
      | status     |
      | Dropped    |
      | Waitlisted |
