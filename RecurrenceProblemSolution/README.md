# RecurrenceProblemSolution

Lightweight console application to manage caregiver scheduled tasks, detect date & time conflicts, and resolve overlapping tasks by trimming, splitting, or deleting existing tasks before inserting new ones into PostgreSQL.

## Quick start

Prerequisites
- .NET 8 SDK
- PostgreSQL server

Build & run
1. Restore packages and build:

```
dotnet restore
dotnet build
```

2. Run the console app (from repository root):

```
dotnet run --project RecurrenceProblemSolution
```

Configuration
- The example connection string is in `Program.cs` as the `connString` variable. Update it to point at your PostgreSQL instance.
- For production use, move the connection string to configuration (e.g. `appsettings.json` or environment variables) and use `Microsoft.Extensions.Configuration`.

Required NuGet packages (example)
- `Npgsql` or `Npgsql.EntityFrameworkCore.PostgreSQL` (for PostgreSQL connectivity)
- `IntervalTree` (used for date-range queries)

If a package is missing run e.g.: 
```
dotnet add RecurrenceProblemSolution package Npgsql
dotnet add RecurrenceProblemSolution package IntervalTree
```

> Note: The project file currently references `Npgsql.EntityFrameworkCore.PostgreSQL` and `RangeTree`. If you rely on `IntervalTree`, add it explicitly.

## Project layout

- `RecurrenceProblemSolution/Program.cs` — Console entrypoint. Prompts for caregiver id, lists materialized per-day tasks, optionally inserts a new task and resolves conflicts.
- `RecurrenceProblemSolution/Models/TaskInterval.cs` — POCO representing a scheduled task (date range + daily time range).
- `RecurrenceProblemSolution/Data/TaskRepository.cs` — Database access layer. Key methods:
  - `GetTasksForCaregiver(int caregiverId)`
  - `GetTasksMaterialized(DateTime startDate, DateTime endDate, int caregiverId)` — materializes multi-day tasks into per-day entries
  - `InsertTask`, `DeleteTask`, `UpdateTaskStartTime`, `UpdateTaskEndTime`
- `RecurrenceProblemSolution/Services/IntervalService.cs` — Builds an interval tree for date-range queries and checks time-of-day overlaps (handles midnight-wrap cases).
  - `LoadTasksIntoIntervalTree(int caregiverId)`
  - `GetTimeConflicts(TaskInterval newTask)`
  - `IntervalsOverlap(...)`
- `RecurrenceProblemSolution/Services/ConflictHandler.cs` — Resolves overlapping tasks and persists changes. Key method: `HandleConflictsAndInsert(TaskInterval newTask, List<TaskInterval> conflicts)`.

## Database schema (PostgreSQL)

Example `Task` table used by the repository:

```sql
CREATE TABLE Task (
  id SERIAL PRIMARY KEY,
  caregiverid INTEGER NOT NULL,
  caregivername TEXT,
  start_date DATE NOT NULL,
  end_date DATE NOT NULL,
  start_time TIME NOT NULL,
  end_time TIME NOT NULL
);

-- Optional index to speed queries by caregiver and dates
CREATE INDEX idx_task_caregiver_dates ON Task (caregiverid, start_date, end_date);
```

## Design notes & behavior

- Date range queries use an in-memory interval tree. When adding tasks to the tree the code uses `[startDate, endDate + 1 day)` semantics so that `endDate` is inclusive in the original data but the interval tree receives an exclusive end.
- `GetTasksMaterialized` converts multi-day tasks into one `TaskInterval` per calendar day for easier day-by-day processing.
- Time-of-day overlap detection handles wrap-around (e.g. `22:00 -> 02:00`) by converting times to minutes and extending the end minute value by 1440 when the interval wraps past midnight.

## Limitations & TODO

- Connection string is hard-coded in `Program.cs` for demo purposes. Move it to configuration or environment variables.
- Add unit tests for `IntervalService.IntervalsOverlap` (including wrap-around cases) and `ConflictHandler.HandleConflictsAndInsert`.
- Add better error handling and structured logging (use `Microsoft.Extensions.Logging`).
- Consider integration tests using a disposable PostgreSQL instance (Docker/testcontainers).
- Review NuGet references and keep packages explicit in the project file.

## Generating XML documentation

To produce XML docs add or enable the following in the project file (`.csproj`):

```xml
<PropertyGroup>
  <GenerateDocumentationFile>true</GenerateDocumentationFile>
  <DocumentationFile>bin\$(Configuration)\$(TargetFramework)\RecurrenceProblemSolution.xml</DocumentationFile>
</PropertyGroup>
```

Then build the project to emit `RecurrenceProblemSolution.xml` alongside the binaries.

