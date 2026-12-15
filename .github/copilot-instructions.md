# Project description

An Android mobile application designed to help two users track their expenses and calculate the debt towards each other.

## Project guidelines

* Use Domain Driven Design (DDD) principles to structure the application
* Write clean, maintainable, object-oriented code
* Keep files and folder names descriptive and meaningful
* The backend and frontend should be separated into different projects within the duo-due solution
* The UI shows a SemVer style version number in the footer, which comes from the backend and is updated manually

## Project Documentation

Before implementing new features or workflows, read `.github/docs/use-cases.md` to ensure all requirements and edge cases are met.

## Git & Pull Request Workflow

Whenever you are asked to implement a feature, fix a bug, or modify code:

1. Assign the GitHub issue to yourself and move it to "In Progress" state.
2. Before editing files, fetch the latest main from origin, create a descriptive branch from origin/main, and switch the local working copy to it. Verify the new branch is checked out before proceeding (for example: git fetch origin main followed by git switch -c feature/short-description origin/main).
3. After applying and verifying the code changes, stage and commit all changes with a clear conventional commit message.
4. Push the new branch to `origin`.
5. Use the GitHub tool/MCP to open a pull request against `main` with a summary of the changes and assign it to yourself.
6. Tick the Acceptance criteria items in the GitHub issue's Description.
7. Move the GitHub issue to "In review" state.

## Technology stack

* Backend: C# .NET Core
* Frontend: .NET MAUI
* Database: PostgreSQL

## Frontend guidelines

* Frontend logic, HTML markup and CSS style definitions should be in different files
* The application work well in Android versions 12 and 17 running on Samsung mobiles
* The application work well both in portrait and landscape orientations on mobile devices
* Use standard UX design patterns
* Use the following color palette throughout the application: #e63946, #f1faee, #a8dadc, #457b9d, #1d3557
* Use a consistent typography and styling throughout the application

## Backend guidelines

* Add unit and integration tests to cover all business logic
* The application maintains a persistent state in the browser, so that users can refresh the page without losing their data
* The current debts are persisted in the database, so they don't have to be calculated based on all the expenses every time the page is loaded
