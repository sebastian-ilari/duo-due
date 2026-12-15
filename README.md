# duo-due

An Android mobile application to track shared expenses and debts between two users.

## Developer workflow

Prerequisite: the .NET 11 SDK.

```sh
dotnet restore duo-due.slnx
dotnet build duo-due.slnx
dotnet test duo-due.slnx
```

The Blazor client restores its pinned frontend libraries from `src/DuoDue.Client/libman.json` during the build. Restored files are ignored by Git and need not be committed.

Run the API and Blazor WebAssembly client in separate terminals:

```sh
export ConnectionStrings__PostgreSql="Host=localhost;Database=duo_due;Username=postgres;Password=postgres"
dotnet run --project src/DuoDue.Api/DuoDue.Api.csproj
dotnet run --project src/DuoDue.Client/DuoDue.Client.csproj
```

The API requires the `ConnectionStrings:PostgreSql` setting. Configure it using the
`ConnectionStrings__PostgreSql` environment variable (use the platform's equivalent
syntax on Windows). In Development, the API applies pending EF Core migrations at
startup. Production deployments should apply migrations explicitly before starting
the API. Install the EF Core CLI once, then use the API as the startup project and
Infrastructure as the target project:

```sh
dotnet tool install --global dotnet-ef --version 10.0.15
dotnet ef database update --project src/DuoDue.Infrastructure/DuoDue.Infrastructure.csproj --startup-project src/DuoDue.Api/DuoDue.Api.csproj
```

The PostgreSQL integration tests use Testcontainers and require a running Docker
engine. They create an isolated PostgreSQL container, apply the migrations, and
verify that ledger history and the current debt snapshot survive across new
dependency-injection scopes.

## Solution structure

- `src/DuoDue.Domain` contains domain concepts and business rules.
- `src/DuoDue.Application` contains application use cases and depends on Domain.
- `src/DuoDue.Infrastructure` is the persistence and external-service boundary; it depends inward on Application and Domain.
- `src/DuoDue.Api` hosts the backend and composes Application and Infrastructure.
- `src/DuoDue.Client` is the standalone Blazor WebAssembly frontend.
- `tests/DuoDue.Domain.UnitTests` and `tests/DuoDue.Api.IntegrationTests` hold unit and HTTP integration tests.

Shared target framework and compiler settings are in `Directory.Build.props`. The API health endpoint is available at `/health`.
