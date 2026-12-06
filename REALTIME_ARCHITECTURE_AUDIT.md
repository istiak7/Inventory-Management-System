# REALTIME ARCHITECTURE AUDIT

> Audit of the existing Inventory Management System to prepare for real-time (SignalR) updates.
> **This document describes what exists today. It does not propose code changes.**
> Companion documents: `REALTIME_REQUIREMENTS_MATRIX.md`, `SIGNALR_ARCHITECTURE.md`, `SIGNALR_IMPLEMENTATION_PLAN.md`.

---

## 1. The problem in plain words

Right now, when one user changes something, other users do **not** see the change until they refresh the page or wait for a refetch. Examples the user gave:

1. A new **Product** does not show up in another user's Purchase/Sales product search until refresh.
2. A newly created **Purchase** does not show the Approve/Reject buttons or status to the approver until refresh.
3. When a Purchase is **approved/rejected**, other users keep seeing the old status.
4. When **stock, sales, purchases** change, dependent pages (lists, dashboard, low-stock bell) stay stale.

**Why it happens:** the frontend caches server data with TanStack Query and only refreshes it when (a) the same user does a write, or (b) a 60-second freshness timer (`staleTime`) expires. There is **no mechanism to tell other users that something changed**. SignalR fills exactly this gap.

---

## 2. System shape (two separate repositories)

| Part | Location | Stack |
|------|----------|-------|
| **Backend API** | `E:\Inventory-Management-System` | .NET 10 Minimal API, MediatR (CQRS), EF Core + PostgreSQL (Npgsql), FluentValidation, JWT |
| **Frontend SPA** | `E:\Inventory-Management-Frontend\inventory-management-frontend` | React 19, Vite, TypeScript, TanStack Query v5, Zustand, axios, Tailwind/Radix, `sonner` toasts |

They communicate **cross-origin over REST** (frontend dev port 3001/3000 → backend Kestrel `https://localhost:7034`). The frontend is **not** hosted by the backend. CORS is already configured for a credentialed cross-origin client.

---

## 3. Backend architecture

### 3.1 Request pipeline
`Program.cs` builds the app and auto-discovers endpoints by reflection: any class implementing `Shared/IEndpoint.cs` is instantiated (`Activator.CreateInstance`, so a parameterless constructor is required) and its `MapEndpoint` is called. Middleware order: forwarded headers → exception handling → (dev) Swagger → **CORS** → endpoint mapping → HTTPS redirect → **Authentication → Authorization** → rate limiter → controllers → DB migrate/seed → run.

### 3.2 CQRS with MediatR
- **Commands** (writes) live in `Features/<Module>/Command/<Action>/` and use `IBaseRepository<T>` or `AppDbContext` directly.
- **Queries** (reads) live in `Features/<Module>/Queries/<Action>/` and inject `AppDbContext` for `IQueryable`.
- Two pipeline behaviors run on every request (in order): `Shared/ValidationBehaivor.cs` (FluentValidation) and `Shared/CurrentUser/BranchAccessBehavior.cs` (blocks cross-branch access for `IBranchScopedRequest`).
- Every handler returns the unified `Shared/Result.cs` envelope (`IsSuccess, StatusCode, Status, Message, Data`).

### 3.3 Transactions (critical for real-time correctness)
Write handlers follow a **per-handler transaction** pattern:
```
await using var tx = await _dbContext.Database.BeginTransactionAsync(...);
... lock rows, mutate ...
await _dbContext.SaveChangesAsync(...);
await tx.CommitAsync(...);
return Result...;
```
There is **no central commit interceptor**. The `SaveChangesAsync` override in `Database/AppDbContext.cs` runs **before** commit, so it is **not** a safe place to fire "change happened" events. The only safe post-commit point is **right after `tx.CommitAsync()` inside each handler**. Concurrency is protected by Postgres row/advisory locks (`Shared/Extensions/LockExtensions`, e.g. `LockStocksAsync`).

### 3.4 Existing event/notification mechanism (the seam to reuse)
Exactly one MediatR `INotification` exists today:
- `Features/Users/Command/Events/UserRegistrationEvent.cs` — `record ... : INotification`.
- `Features/Users/Command/Events/CreateAuditLogHandler.cs` — `INotificationHandler<UserRegistrationEvent>` that just logs.
- Published in `CreateUserCommandHandler` via `await _mediator.Publish(...)` **after** `SaveChangesAsync`.

MediatR scans a single assembly, so **any new `INotificationHandler` added to this project is auto-registered**. This is the exact template SignalR events will follow.

