# SIGNALR IMPLEMENTATION PLAN

> Ordered, phased plan to add real-time updates. Each phase is independently shippable and testable.
> Companion to `REALTIME_ARCHITECTURE_AUDIT.md`, `REALTIME_REQUIREMENTS_MATRIX.md`, `SIGNALR_ARCHITECTURE.md`.
> **No code is written by this document.** It is the build plan for a later, separately-approved step.

---

## Repos & packages

| | Backend `E:\Inventory-Management-System` | Frontend `E:\Inventory-Management-Frontend\inventory-management-frontend` |
|--|------------------------------------------|---------------------------------------------------------------------------|
| New dependency | **none** — `Microsoft.AspNetCore.SignalR` ships with ASP.NET Core | **`@microsoft/signalr`** (add) |
| Config | ensure frontend origin is in `AllowedOrigins` (already true for dev) | hub URL derived from existing `appConfig.api.baseURL` — no new env var |

Ordering principle: **infrastructure first, then by business pain** (Products → Purchase/Approval → Stock → Sales/Transfers → the rest). Each later phase only adds event producers/consumers; the Phase 1 plumbing is reused unchanged.

---

## Phase 1 — Infrastructure & connection (no business events)

**Goal:** an authenticated client opens a hub connection, lands in the correct group, and survives a network drop — with zero business events yet. Proves the plumbing before any feature depends on it.

**Backend files**
- `Program.cs` — add `builder.Services.AddSignalR();` and, in the pipeline **after** `UseAuthentication()`/`UseAuthorization()`, `app.MapHub<InventoryHub>("/hubs/inventory");`.
- `Features/Realtime/InventoryHub.cs` *(new)* — `[Authorize]` hub; `OnConnectedAsync` assigns `catalog` + (`admins` or `branch-{id}`) from JWT claims. No DB, no business logic.
- `Shared/Extensions/DependencyExtensions/JwtAuthentication.cs` — append `OnMessageReceived` to the existing `JwtBearerEvents` (read `?access_token=` for `/hubs` paths). Keep `OnTokenValidated`.
- *(optional)* `Features/Realtime/RealtimeEvents.cs` *(new)* — define the thin `INotification` records now (used from Phase 2 on).

**Frontend files**
- `package.json` — add `@microsoft/signalr`.
- `src/lib/signalr/signalr-service.ts` *(new)* — build the connection (`accessTokenFactory: () => getToken() ?? ''`, `withAutomaticReconnect()`), `startRealtime()`/`stopRealtime()`, and `onreconnecting/onreconnected/onclose` handlers driving a connection-state value. No event handlers yet.
- `src/providers/signalr-provider.tsx` *(new)* — start on `isLoggedIn()`, stop on logout; expose connection state via context.
- `src/components/layout/dashboard-layout.tsx` — mount `<SignalRProvider>`.
- `src/components/layout/topbar.tsx` (or `top-navbar.tsx`) — connection-state badge next to `notifications-popover.tsx`.

**Events:** none.

**Acceptance criteria**
- A logged-in Staff user connects and is in `catalog` + `branch-{their branch}`; an Admin is in `catalog` + `admins` (verify via server logs).
- Connecting without a token (or with an expired/deactivated-user token) is rejected (401).
- Killing the network and restoring it auto-reconnects; the badge reflects Connected → Reconnecting → Connected.

**Risks**
- Hub token transport: if `OnMessageReceived` isn't wired, the WebSocket handshake 401s. Verify with a browser dev-tools WS frame.
- CORS credentials: confirm the frontend origin is in `AllowedOrigins` and `AllowCredentials()` is active (it is).
- Pipeline order: `MapHub` must be after auth middleware.

---

## Phase 2 — Catalog (Product) events *(fixes pain #1)*

**Goal:** a product created/updated/deleted by one user appears in another user's Purchase/Sales/POS search without refresh.

**Backend**
- Publish `CatalogChanged` after commit in `Features/Products/Command/{CreateProducts,UpdateProducts,DeleteProducts,CreateProductVariants,UpdateProductVariants,DeleteProductVariants}` handlers.
- `Features/Realtime/Handlers/CatalogChangedHandler.cs` *(new)* — `INotificationHandler<CatalogChanged>` → `IHubContext.Clients.Group("catalog").SendAsync("CatalogChanged", ...)`.

**Frontend**
- `src/lib/signalr/signalr-service.ts` — `connection.on('CatalogChanged', …)` → invalidate `PRODUCTS_QUERY_KEY` + `PRODUCT_SEARCH_QUERY_KEY` (import the real constants from `src/features/products/hooks/*`).

