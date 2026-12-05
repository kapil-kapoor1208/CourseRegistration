@AC1 @AC4
Feature: Prerequisite eligibility at enrollment
  In order to keep courses to learners who are prepared for them
  As the registrar
  I want only learners who completed every prerequisite to enroll or join the waitlist

  # Policy (D-015, D-016): a learner is eligible when their completed courses include ALL
  # prerequisite codes (case-insensitive). Ineligible requests are rejected with 422 and
  # the learner is NOT placed on the waitlist.

  Background:
    Given the catalog contains the following courses:
      | code  | title              | prerequisites |
      | CS101 | Intro to CS        |               |
      | MA101 | Discrete Maths     |               |
      | CS201 | Data Structures    | CS101         |
      | CS301 | Algorithms         | CS101, MA101  |
    And an offering "CS201-A" of course "CS201" for term "2027-Spring" with capacity 2
    And the following learners exist:
      | name | email             | completedCourses |
      | Ava  | ava@example.test  | CS101            |
      | Ben  | ben@example.test  |                  |
      | Cara | cara@example.test | CS101            |

  @AC4 @smoke
  Scenario: A learner missing a prerequisite is rejected while seats are available
    Given I record the state of "CS201-A"
    When "Ben" requests enrollment in "CS201-A"
    Then the request is rejected with status 422 and code "PREREQUISITES_NOT_MET"
    And the missing prerequisites are "CS101"
    And "Ben" has no active registration in "CS201-A"
    And the state of "CS201-A" is unchanged

  @AC4
  Scenario: A learner missing a prerequisite is not waitlisted when the offering is full
    Given "Ava" and "Cara" are enrolled in "CS201-A"
    And I record the state of "CS201-A"
    When "Ben" requests enrollment in "CS201-A"
    Then the request is rejected with status 422 and code "PREREQUISITES_NOT_MET"
    And "Ben" has no active registration in "CS201-A"
    And the waitlist for "CS201-A" is empty
    And the state of "CS201-A" is unchanged

  @AC1
  Scenario Outline: Learners who completed every prerequisite are eligible
    Given an offering "CS301-A" of course "CS301" for term "2027-Spring" with capacity 5
    And a learner "Gus" with email "gus@example.test" who has completed "<completed>"
    When "Gus" requests enrollment in "CS301-A"
    Then the response status is 201
    And the registration status is "Enrolled"

    Examples:
      | completed           | note                                  |
      | CS101, MA101        | exactly the prerequisites             |
      | cs101, ma101        | codes are matched case-insensitively  |
      | CS101, MA101, PH100 | extra completed courses are fine      |

  @AC4
  Scenario Outline: Learners missing any prerequisite are rejected
    Given an offering "CS301-A" of course "CS301" for term "2027-Spring" with capacity 5
    And a learner "Gus" with email "gus@example.test" who has completed "<completed>"
    When "Gus" requests enrollment in "CS301-A"
    Then the request is rejected with status 422 and code "PREREQUISITES_NOT_MET"
    And the missing prerequisites are "<missing>"
    And "Gus" has no active registration in "CS301-A"

    Examples:
      | completed | missing      |
      | CS101     | MA101        |
      | MA101     | CS101        |
      |           | CS101, MA101 |
      | PH100     | CS101, MA101 |

  @AC1
  Scenario: A course without prerequisites accepts any learner
    Given an offering "CS101-A" of course "CS101" for term "2027-Spring" with capacity 2
    When "Ben" requests enrollment in "CS101-A"
    Then the response status is 201
    And the registration status is "Enrolled"

  @AC1
  Scenario: A learner may enroll after the registrar records the missing prerequisite
    Given "Ben" was rejected from "CS201-A" for missing prerequisites
    When the registrar sets the completed courses of "Ben" to "CS101"
    And "Ben" requests enrollment in "CS201-A"
    Then the response status is 201
    And the registration status is "Enrolled"