### 3.5 No real-time / background infrastructure today
Confirmed absent across the solution: SignalR, WebSockets, `BackgroundService`/`IHostedService`, Hangfire, Quartz, outbox pattern, domain-event dispatcher. `Microsoft.AspNetCore.SignalR` is **not** referenced (it ships with ASP.NET Core; only `AddSignalR()` + `MapHub<T>()` are needed to turn it on).

---

## 4. Discovered business modules

Discovered from `Features/` and `Entities/` (not assumed). Status enums/state machines live in `Entities/Common/DomainEnums.cs`.

| Module | Folder | Key write actions | Entities (key FKs) |
|--------|--------|-------------------|--------------------|
| **Products** | `Features/Products` | create/update/delete product & variant | `Product`, `ProductVariant` (no BranchId; full-text `SearchVector`) |
| **Categories** | `Features/Categories` | CRUD category + sub-category | `ProductCategories`, `ProductSubCategories` |
| **Brands** | `Features/Brands` | CRUD | `Brand` |
| **Units of Measure** | `Features/UnitsOfMeasure` | CRUD | `UnitOfMeasure` |
| **Suppliers** | `Features/Suppliers` | CRUD + payment | `Supplier` (BranchId), `SupplierPayment`, `SupplierTransaction` |
| **Customers** | `Features/Customers` | CRUD + payment | `Customer` (BranchId, optional SupplierId link), `CustomerPayment`, `CustomerTransaction` |
| **Purchases** | `Features/Purchases` | create PO, **receive (approve)**, edit, **reject**, **cancel**, delete | `SupplierPurchase` (SupplierId, BranchId), `SupplierPurchaseDetails`, payments, `PurchaseEdit` |
| **Sales** | `Features/Sales` | create, edit, **cancel (void)**, update remarks | `CustomerSale` (CustomerId, BranchId, IdempotencyKey), `SaleDetails`, payments, `SaleEdit` |
| **POS** | `Features/Pos` | create POS sale, hold/delete held, settings | `PosSetting`, `PosHeldSale` (BranchId) |
| **Stock Transfers** | `Features/Transfers` | create, update, **approve**, **reject**, delete | `StockTransfer` (SourceBranchId, DestinationBranchId), `StockTransferDetails` |
| **Stocks/Inventory** | `Features/Stocks`, `Features/Inventory` | read-only (stock mutated by other modules) | `Stock` (BranchId + ProductVariantId unique), `InventoryTransaction` (append-only ledger), `ProductSerial` |
| **Sales Returns** | `Features/SalesReturns` | create, cancel | `SalesReturn` (SaleId, CustomerId, BranchId), `SalesReturnLine` |
| **Purchase Returns** | `Features/PurchaseReturns` | create, cancel | `PurchaseReturn` (PurchaseId, SupplierId, BranchId), lines, serials |
| **Quotations** | `Features/Quotations` | create, update, change status, **convert-to-sale**, delete | `Quotation` (CustomerId, BranchId), `QuotationDetails` |
| **Warranty** | `Features/Warranty` | create, update, **start repair**, **resolve**, **reject**, **deliver**, delete | `WarrantyClaim` (ProductSerialId, SaleDetailsId, CustomerId, BranchId) |
| **Parties (shared)** | `Features/Parties/Shared` | cross-ledger settlement (no endpoints) | `PartyLink`, `PartySettlement` |
| **Branches** | `Features/Branches` | CRUD, branch stock reads | `Branch` (multi-location root) |
| **Office Expense** | `Features/OfficeExpense` | expense + category CRUD | `Expense`, `ExpenseCategory` |
| **Barcodes** | `Features/Barcodes` | generate/assign, label templates, print jobs | `BarcodeSetting` |
| **Dashboard** | `Features/Dashboard` | read-only aggregation | reads Stocks, InventoryTransactions, Sales, Returns, Serials |
| **Reports** | `Features/Reports` | read-only (+ exports) | profit/ledger/expense/payment/stock reports |
| **Data Upload** | `Features/DataUpload` | bulk import | can create products/stock in bulk |
| **Users / Roles / Menu / System Setup** | `Features/Users`, `Roles`, `MenuSetup`, `SystemSetup` | admin/platform | `User` (RoleId, nullable BranchId), `Role`, `Permission`, `AppMenu`, `CompanySetting` |

### 4.1 Where stock actually changes (the real-time hotspots)
`Stock.CurrentStock` is mutated in only these handlers:

