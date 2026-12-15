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

## Email verification (OTP + link)
New users get an email with a 6-digit code and a one-time link. By default the email is printed in the terminal
(console mode). For real email set `NEXTIN_SMTP_HOST`, `NEXTIN_SMTP_PORT` (587), `NEXTIN_SMTP_USER`,
`NEXTIN_SMTP_PASS`, `NEXTIN_SMTP_FROM` before running with `--server`.

| Route | Purpose |
|---|---|
| `POST /api/users` | creates the user and sends the verification email |
| `POST /api/users/{id}/verification/send` | (re)send code and link (60 s cooldown) |
| `POST /api/users/{id}/verification/verify` | body `{"otp":"123456"}` |
| `GET  /verify?token=...` | the link from the email; `GET /verify` alone shows the OTP form |
| `GET  /api/users/{id}/verification` | status (verified / pending) |

Rules: code and link expire after 10 minutes, 5 wrong tries lock the code, only SHA-256 hashes are stored,
a resend invalidates the old code. Files: `Services/VerificationService.cs`, `Services/IEmailSender.cs`,
`Data/VerificationRepository.cs`, `Models/VerificationRecord.cs`, table `email_verifications` in `schema.sql`,
tests in `NextinGrc.Tests/VerificationTests.cs`.

## Login (username + password, then an emailed code)
1. `POST /api/auth/signup` with `{"userId":"USR_013","username":"sara","password":"at-least-8"}`. The SAP user must already exist. A verification code and link are emailed.
2. Verify the email (the code on `/verify`, or the link in the email). Until then login is refused with 403.
3. `POST /api/auth/login` with `{"username":"sara","password":"..."}`. The password is checked and a 6-digit login code is emailed.
4. `POST /api/auth/login/verify` with `{"username":"sara","otp":"123456"}`. This sets an HttpOnly session cookie (8 hours).

Pages: `/signup`, `/login`, `/logout`. The dashboard and all other `/api` routes require the session cookie: without it, the dashboard redirects to `/login` and the API returns 401.
Passwords are stored as PBKDF2-SHA256 hashes (210,000 iterations, random salt). Codes and session tokens are stored only as SHA-256 hashes. Login codes expire after 10 minutes and lock after 5 wrong tries. Email goes out through the same SMTP settings as above (console mode prints it in the terminal).
Files: `Services/AuthService.cs`, `Services/PasswordHasher.cs`, `Data/AuthRepository.cs`, `Web/AuthPages.cs`, tests in `NextinGrc.Tests/AuthTests.cs`.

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
