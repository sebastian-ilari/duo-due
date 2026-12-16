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

## Git Workflow

For all Git-related operations, follow the rules defined in `.github/instructions/git-workflow.instructions.md`.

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
