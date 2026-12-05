@AC5
Feature: Invalid requests and repeated drops
  In order to keep enrollment, capacity and the waitlist trustworthy
  As the registrar
  I want invalid requests and repeated drops to return a clear result and change nothing

  # Every scenario records the offering state before the request and asserts it is unchanged.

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
    And "Ava" and "Ben" are enrolled in "CS201-A"
    And "Cara" is waitlisted for "CS201-A"

  @smoke
  Scenario: A repeated drop is rejected and changes nothing
    Given "Ava" has dropped "CS201-A"
    And I record the state of "CS201-A"
    When "Ava" drops "CS201-A"
    Then the request is rejected with status 404 and code "NOT_REGISTERED"
    And the state of "CS201-A" is unchanged

  Scenario: A drop by a learner who never registered is rejected and changes nothing
    Given I record the state of "CS201-A"
    When "Dev" drops "CS201-A"
    Then the request is rejected with status 404 and code "NOT_REGISTERED"
    And the state of "CS201-A" is unchanged

  Scenario: A repeated drop never triggers a second promotion
    Given "Dev" is waitlisted for "CS201-A"
    And "Ava" has dropped "CS201-A"
    And I record the state of "CS201-A"
    When "Ava" drops "CS201-A"
    Then the request is rejected with status 404 and code "NOT_REGISTERED"
    And the waitlist for "CS201-A" is:
      | position | learner |
      | 1        | Dev     |
    And the state of "CS201-A" is unchanged

  Scenario: Enrolling in an offering that does not exist
    Given I record the state of "CS201-A"
    When the registrar enrolls "Dev" in offering id 99999
    Then the request is rejected with status 404 and code "OFFERING_NOT_FOUND"
    And the state of "CS201-A" is unchanged

  Scenario: Enrolling a learner that does not exist
    Given I record the state of "CS201-A"
    When the registrar enrolls learner id 99999 in "CS201-A"
    Then the request is rejected with status 404 and code "LEARNER_NOT_FOUND"
    And the state of "CS201-A" is unchanged

  Scenario: Dropping from an offering that does not exist
    Given I record the state of "CS201-A"
    When the registrar drops "Ava" from offering id 99999
    Then the request is rejected with status 404 and code "OFFERING_NOT_FOUND"
    And the state of "CS201-A" is unchanged

  Scenario: Dropping a learner that does not exist
    Given I record the state of "CS201-A"
    When the registrar drops learner id 99999 from "CS201-A"
    Then the request is rejected with status 404 and code "LEARNER_NOT_FOUND"
    And the state of "CS201-A" is unchanged

  Scenario Outline: Malformed enrollment requests are rejected
    Given I record the state of "CS201-A"
    When the registrar sends the enrollment body <body> to "CS201-A"
    Then the request is rejected with status 400 and code "VALIDATION_FAILED"
    And the state of "CS201-A" is unchanged

    Examples:
      | body                            | reason                       |
      | {}                              | learnerId missing            |
      | {"learnerId": 0}                | learnerId not positive       |
      | {"learnerId": -5}               | learnerId negative           |
      | {"learnerId": "abc"}            | learnerId not an integer     |
      | {"learnerId": 1, "extra": true} | unknown property not allowed |
      | not-json                        | body is not JSON             |

  Scenario Outline: Malformed identifiers in the URL are rejected
    Given I record the state of "CS201-A"
    When the registrar sends a drop request to "<path>"
    Then the request is rejected with status 400 and code "VALIDATION_FAILED"
    And the state of "CS201-A" is unchanged

    Examples:
      | path                                     | reason                  |
      | /api/offerings/abc/registrations/1       | offering id not integer |
      | /api/offerings/1/registrations/not-an-id | learner id not integer  |
      | /api/offerings/0/registrations/1         | offering id below 1     |