**Events:** `CatalogChanged`. **APIs/UI affected:** `/get-all-products`, `/search-products`; product lists, Purchase/Sales/POS product search.

**Acceptance:** User A creates a product; User B (already on the Purchase page) finds it in search without reloading.

**Risks:** search uses a Postgres full-text `SearchVector` kept in sync in `SaveChangesAsync` — confirm the refetch returns the new row (it will, because the event fires post-commit).

---

## Phase 3 — Purchase + approval workflow *(fixes pains #2, #3)*

**Goal:** approvers see new pending POs instantly; everyone sees status flips on approve/reject/cancel.

**Backend**
- Publish `PurchaseChanged` after commit in `CreatePurchaseOrder`, `ReceiveGoods`, `RejectPurchaseOrder`, `CancelPurchaseOrder`.
- On receive/cancel (stock moved), **also** publish `StockChanged` per affected variant (shared with Phase 4).
- `Features/Realtime/Handlers/PurchaseChangedHandler.cs` *(new)* → `Clients.Groups($"branch-{BranchId}", "admins")`.

**Frontend**
- `connection.on('PurchaseChanged', …)` → invalidate `PURCHASE_ORDERS_QUERY_KEY`, `PURCHASE_ORDER_QUERY_KEY`, `DASHBOARD_SUMMARY_QUERY_KEY`; optional `sonner` toast for new pending POs / status changes.

**Events:** `PurchaseChanged` (+ `StockChanged`). **UI:** pending PO list, PO detail status, Approve/Reject buttons (already permission-gated), dashboard.

**Acceptance:** User A creates a PO; approver User B sees it in the pending list with Approve/Reject (no refresh). User B approves; creator User A sees Approved and updated stock without refresh.

**Risks:** approving a credit PO also touches supplier/customer ledgers via `CrossLedgerSettlement` — include `invalidatePartyQueries` in the `PurchaseChanged` client handler so ledgers refresh too.

---

## Phase 4 — Inventory / stock + low-stock alerts

**Goal:** every stock change is reflected on stock pages, branch stock, inventory transactions, and the dashboard; low-stock crossings hit the bell.

**Backend**
- Publish `StockChanged` after commit from all five stock-mutating handlers: `ReceiveGoods`, `CreateSale`, `CreatePosSale`, `ApproveStockTransfer`, Sales/Purchase Returns. (Receive/transfer/sale handlers added in their own phases also emit this — centralize via a small helper to avoid duplication.)
- Emit `LowStockAlert` when a decrement crosses the configured threshold.
- `Features/Realtime/Handlers/{StockChangedHandler,LowStockAlertHandler}.cs` *(new)* → `Clients.Groups($"branch-{BranchId}", "admins")`.

**Frontend**
- `connection.on('StockChanged', …)` → invalidate `STOCK_QUERY_KEY`, `BRANCH_STOCK_QUERY_KEY`, `INVENTORY_TX_QUERY_KEY`, `DASHBOARD_SUMMARY_QUERY_KEY`.
- `connection.on('LowStockAlert', …)` → refresh `notifications-popover.tsx` bell; optional toast.

**Events:** `StockChanged`, `LowStockAlert`. **UI:** stock lists, branch stock, inventory transactions, dashboard, bell.

**Acceptance:** a sale/receive/transfer in one session updates another user's stock page and dashboard valuation live; a decrement below threshold increments the bell badge.

**Risks:** high-frequency POS could emit many `StockChanged` events — acceptable (tiny payloads, idempotent invalidation). If ever noisy, debounce client-side invalidation.

---

## Phase 5 — Sales / POS / Returns / Transfers

**Goal:** sales, voids, returns, and two-branch transfers propagate to lists, stock, ledgers, and dashboard.

**Backend**
- `SaleChanged` after commit in `CreateSale`, `CreatePosSale`, `EditSale`, `CancelSale` (+ `StockChanged`).
- `TransferChanged` after commit in `CreateStockTransfer`, `ApproveStockTransfer`, `RejectStockTransfer`; **approve emits `StockChanged` for both branches** and routes `TransferChanged` to `Clients.Groups($"branch-{src}", $"branch-{dst}", "admins")`.
- Returns (`SalesReturns`, `PurchaseReturns`) emit `StockChanged` + `PartyChanged`.
- `Features/Realtime/Handlers/{SaleChangedHandler,TransferChangedHandler}.cs` *(new)*.

