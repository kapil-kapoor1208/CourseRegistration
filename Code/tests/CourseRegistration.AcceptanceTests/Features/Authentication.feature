@security @authentication
Feature: Authentication
  In order to know who is calling
  As the service owner
  I want every request to carry a valid bearer token

  # Development and tests use static bearer tokens from configuration (DevBearerToken scheme).
  # Production uses JWT bearer tokens from an OIDC provider; the development scheme must never
  # be active there (D-012).

  Background:
    Given the catalog contains the following courses:
      | code  | title       | prerequisites |
      | CS101 | Intro to CS |               |
    And an offering "CS101-A" of course "CS101" for term "2027-Spring" with capacity 2
    And the following learners exist:
      | name | email            | completedCourses |
      | Ava  | ava@example.test |                  |

  Scenario Outline: Requests without a valid bearer token are rejected
    Given I record the state of "CS101-A"
    When an enrollment request for "Ava" in "CS101-A" is sent with the authorization header "<header>"
    Then the request is rejected with status 401 and code "UNAUTHENTICATED"
    And the response includes a "Bearer" authentication challenge
    And the state of "CS101-A" is unchanged

    Examples:
      | header                  | case           |
      |                         | header missing |
      | Bearer                  | token missing  |
      | Bearer not-a-real-token | unknown token  |
      | Basic YXZhOnBhc3N3b3Jk  | wrong scheme   |

  Scenario: Read-only endpoints also require a token
    When an anonymous client lists the courses
    Then the request is rejected with status 401 and code "UNAUTHENTICATED"

  Scenario: A valid development token is accepted
    When "Ava" requests enrollment in "CS101-A"
    Then the response status is 201

  @production
  Scenario: Development tokens are not accepted in the Production environment
    Given the API is running in the "Production" environment with a test identity provider
    When a client sends a request with the development token "dev-admin-token"
    Then the request is rejected with status 401 and code "UNAUTHENTICATED"

  @production
  Scenario: The API refuses to start in Production when development tokens are configured
    When the API is started in the "Production" environment with development tokens configured
    Then startup fails with a configuration error mentioning "DevTokens"