| Action | Handler | Effect | Branches touched |
|--------|---------|--------|------------------|
| Purchase received/approved | `Features/Purchases/Command/ReceiveGoods/ReceiveGoodsHandler.cs` | +stock, serials Ordered→InStock, `PurchaseIn` txn | 1 |
| Purchase cancelled | `Features/Purchases/Command/CancelPurchaseOrder/...` | reverses stock + payable | 1 |
| Sale / POS sale created | `Features/Sales/Command/CreateSale/CreateSaleHandler.cs`, `Features/Pos/Command/CreatePosSale/...` | −stock, serials→Sold, `SaleOut` txn | 1 |
| Sale voided | `Features/Sales/Command/CancelSale/...` | restock | 1 |
| Transfer approved | `Features/Transfers/Command/ApproveStockTransfer/ApproveStockTransferHandler.cs` | −source / +dest, serial re-branch | **2** |
| Sales/Purchase return create/cancel | `Features/SalesReturns/...`, `Features/PurchaseReturns/...` | ± stock, `ReturnIn`/`ReturnOut` | 1 |

> Note: creating a Purchase Order or a Stock Transfer does **not** move stock — stock moves only on **receive/approve**.

### 4.2 Approval workflows
Four workflows carry approve/reject-style transitions (the highest-value real-time targets):

| Workflow | Approve | Reject | Other | Stock effect |
|----------|---------|--------|-------|--------------|
| Purchase Order | `receive-purchase-order/{id}` | `reject-purchase-order/{id}` | `cancel-purchase-order/{id}` | stock on receive |
| Stock Transfer | `approve-stock-transfer/{id}` | `reject-stock-transfer/{id}` | create (Draft/Pending) | stock on approve (2 branches) |
| Warranty Claim | `resolve-warranty-claim/{id}` | `reject-warranty-claim/{id}` | start-repair, deliver | may consume replacement serial |
| Quotation | status change / `convert-quotation-to-sale/{id}` | status change | create/update | stock only on convert (routes through CreateSale) |

### 4.3 Hidden cross-module dependency
Approving a **credit purchase** can also mutate a **linked customer's ledger** via `Features/Parties/Shared/CrossLedgerSettlement.cs` (when `Customer.SupplierId` links the same real-world party). So a single purchase approval can affect purchase status **and** stock **and** supplier ledger **and** a customer ledger. Any real-time design must account for this fan-out.

---

## 5. Multi-branch model (the natural real-time boundary)

- `User.BranchId` is **nullable**: `null` = Admin/SuperAdmin (sees all branches); a concrete value = Staff pinned to one branch (enforced in `CreateUserCommandHandler` via `UserAccessRules.CheckBranchAsync`).
- `Database/AppDbContext.cs` applies **EF global query filters by branch** on: Stock, InventoryTransaction, ProductSerial, CustomerSale, CustomerPayment, SupplierPurchase, SupplierPayment, SalesReturn, PurchaseReturn, WarrantyClaim, Quotation. `StockTransfer` is visible if the user's branch is the source **or** destination. Admins (null branch) bypass the filters.
- **Products, Categories, Brands have no `BranchId`** — they are global catalog data shared across all branches.

**Implication:** branch-scoped data maps 1:1 to a **per-branch group**; global catalog data maps to **all clients**. This is the backbone of the group strategy in `SIGNALR_ARCHITECTURE.md`.

---

## 6. Authentication & authorization

- **JWT** issued in `Features/Users/Shared/Services/TokenService.cs`. Claims: `id`, `email`, `username`, `roleId`, `ClaimTypes.Role` (role name), **`branchId`** (empty string = all branches/admin), `jti`, and one `permission` claim per effective permission.
- JWT validation in `Shared/Extensions/DependencyExtensions/JwtAuthentication.cs`. Only an `OnTokenValidated` event is wired (re-checks the user is still active with the same role/branch on every request). **There is no `OnMessageReceived`** — needed later so the hub can read the token from `?access_token=` (browsers cannot set the `Authorization` header on a WebSocket handshake).
- Roles seeded in `Database/DbSeeder.cs`: **Admin** (all perms, null branch), **SuperAdmin** (all perms, independent), **Staff** (limited, one branch). Authorization is menu-action/permission based (`Shared/CurrentUser/*`, `.RequirePermission(...)`, policies `AdminOnly`/`SuperAdminOnly`). SuperAdmin-only menu visibility is enforced in `MenuVisibility.cs`.
- **Takeaway:** SignalR reuses this JWT as-is. In a hub, `Context.User` exposes `id`, `branchId`, and role for server-side group assignment. No new auth system is needed.

---

## 7. Frontend data-fetching patterns

