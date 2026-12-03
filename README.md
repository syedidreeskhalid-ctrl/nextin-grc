# Nextin: SAP GRC Risk Platform (C# / .NET 10)

Database-backed, object-oriented SoD (Segregation of Duties) risk platform.
C# 14 on .NET 10, SQLite through Microsoft.Data.Sqlite, ASP.NET Core minimal API, xUnit tests.

## Requirements
- .NET 10 SDK (https://dotnet.microsoft.com/download)

## Run
```
dotnet restore
dotnet run --project NextinGrc                 # terminal demo (creates nextin_grc.db)
dotnet run --project NextinGrc -- --reset      # rebuild the database from the sample data
dotnet run --project NextinGrc -- --server     # dashboard at http://localhost:5000
dotnet test                                    # unit and API tests (in-memory database)
```

## Layout
```
NextinGrc/
  Core/       exception hierarchy (GrcException, NotFound, Validation, Duplicate)
  Models/     Entity (abstract), User, Role, TCode, SoDRule, RiskAssessment, enums
  Data/       Database, DbSession, repositories (the only code that contains SQL), schema.sql
  Engines/    GraphEngine (BFS, DFS, weighted A*), RiskEngine, RemediationStrategy + 4 subclasses
  Services/   GrcService (facade), SeedData (sample SAP data)
  Web/        ASP.NET Core endpoints and dashboard.html
  Program.cs  entry point
  Demo.cs     terminal walkthrough
NextinGrc.Tests/
  GrcTests.cs xUnit tests
```

## OOP concepts
| Concept | Where |
|---|---|
| Abstraction | `Entity`, `BaseRepository<T>`, `RemediationStrategy` (abstract classes) |
| Inheritance | `User`, `Role`, `TCode`, `SoDRule` : `Entity`; repositories : `BaseRepository<T>` |
| Encapsulation | private fields with read-only properties in the models |
| Polymorphism | `ToDict()` overridden by every entity; `Reduction` overridden by each strategy |
| Design patterns | Repository, Strategy (remediation), Facade (`GrcService`), Dependency Injection (`Database` is passed in) |
| Custom exceptions | `NotFoundException` (404), `ValidationException` (400), `DuplicateException` (409) |

## Database
`Data/schema.sql` defines 12 tables, 4 views (including `v_sod_conflicts`, the pure-SQL SoD check), 2 triggers
(audit log on role assignment and revocation), constraints, indexes and foreign keys with ON DELETE CASCADE.
