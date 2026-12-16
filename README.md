# TaskFlow API

![CI](https://github.com/avexxrage/taskflow-api/actions/workflows/ci.yml/badge.svg)
![.NET](https://img.shields.io/badge/.NET-8.0-512BD4)
![License](https://img.shields.io/badge/license-MIT-green)

A REST API for managing tasks, built with **ASP.NET Core 8 Minimal APIs**, **Entity Framework Core** and **SQLite**, with integration tests that run the real HTTP pipeline.

## Features

- Full CRUD for tasks, plus a `PATCH` endpoint to move a task between `Todo`, `InProgress` and `Done`
- Filtering by status and priority, case-insensitive search, sorting and pagination
- `isOverdue` computed on the fly, and a `/stats` endpoint with counts per status
- Input validation that returns standard RFC 7807 `ProblemDetails` responses
- Swagger UI for exploring the API in the browser
- Testable time: the app depends on `TimeProvider`, so tests control the clock instead of waiting for real dates
- 12 integration tests with `WebApplicationFactory` and an isolated in-memory SQLite database per test
- CI on GitHub Actions: build with warnings as errors, `dotnet format` check and tests

## Tech stack

| Area | Choice |
|------|--------|
| Framework | ASP.NET Core 8 Minimal APIs |
| Data access | Entity Framework Core 8 |
| Database | SQLite (indexes on status and due date) |
| Docs | Swashbuckle / OpenAPI |
| Tests | xUnit, `Microsoft.AspNetCore.Mvc.Testing`, `FakeTimeProvider` |
| CI | GitHub Actions |

## Getting started

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/avexxrage/taskflow-api.git
cd taskflow-api
dotnet run --project src/TaskFlow.Api --urls http://localhost:5080
```

Then open http://localhost:5080/swagger. The SQLite database file is created automatically on first run.

## API

| Method | Route | Description |
|--------|-------|-------------|
| `GET` | `/health` | Health check |
| `GET` | `/api/tasks` | List tasks. Query: `status`, `priority`, `search`, `sort` (`dueDate`, `priority`), `page`, `pageSize` |
| `GET` | `/api/tasks/stats` | Counts per status and overdue |
| `GET` | `/api/tasks/{id}` | Get one task |
| `POST` | `/api/tasks` | Create a task |
| `PUT` | `/api/tasks/{id}` | Replace a task |
| `PATCH` | `/api/tasks/{id}/status` | Change only the status |
| `DELETE` | `/api/tasks/{id}` | Delete a task |

Example:

```bash
curl -X POST http://localhost:5080/api/tasks \
  -H "Content-Type: application/json" \
  -d '{"title":"Ship portfolio project","priority":"High","dueDate":"2026-12-20"}'
```

```json
{
  "id": 1,
  "title": "Ship portfolio project",
  "description": null,
  "priority": "High",
  "status": "Todo",
  "dueDate": "2026-12-20",
  "isOverdue": false,
  "createdAt": "2026-12-15T23:46:17.63Z",
  "updatedAt": "2026-12-15T23:46:17.63Z"
}
```

A ready-to-use request collection lives in [`TaskFlow.Api.http`](src/TaskFlow.Api/TaskFlow.Api.http) (works in Visual Studio, Rider and VS Code REST Client).

## Project structure

```text
src/TaskFlow.Api/
├── Data/AppDbContext.cs        # EF Core model, enum-to-string and UTC conversions, indexes
├── Endpoints/TaskEndpoints.cs  # route group with all task endpoints and validation
├── Models/                     # entity and request/response DTOs
└── Program.cs                  # DI, JSON options, Swagger, ProblemDetails
tests/TaskFlow.Api.Tests/
├── TaskFlowFactory.cs          # boots the API with in-memory SQLite and a fake clock
└── TaskEndpointsTests.cs       # end-to-end HTTP tests
```

## Running the tests

```bash
dotnet test
```

## Roadmap

- JWT authentication and per-user tasks
- EF Core migrations and a PostgreSQL option via Docker Compose
- Tags and subtasks

## License

MIT
