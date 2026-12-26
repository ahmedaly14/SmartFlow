# SmartFlow API (ASP.NET Core 10)

Clean Architecture, CQRS with MediatR, EF Core 10 on SQL Server, ASP.NET Core Identity with JWT access tokens and rotating refresh tokens,
permission-based authorization, Redis cache, SignalR notifications, Hangfire jobs, Serilog, FluentValidation, xUnit tests.

    src/SmartFlow.Domain          entities and business rules (stock, orders, invoices) - no dependencies
    src/SmartFlow.Application     use cases (commands/queries), validators, pipeline behaviors, interfaces
    src/SmartFlow.Infrastructure  EF Core, Identity, JWT, Redis, SignalR hub, Hangfire jobs, seeding
    src/SmartFlow.API             controllers (/api/v1), middleware, Program.cs
    tests/                        Domain.Tests (rules), Application.Tests (handlers, in-memory DB), IntegrationTests (real HTTP pipeline)

## Run it
    cd backend
    dotnet restore
    dotnet tool install --global dotnet-ef                       # once
    dotnet ef migrations add InitialCreate -p src/SmartFlow.Infrastructure -s src/SmartFlow.API -o Persistence/Migrations
    dotnet run --project src/SmartFlow.API --launch-profile https
Open https://localhost:7080/swagger. The database is created on first start (migrations are applied automatically; if you skip the
`migrations add` step the schema is created directly, which is fine for a first try). Development mode seeds roles, permissions and demo data.

Demo accounts (password `Pass123!`): admin@ , manager@ , sales@ , inventory@ , accountant@ `smartflow.com`.
In Swagger: call `POST /api/v1/auth/login`, paste `accessToken` into the bar at the top, then try any endpoint.
`SmartFlow.API.http` has the same calls for the Visual Studio HTTP editor.

Connection string: `ConnectionStrings:DefaultConnection` (default is local SQL Server with Windows authentication; for LocalDB use
`Server=(localdb)\\MSSQLLocalDB;Database=SmartFlowDb;Trusted_Connection=True;TrustServerCertificate=True`).
Secrets: `dotnet user-secrets set "Jwt:Key" "<48+ random chars>" --project src/SmartFlow.API`. The checked-in development key is for local use only.
Redis is optional: set `ConnectionStrings:Redis` (e.g. `localhost:6379`), otherwise an in-memory cache is used.

## Tests
    dotnet test
Integration tests start the real API on the in-memory provider (no SQL Server needed).

## Docker
    set SA_PASSWORD=YourStrong!Passw0rd   &&   set JWT_KEY=<48+ random chars>
    docker compose up --build             # from the repo root; API on http://localhost:8080
Add your Angular origin to `Cors:Origins`, and point the client's `environment.ts` at the API (`useMock: false`).

## Design decisions worth knowing
- Authorization is enforced here, per endpoint (`[HasPermission("products.write")]`); permissions live in the database and ride in the JWT. Default policy: deny.
- Stock: `Available = Quantity - Reserved`. A sales order reserves stock when it is created (409 if not enough); confirmation creates the invoice;
  paying it in full completes the order and ships the reserved goods. Every movement writes an immutable `StockTransaction`.
- Concurrency: `WarehouseStock.RowVersion` (SQL Server rowversion) plus transactions; a lost race returns 409.
- Idempotency: POSTs carrying an `Idempotency-Key` header replay the first response instead of running twice (not applied to /auth).
- Refresh tokens are stored as SHA-256 hashes, rotated on every use, and reuse of a spent token revokes all of the user's sessions.
- Every change to a business entity writes an `AuditLog` row (who, what, when, old/new values). Deletes are soft deletes.
- Orders and invoices get numbers from a row count (`PO-1001`...). A unique index guards against the rare race; swap for a SQL sequence if you need gap-free numbering.
- A payment settles exactly one invoice (the plan's `PaymentAllocations` table is not modelled). MediatR is pinned to 12.x and mapping is done with
  EF projections, so AutoMapper is not needed.
