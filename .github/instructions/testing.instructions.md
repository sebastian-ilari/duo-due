---
name: ".NET Testing Guidelines"
description: "Conventions for creating and maintaining .NET unit and integration tests."
applyTo: "tests/**/*.cs"
---

# .NET Testing Guidelines

## General
- Follow the Arrange-Act-Assert (AAA) pattern.
- Write descriptive test names using:
  MethodName_Scenario_ExpectedResult.
- Keep tests independent and deterministic.
- Avoid unnecessary mocking.
- Each test should verify one specific behavior.
- The tests folder/project structure should mirror the production code structure.
- Use NUnit as the testing framework and Moq for mocking dependencies.

## Unit Tests
- Test business logic independently from infrastructure.
- Mock external dependencies.
- Do not access databases or external services.
- Cover normal, boundary, and exceptional scenarios.

## Integration Tests
- Test interactions between application components.
- Use realistic infrastructure dependencies where appropriate.
- Keep integration tests separate from unit tests.

## Test Execution
- Run the relevant test project after modifying production code.
- Run all affected tests before considering a task complete.
- Report test execution results and failures.
