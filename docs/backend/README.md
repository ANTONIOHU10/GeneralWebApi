# Backend

The API of Accordo: .NET 9, SQL Server, Redis and RabbitMQ. In production it also serves the built Angular site.

## Technology

| For | Used |
|---|---|
| Web API | ASP.NET Core 9, API versioning, Scalar for the interactive documentation |
| Requests | MediatR (commands and queries), FluentValidation, AutoMapper |
| Data | Entity Framework Core 9 with SQL Server and migrations |
| Cache | Redis, only for a few lists and reports. Without it the API still works |
| Messages and email | MassTransit with RabbitMQ (can be switched off), MailKit, an outbox table |
| Files | ClosedXML and CsvHelper for import and export |
| Login | JWT with refresh tokens, optional two-factor authentication, API keys for other systems |
| Logs | Serilog to the console |
| Tests | xUnit, Moq, FluentAssertions, Testcontainers |

## Structure

```
src/
├── 1-Presentation/    WebApi (controllers, middleware, Program.cs), Contracts
├── 2-Application/     Features (commands, queries, handlers), services, DTOs
├── 3-Domain/          entities, enums, constants
├── 4-Infrastructure/  Integration (EF Core), Identity, Caching, Email, messaging, files, HTTP client, logging
├── 5-Shared/          common helpers
└── test/              unit and integration tests
```

A request goes from the controller to a MediatR handler, an application service, a repository and the `ApplicationDbContext`.

The layers follow the idea of Clean Architecture, but not strictly: the application layer uses the repositories and the EF Core project directly. This keeps the code smaller, but ties it to EF Core.

Commands and queries are separate classes, but they use the same database and the same model.

## Background work

Hosted services, without a scheduler library:

- `ContractReminderWorker` and `ChecklistReminderWorker` look every hour for reminders that are due, and send each one once.
- `OutboxWorker` sends the emails that were saved together with a business change, so that none is lost when the email server does not answer.

## Security

- Every endpoint requires a login unless it is marked with `[AllowAnonymous]`. An integration test checks the roles of the endpoints.
- Three fixed roles: Admin, Manager and User, with the policies `AdminOnly`, `ManagerOrAdmin`, `UserOrAdmin` and `AllRoles`. The roles and permissions stored in the database are not checked by any endpoint yet (see the [roadmap](../ROADMAP.md)).
- Requests are limited for each user or address, with a stricter limit where a password or a code can be guessed.
- Changes are written to an audit log.

## Start

Needs the .NET 9 SDK and SQL Server on `localhost:1433`. Redis and RabbitMQ are in `docker-compose.yml`.

```bash
cd GeneralWebApi/Backend
dotnet run --project src/1-Presentation/GeneralWebApi.WebApi/GeneralWebApi.csproj --launch-profile Accordo-Test
```

The migrations are applied at the start. The documentation of the API is at `https://localhost:7297/scalar/v1`.

| Profile | For |
|---|---|
| `Accordo-Test` | development |
| `Accordo-Demo` | demonstrations, with an invented company in a database of its own |
| `Accordo-Perf` | measuring the speed with 10,000 employees, see `perf/measure.mjs` |

Tests: `dotnet test src/test/GeneralWebApi.UnitTests`. The integration tests need Docker, see the [test plan](TEST_PLAN.md). For servers see the [deployment guide](Deployment_Guide.md).

## Conventions

- **Error responses**: in `ApiResponse<T>`, `error` is a short classification for logs and developers, and `message` is the detailed text shown to users. The frontend displays `message` first and falls back to `error`.
- **Email**: set `Email:Enabled` to `false` to run without SMTP. For development, use a Mailtrap inbox.