- **Server state = TanStack Query v5.** `queryClient` is a **module-level singleton** (`src/lib/query-client.ts`), already imported by non-React code (`src/lib/auth-session.ts`). → a plain `signalRService` can invalidate queries without React hooks.
- Default query options: `retry: 1`, `refetchOnWindowFocus: false`, **`staleTime: 60_000`** — this 60s window is why cross-user changes lag.
- **Query keys are exported constants per feature** and the app already does **cross-feature invalidation** on mutation success. Examples:
  - `PRODUCTS_QUERY_KEY`, `PRODUCT_SEARCH_QUERY_KEY` (`src/features/products/hooks/*`)
  - `PURCHASE_ORDERS_QUERY_KEY`, `PURCHASE_ORDER_QUERY_KEY` (`src/features/purchases/hooks/usePurchaseOrders.ts`)
  - `SALES_QUERY_KEY`, `SALE_QUERY_KEY` (`src/features/sales/hooks/useSales.ts`)
  - `STOCK_QUERY_KEY`, `BRANCH_STOCK_QUERY_KEY`, `INVENTORY_TX_QUERY_KEY` (`src/features/stock/hooks/useStock.ts`)
  - `DASHBOARD_SUMMARY_QUERY_KEY` (`src/features/dashboard/hooks/useDashboardSummary.ts`)
  - `TRANSFERS_QUERY_KEY` (`src/features/transfers/hooks/useTransfers.ts`)
  - Reusable helper `invalidatePartyQueries(queryClient)` (`src/features/parties/invalidate-party-queries.ts`).
  - Representative fan-out: `src/features/sales/hooks/useCreateSale.ts` `onSuccess` invalidates sales + stock + inventory-tx + product-search + party queries.

  **These exact keys are the integration surface for SignalR** — real-time events will invalidate them, reusing the established convention instead of inventing a new one.
- **Axios** single instance (`src/lib/axios.ts`), base URL from `appConfig.api.baseURL` (`src/config/app.config.js` ← `VITE_API_URL`). JWT stored in `localStorage` (`src/lib/auth-session.ts`, `getToken()`), attached via request interceptor; a 401 triggers a single-flight `/refresh-token` then retry, else redirect to login.
- **Branch scope on the client:** Zustand store `src/store/branch-scope-store.ts` + `src/features/auth/hooks/useWarehouseScope.ts` resolve the effective branch (staff pinned; admins may pin one).
- **Provider mount points:** `src/providers/app-providers.tsx` (inside `QueryClientProvider`) or `src/components/layout/dashboard-layout.tsx` (guaranteed authenticated — cleaner for starting a connection).
- **Notifications:** `sonner` toasts (`toast.*`, mounted once). Bell `src/components/layout/notifications-popover.tsx` already reads dashboard low-stock counts.
- **No existing websocket/polling/SignalR.** `@microsoft/signalr` is not a dependency yet. There is no connection-status UI.

---

## 8. Architectural observations (existing issues, kept separate from proposals)

1. **Freshness gap (the core issue):** cross-user changes are invisible until a manual refetch or the 60s `staleTime`. This is the gap SignalR addresses.
2. **Post-commit is the only safe publish point.** Because transactions are per-handler and `SaveChangesAsync` runs before commit, events must be published after `tx.CommitAsync()` in each handler. There is no shortcut via a global interceptor.
3. **Cross-module fan-out is real.** One purchase approval can change purchase + stock + supplier ledger + (sometimes) customer ledger. Real-time events must mirror this, and the frontend already models it via multi-key invalidation — reuse it.
4. **Branch filters already define the security boundary.** The EF query filters are the authoritative scoping; SignalR groups should mirror them so a staff user never receives another branch's signal.
5. **No delivery guarantees needed.** Since the DB/API remain the source of truth and the client refetches on reconnect, best-effort delivery is acceptable — an outbox is not required (see `SIGNALR_ARCHITECTURE.md` §E).
6. **Hub token transport must be added.** The missing `OnMessageReceived` handler is a required small addition for WebSocket auth.

---

## 9. What this audit concludes

The system is well-suited to a **lightweight, post-commit SignalR layer** that:
- reuses the existing MediatR notification seam (publish after commit),
- mirrors the branch query-filter boundary with per-branch + admin groups,
- reuses the existing JWT for connection auth,
- and on the frontend, reuses the existing TanStack Query keys by invalidating them when a thin "something changed" event arrives.

No rebuild, no new auth, no outbox, no new state-management library. The detailed requirement list, architecture, and phased plan follow in the three companion documents.
