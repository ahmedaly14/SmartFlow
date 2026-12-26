# SmartFlow

Business management and inventory system for small companies: products, warehouses, suppliers,
customers, purchasing, sales, invoicing and financial reporting.

> **Status: work in progress (under construction).**
> This is an active learning project, published early so the code is reviewable. The backend
> compiles and the API surface is in place; the Angular client is still being built out module by
> module. Expect rough edges, and expect the data model to change.

## Repository layout

```
backend/    ASP.NET Core Web API (clean architecture)
frontend/   Angular client (standalone components, Material)
```

### Backend

Four projects, dependencies point inwards only:

| Project | Responsibility |
| --- | --- |
| `SmartFlow.Domain` | Entities, enums, business rules, permission constants |
| `SmartFlow.Application` | Use cases per module (Auth, Catalog, Inventory, Purchasing, Sales, Finance, Insights, MasterData), validation, pipeline behaviours |
| `SmartFlow.Infrastructure` | EF Core + SQL Server, Identity, JWT token service, caching, background jobs |
| `SmartFlow.API` | Controllers, JWT authentication, permission policies, rate limiting, OpenAPI |

Modules in place so far: authentication with refresh tokens and role/permission policies, catalog
(products, categories, units), warehouses and stock, suppliers and customers, purchase orders,
sales orders, invoices and payments, expenses, reports and an audit log.

### Frontend

Angular (standalone components, signals, Material) with a typed API layer, an auth interceptor and
a mock API interceptor so the UI can run without the backend.

## Running it locally

### Backend

```bash
cd backend
dotnet user-secrets set "Jwt:Key" "<48+ random characters>" --project src/SmartFlow.API
dotnet ef database update --project src/SmartFlow.Infrastructure --startup-project src/SmartFlow.API
dotnet run --project src/SmartFlow.API
```

- The default connection string targets SQL Server LocalDB. Point
  `ConnectionStrings:DefaultConnection` at your own instance (or set the
  `ConnectionStrings__DefaultConnection` environment variable) to use another server.
- The signing key must come from user-secrets or the `Jwt__Key` environment variable. Nothing in
  this repository is a real credential.
- Seeded demo accounts (password `Pass123!`): `admin@smartflow.com`, `manager@smartflow.com`,
  `sales@smartflow.com`, `inventory@smartflow.com`, `accountant@smartflow.com`.
- API docs: `/swagger` and `/openapi/v1.json` in Development.

### Frontend

```bash
cd frontend/smartflow-client
npm install
npm start          # http://localhost:4200
```

`src/environments/environment.ts` points the client at `https://localhost:7080/api/v1`. Set
`useMock: true` there to run the UI against the in-memory mock API instead of the backend.

## Tests

```bash
cd backend
dotnet test
```

Domain and application rule tests, plus integration tests that host the API in memory.

## What is not done yet

- The client still needs the purchasing, finance and reporting screens wired to the API.
- Report exports (Excel/PDF) are stubbed.
- No CI pipeline yet.
- The live demo instance runs on an in-memory database with sample data, so it resets on restart.

## License

No license yet - this is a personal portfolio project.
