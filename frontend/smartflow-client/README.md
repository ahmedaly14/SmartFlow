# SmartFlow client (Angular 22)

Standalone components, Signals, lazy routes, Angular Material, JWT + refresh-token interceptor, EN/AR with RTL.

## Run
    npm install
    ng serve            # http://localhost:4200

Runs against a built-in mock API (`environment.useMock = true`). Demo password for every account: `Pass123!`

| Email | Role |
|---|---|
| admin@smartflow.com | Admin (everything) |
| manager@smartflow.com | Manager (approves purchase and sales orders) |
| sales@smartflow.com | Sales employee |
| inventory@smartflow.com | Inventory employee (receives goods, adjusts stock) |
| accountant@smartflow.com | Accountant |

## Connect the real backend
1. `src/environments/environment.ts` -> `useMock: false`, `apiUrl: 'https://localhost:<port>/api/v1'`, `hubUrl: 'https://localhost:<port>/hubs/notifications'`.
2. Enable CORS for `http://localhost:4200` (with credentials for SignalR).

## API contract the UI expects
- Lists: `GET /{resource}?pageNumber&pageSize&search&sortBy&sortDir` -> `{ items, pageNumber, pageSize, totalCount, totalPages }`
- Errors: ProblemDetails; validation as `errors: { field: [messages] }` (400/422) is shown on the field. 403/409 show a toast.
- Auth: `POST auth/login {email,password}` and `auth/refresh {refreshToken}` -> `{ accessToken, refreshToken, expiresAt, user: { id, fullName, email, roles[], permissions[] } }`; `POST auth/logout`.
  Permissions are strings like `products.read`, `products.write`, `purchasing.approve`, `purchasing.receive`, `sales.approve` (`*` = all).
- Every POST carries an `Idempotency-Key` header: honour it on order, payment and stock endpoints.
- Resources (CRUD): products, categories, units, warehouses, suppliers, customers, expenses. Read-only: invoices, users, audit-logs. Payments: GET + POST.
- Orders: `purchase-orders` (+ `/submit /approve /reject /receive {warehouseId}`), `sales-orders` (+ `/confirm /cancel`).
  Create body: `{ supplierId|customerId, discountPercent, taxPercent, lines: [{ productId, quantity, unitCost|unitPrice }] }`; list rows need `partnerName`.
- Inventory: `GET inventory/stock` (`warehouseId`, `lowOnly`), `POST inventory/adjustments`, `POST inventory/transfers`.
- Others: `GET dashboard`, `GET reports/sales?from&to`, `GET reports/inventory`, `GET notifications`, `POST notifications/{id}/read`, `POST notifications/read-all`.
  Exact response shapes are in `src/app/core/mock.interceptor.ts` and `src/app/features/*.ts`.

Hiding buttons by permission is only UX. The API must enforce authorization on every endpoint.

## Layout
    core/      auth, http interceptors + guards, i18n (EN/AR), api client, notifications (SignalR), mock API
    shared/    config-driven CRUD page, form/confirm dialogs, stock bar
    features/  configs (resource definitions), dashboard, orders, inventory, reports, login, shell
