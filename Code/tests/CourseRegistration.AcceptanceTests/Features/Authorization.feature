@security @authorization
Feature: Authorization
  In order to protect learners' registrations and the catalog
  As the service owner
  I want learners to act only on their own records and registrars to manage everything

  # Roles and policies (D-013, D-014):
  #   Admin       - catalog writes, learner management, roster, full waitlist, act for anyone
  #   Learner     - enroll, drop and view only their own learnerId (SelfOrAdmin)
  # Ownership is checked before existence, so a 403 never reveals whether a learner id exists.

  Background:
    Given the catalog contains the following courses:
      | code  | title           | prerequisites |
      | CS101 | Intro to CS     |               |
      | CS201 | Data Structures | CS101         |
    And an offering "CS201-A" of course "CS201" for term "2027-Spring" with capacity 2
    And the following learners exist:
      | name | email            | completedCourses |
      | Ava  | ava@example.test | CS101            |
      | Ben  | ben@example.test | CS101            |

  Scenario: A learner cannot enroll another learner
    Given I record the state of "CS201-A"
    When "Ava" requests enrollment of "Ben" in "CS201-A"
    Then the request is rejected with status 403 and code "FORBIDDEN"
    And "Ben" has no active registration in "CS201-A"
    And the state of "CS201-A" is unchanged

  Scenario: A learner cannot drop another learner
    Given "Ben" is enrolled in "CS201-A"
    And I record the state of "CS201-A"
    When "Ava" requests that "Ben" is dropped from "CS201-A"
    Then the request is rejected with status 403 and code "FORBIDDEN"
    And "Ben" is enrolled in "CS201-A"
    And the state of "CS201-A" is unchanged

  Scenario: A learner cannot view another learner's registration or profile
    Given "Ben" is enrolled in "CS201-A"
    When "Ava" views the registration of "Ben" in "CS201-A"
    Then the request is rejected with status 403 and code "FORBIDDEN"
    When "Ava" views the learner profile of "Ben"
    Then the request is rejected with status 403 and code "FORBIDDEN"

  Scenario: A learner targeting an unknown learner id gets 403, not 404
    When "Ava" requests enrollment of learner id 99999 in "CS201-A"
    Then the request is rejected with status 403 and code "FORBIDDEN"

  Scenario: A learner can view their own record and registration
    Given "Ava" is enrolled in "CS201-A"
    When "Ava" views their own learner record
    Then the response status is 200
    And the learner record has email "ava@example.test"
    When "Ava" views the registration of "Ava" in "CS201-A"
    Then the response status is 200
    And the registration status is "Enrolled"

  Scenario Outline: Learners cannot call registrar-only operations
    When "Ava" attempts to <operation>
    Then the request is rejected with status 403 and code "FORBIDDEN"

    Examples:
      | operation                                    |
      | create a course                              |
      | create an offering                           |
      | create a learner                             |
      | look up a learner by email                   |
      | set the completed courses of "Ava"           |
      | view the registrations of "CS201-A"          |
      | view the waitlist of "CS201-A"               |

  Scenario Outline: The registrar can call registrar-only operations
    When the registrar attempts to <operation>
    Then the request succeeds

    Examples:
      | operation                                    |
      | create a course                              |
      | create an offering                           |
      | create a learner                             |
      | look up a learner by email                   |
      | set the completed courses of "Ava"           |
      | view the registrations of "CS201-A"          |
      | view the waitlist of "CS201-A"               |

  Scenario: A signed-in user without a learner record cannot enroll
    Given a signed-in user with email "newcomer@example.test" and role "Learner" who has no learner record
    When that user requests enrollment of "Ava" in "CS201-A"
    Then the request is rejected with status 403 and code "FORBIDDEN"
    When that user views their own learner record
    Then the request is rejected with status 404 and code "LEARNER_NOT_FOUND"

  Scenario: Any signed-in user can read the catalog
    When "Ava" lists the courses
    Then the response status is 200
    When "Ava" views the offering "CS201-A"
    Then the response status is 200
