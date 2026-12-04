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
