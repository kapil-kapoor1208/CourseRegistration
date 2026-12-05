@learner-identity
Feature: Learner identity by unique email
  In order to link a signed-in user to exactly one learner
  As the registrar
  I want every learner to have a unique email address

  # Policy (D-011): email is required, unique (case-insensitive), stored trimmed and
  # lower-cased, and cannot be changed after creation.

  Scenario: The registrar creates a learner and the email is normalized
    When the registrar creates a learner "Ava" with email "  Ava.Smith@Example.TEST "
    Then the response status is 201
    And the learner record has email "ava.smith@example.test"

  Scenario Outline: A duplicate email is rejected regardless of case
    Given a learner "Ava" with email "ava@example.test" who has completed ""
    When the registrar creates a learner "Imposter" with email "<email>"
    Then the request is rejected with status 409 and code "LEARNER_EMAIL_EXISTS"
    And exactly 1 learner has the email "ava@example.test"

    Examples:
      | email            |
      | ava@example.test |
      | AVA@EXAMPLE.TEST |
      | Ava@Example.Test |

  Scenario: A duplicate email padded with whitespace is rejected
    Given a learner "Ava" with email "ava@example.test" who has completed ""
    When the registrar creates a learner "Imposter" with email "  ava@example.test  "
    Then the request is rejected with status 409 and code "LEARNER_EMAIL_EXISTS"
    And exactly 1 learner has the email "ava@example.test"

  Scenario Outline: An invalid email is rejected
    When the registrar creates a learner "Bad" with email "<email>"
    Then the request is rejected with status 400 and code "VALIDATION_FAILED"

    Examples:
      | email          | reason        |
      |                | missing       |
      | not-an-email   | no @ sign     |
      | ava@           | no domain     |

  Scenario: The registrar looks up a learner by email, ignoring case
    Given a learner "Ava" with email "ava@example.test" who has completed ""
    When the registrar looks up the learner with email "AVA@example.test"
    Then the response status is 200
    And the lookup returns exactly the learner "Ava"

  Scenario: Looking up an unknown email returns an empty result
    When the registrar looks up the learner with email "nobody@example.test"
    Then the response status is 200
    And the lookup returns no learners

  Scenario: A signed-in learner is matched to their record by email, ignoring case
    Given a learner "Ava" with email "ava@example.test" who has completed ""
    And a signed-in user with email "AVA@Example.test" and role "Learner"
    When that user views their own learner record
    Then the response status is 200
    And the learner record has email "ava@example.test"
