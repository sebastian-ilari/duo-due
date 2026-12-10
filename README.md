# duo-due

A small web application to track shared expenses and debts.

## Developer workflow

Prerequisite: the .NET 10 SDK.

```sh
dotnet restore duo-due.slnx
dotnet build duo-due.slnx
dotnet test duo-due.slnx
```

The Blazor client restores its pinned frontend libraries from `src/DuoDue.Client/libman.json` during the build. Restored files are ignored by Git and need not be committed.

## PostgreSQL

The API requires `ConnectionStrings__DefaultConnection` and applies pending EF Core migrations at startup by default. Configure the connection string as an environment variable; do not commit credentials. For local development, start a PostgreSQL instance and set the connection string before running the API:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=duodue;Username=postgres;Password=<your-password>"
dotnet run --project src/DuoDue.Api/DuoDue.Api.csproj
```

The initial migration creates participants, expense/settlement history, and the persisted signed debt balance (positive means Effro owes Seb; negative means Seb owes Effro). To create a local database with Docker, run `docker run --name duo-due-postgres -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=duodue -p 5432:5432 -d postgres:17` and set the password in the connection string to `postgres`. If using this server for integration tests, create a separate database with `docker exec duo-due-postgres psql -U postgres -c "CREATE DATABASE duodue_tests;"`.

Integration tests that exercise persistence use a dedicated PostgreSQL database configured by `TEST_DATABASE_CONNECTION_STRING`. Set this variable before running `dotnet test tests/DuoDue.Api.IntegrationTests/DuoDue.Api.IntegrationTests.csproj`; the health test verifies startup migrations and the persistence test verifies reading data in a new context and cleans up its inserted data. Without this variable, the PostgreSQL-dependent test is reported as inconclusive while the remaining tests run normally. For example:

```powershell
$env:TEST_DATABASE_CONNECTION_STRING = "Host=localhost;Port=5432;Database=duodue_tests;Username=postgres;Password=<your-password>"
dotnet test tests/DuoDue.Api.IntegrationTests/DuoDue.Api.IntegrationTests.csproj
```

Run the API and Blazor WebAssembly client in separate terminals:

```sh
 dotnet run --project src/DuoDue.Api/DuoDue.Api.csproj
 dotnet run --project src/DuoDue.Client/DuoDue.Client.csproj
```

## Solution structure

- `src/DuoDue.Domain` contains domain concepts and business rules.
- `src/DuoDue.Application` contains application use cases and depends on Domain.
- `src/DuoDue.Infrastructure` is the persistence and external-service boundary; it depends inward on Application and Domain.
- `src/DuoDue.Api` hosts the backend and composes Application and Infrastructure.
- `src/DuoDue.Client` is the standalone Blazor WebAssembly frontend.
- `tests/DuoDue.Domain.UnitTests` and `tests/DuoDue.Api.IntegrationTests` hold unit and HTTP integration tests.

Shared target framework and compiler settings are in `Directory.Build.props`. The API health endpoint is available at `/health`.