**Frontend**
- `connection.on('SaleChanged', …)` → invalidate `SALES_QUERY_KEY`, `SALE_QUERY_KEY`, stock + dashboard keys, `invalidatePartyQueries`.
- `connection.on('TransferChanged', …)` → invalidate `TRANSFERS_QUERY_KEY`, stock/branch-stock/inventory-tx.

**Events:** `SaleChanged`, `TransferChanged` (+ `StockChanged`, `PartyChanged`). **UI:** sales list, transfers list, stock (both branches), customer/supplier ledgers, dashboard.

**Acceptance:** a transfer approval updates **both** source and destination branches' stock views live; a sale updates the sales list, stock, and customer ledger for other users.

**Risks:** two-branch routing — verify a destination-branch staff user receives the event (they're in `branch-{dst}`).

---

## Phase 6 — Quotations, Warranty, Parties/payments, Dashboard polish

**Goal:** remaining medium/low-priority modules and UX finishing.

**Backend**
- `QuotationChanged` (status change; convert-to-sale additionally emits `SaleChanged` + `StockChanged`).
- `WarrantyChanged` (start/resolve/reject/deliver).
- `PartyChanged` (supplier/customer create/update, `CreateSupplierPayment`, `CreateCustomerPayment`).
- Corresponding notification handlers → `Clients.Groups($"branch-{id}", "admins")`.

**Frontend**
- Wire the matching `.on(...)` invalidations (quotation, warranty, party keys via `invalidatePartyQueries`).
- Finalize connection-state UX; optionally enrich the bell with live low-stock + pending-approval counts.

**Events:** `QuotationChanged`, `WarrantyChanged`, `PartyChanged`. **UI:** quotation list, warranty list/detail, party dropdowns/ledgers/accounts, dashboard, bell.

**Acceptance:** a new customer appears in another user's sale customer-dropdown without refresh; a posted payment updates the ledger live.

**Risks:** low; these are lower-frequency flows.

---

## Testing strategy

### Unit tests (backend)
- **Group assignment:** given claims (Staff with `branchId`, Admin/SuperAdmin with empty `branchId`), `OnConnectedAsync` adds the expected groups. (Mock `IGroupManager`.)
- **Notification routing:** each `INotificationHandler` sends to the expected group(s) with the expected thin payload. (Mock `IHubContext<InventoryHub>` → `Clients.Groups/Group`.)
- **Publish-after-commit:** handler-level test asserting the notification is published only after a successful commit (and not on a rolled-back transaction).

### Integration tests (backend)
- `WebApplicationFactory` test server: connect a real `HubConnection` with a JWT via `?access_token=`, perform a write through the REST handler, and assert the client receives the event.
- **Unauthorized connect:** no token / expired token / deactivated user → connection rejected.
- **Branch isolation:** a Staff user in branch A does **not** receive a `StockChanged` for branch B; an Admin receives both.
- **Two-branch transfer:** destination-branch client receives `TransferChanged`/`StockChanged`.

### Manual end-to-end (two browsers/tabs, different roles)
- Product create → appears in another user's search without refresh (pain #1).
- Purchase create → approver sees it; approve → creator sees status + stock (pains #2, #3).
- Concurrent approvals of the same PO → DB serializes; both clients converge to the same final state.
- Concurrent stock changes → dashboard and bell stay correct.
- Network drop → reconnect → data converges (on-reconnect invalidation).
- JWT expiry → axios refreshes → SignalR auto-reconnect uses the new token.
- Duplicate event handling → no visible glitch (idempotent invalidation).

### What to test where
| Concern | Unit | Integration | Manual E2E |
|---------|:---:|:---:|:---:|
| Group assignment logic | ✅ | ✅ | |
| Event routing/payload | ✅ | ✅ | |
| Unauthorized/expired connect | | ✅ | ✅ |
| Branch isolation | | ✅ | ✅ |
| Reconnect / missed events | | ✅ | ✅ |
| Concurrent approvals/stock | | ✅ | ✅ |
| DB-commit-fails / push-fails | ✅ | ✅ | |
| Multi-tab / multi-role UX | | | ✅ |

---

## Rollout & safety notes

- Each phase is **additive and reversible**: if a phase misbehaves, remove its `_mediator.Publish(...)` calls and client `.on(...)` handlers — the app returns to today's refetch behavior (nothing else depends on SignalR).
- No migrations, no schema changes in any phase (thin events carry existing ids).
- Keep payloads id-only and logging PII-free, consistent with the existing audit-log handler.
- Scale-out (Redis backplane) is a later, non-breaking addition if the API ever runs on multiple instances.
