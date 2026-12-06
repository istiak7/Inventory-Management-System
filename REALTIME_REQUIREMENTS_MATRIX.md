# REALTIME REQUIREMENTS MATRIX

> Which business operations genuinely need real-time updates, who should receive them, and what the UI should do.
> Companion to `REALTIME_ARCHITECTURE_AUDIT.md`, `SIGNALR_ARCHITECTURE.md`, `SIGNALR_IMPLEMENTATION_PLAN.md`.
> Every requirement here is backed by actual code (handler + frontend query key). **No invented requirements.**

---

## How to read this document

- **Event** = a thin "something changed" signal carrying **identifiers only** (never full records). The DB/API stay the source of truth; the client reacts by invalidating the matching TanStack Query keys and refetching.
- **Groups** decide who receives it:
  - `catalog` — every logged-in client (used for global Product/Category/Brand data, which has no BranchId).
  - `branch-{id}` — users of that branch.
  - `admins` — Admin/SuperAdmin users (they see all branches). Branch-scoped events are sent to **both** `branch-{id}` **and** `admins`.
- **Priority** = business impact × how often it causes a visible stale screen. High = implement first.

> **Not every CRUD operation needs SignalR.** Low-frequency admin edits and on-demand reports are deliberately excluded (see §4) and recover fine via normal refetch.

---

## 1. Summary matrix

| # | Module | Triggering action (handler) | Event | Affected users / screens | Groups | Immediate? | Priority |
|---|--------|-----------------------------|-------|--------------------------|--------|------------|----------|
| 1 | Products | Create/Update/Delete product & variant; price change (`Features/Products/Command/*`) | `CatalogChanged` | Anyone on Purchase / Sales / POS product search, product lists | `catalog` | Yes | **High** (pain #1) |
| 2 | Purchases | Create PO → Pending (`CreatePurchaseOrderHandler`) | `PurchaseChanged` | Approvers & branch users: pending PO list, Approve/Reject UI | `branch` + `admins` | Yes | **High** (pain #2) |
| 3 | Purchases | Receive/Approve, Reject, Cancel (`ReceiveGoodsHandler`, `RejectPurchaseOrder`, `CancelPurchaseOrder`) | `PurchaseChanged` (+ `StockChanged` on receive/cancel) | Creator & branch: PO status, stock, dashboard, supplier ledger | `branch` + `admins` | Yes | **High** (pain #3) |
| 4 | Stock/Inventory | Any stock mutation (receive, sale, POS, returns) | `StockChanged` | Stocks page, inventory transactions, branch stock, dashboard | `branch` + `admins` | Yes | **High** |
| 5 | Stock | Quantity crosses low-stock threshold | `LowStockAlert` | Notification bell, dashboard | `branch` + `admins` | Yes | Medium |
| 6 | Transfers | Approve (`ApproveStockTransferHandler`, 2 branches) | `TransferChanged` + `StockChanged` ×2 | Both branches' stock, transfer list | `branch(src)` + `branch(dst)` + `admins` | Yes | **High** |
| 7 | Transfers | Create → Pending, Reject | `TransferChanged` | Pending transfer list, approver UI | `branch` + `admins` | Yes | Medium |
| 8 | Sales / POS | Create, Edit, Cancel/Void (`CreateSaleHandler`, `CreatePosSale`, `CancelSale`, `EditSale`) | `SaleChanged` + `StockChanged` | Sales list, stock, dashboard, customer ledger | `branch` + `admins` | Yes | **High** |
| 9 | Returns | Sales/Purchase return create/cancel | `StockChanged` + `PartyChanged` | Returns list, stock, ledgers, dashboard | `branch` + `admins` | Yes | Medium |
| 10 | Quotations | Status change; convert-to-sale (`ConvertQuotationToSale`) | `QuotationChanged` (+ `SaleChanged`/`StockChanged` on convert) | Quotation list | `branch` + `admins` | No (refetch ok) / Yes on convert | Low |
| 11 | Warranty | start repair / resolve / reject / deliver | `WarrantyChanged` | Warranty claim list & detail | `branch` + `admins` | No (refetch ok) | Low |
| 12 | Parties | Supplier/Customer create/update; payments (`CreateSupplierPayment`, `CreateCustomerPayment`) | `PartyChanged` | Party lists/dropdowns, ledgers, accounts | `branch` + `admins` | Yes | Medium |
| 13 | Dashboard | Any of #3, 4, 6, 8, 9 | reuse `StockChanged`/`SaleChanged`/`PurchaseChanged` (no separate event needed) | Dashboard summary cards, bell | `branch` + `admins` | Yes | Medium |

---

## 2. Detailed analysis per scenario

For each high/medium item: **what triggers it → what data changes → who receives → what the UI does → immediate vs refetch → concurrency note.**

### 2.1 Product created / updated / deleted / price change — `CatalogChanged` *(High — pain #1)*
- **Trigger:** `Features/Products/Command/{CreateProducts,UpdateProducts,DeleteProducts,CreateProductVariants,UpdateProductVariants,DeleteProductVariants}` handlers.
- **Data changes:** `Product` / `ProductVariant` rows (name, price, active flag, serialized flag). These have **no BranchId** → global.
- **Who receives:** everyone (`catalog`) — all branches sell/purchase the same catalog.
- **UI reaction:** invalidate `PRODUCTS_QUERY_KEY` and `PRODUCT_SEARCH_QUERY_KEY`. A user on the Purchase or Sales/POS page sees the new/updated product in search **without refreshing**. No full page reload.
- **Immediate?** Yes — this is the user's #1 complaint.
- **Concurrency:** product edits are independent; last-write-wins at the DB; clients just refetch the current row.

### 2.2 Purchase created (Pending) — `PurchaseChanged` *(High — pain #2)*
- **Trigger:** `Features/Purchases/Command/CreatePurchaseOrder/CreatePurchaseOrderHandler.cs` (sets Status = Pending; **no stock move**).
- **Data changes:** new `SupplierPurchase` (BranchId, SupplierId), Status = Pending; serialized lines create `ProductSerial` with status `Ordered`.
- **Who receives:** branch users + admins (approvers). The event carries `{ BranchId, PurchaseId, Status="Pending" }`.
- **UI reaction:** invalidate `PURCHASE_ORDERS_QUERY_KEY` → the pending PO list updates; approvers with the right permission see the new row and its Approve/Reject actions (the buttons are already permission-gated client-side, so no data leaks). Optional `sonner` toast "New purchase #{id} awaiting approval".
- **Immediate?** Yes.
- **Concurrency:** creation is independent; no locking concerns.

### 2.3 Purchase received / rejected / cancelled — `PurchaseChanged` (+`StockChanged`) *(High — pain #3)*
- **Trigger:** `ReceiveGoodsHandler.cs` (approve), `RejectPurchaseOrder`, `CancelPurchaseOrder`.
- **Data changes:** Status → Approved/Rejected/Cancelled; on receive/cancel, `Stock.CurrentStock` changes, serials Ordered→InStock (or reversed), `InventoryTransaction` rows, supplier ledger (`SupplierTransaction`), and possibly a linked customer ledger via `CrossLedgerSettlement`.
- **Who receives:** branch + admins. Emit `PurchaseChanged { BranchId, PurchaseId, Status }` and, when stock moved, also `StockChanged { BranchId, ProductVariantId }`.
- **UI reaction:** invalidate `PURCHASE_ORDERS_QUERY_KEY` + `PURCHASE_ORDER_QUERY_KEY` (status flips for everyone), plus stock/inventory/dashboard keys and `invalidatePartyQueries`. Creator sees Approved/Rejected without refresh; stock page and dashboard reflect the new quantity.
- **Immediate?** Yes.
- **Concurrency:** `ReceiveGoodsHandler` locks the PO row and stock rows; simultaneous approvals are serialized by the DB. SignalR only announces the committed result — each client refetches the authoritative state, so duplicate/overlapping events are harmless.

### 2.4 Stock changed (all paths) — `StockChanged` *(High)*
- **Trigger:** the five stock-mutating handlers (see audit §4.1): ReceiveGoods, CreateSale, CreatePosSale, ApproveStockTransfer, Returns.
- **Data changes:** `Stock.CurrentStock`, `InventoryTransaction` ledger, serial statuses.
- **Who receives:** branch + admins (transfers: both branches). Event: `{ BranchId, ProductVariantId }`.
- **UI reaction:** invalidate `STOCK_QUERY_KEY`, `BRANCH_STOCK_QUERY_KEY`, `INVENTORY_TX_QUERY_KEY`, and `DASHBOARD_SUMMARY_QUERY_KEY`. Stock lists, branch stock views, and dashboard valuation update live.
- **Immediate?** Yes.
- **Concurrency:** stock rows are locked in each handler; the client always refetches the committed quantity.

### 2.5 Low-stock threshold reached — `LowStockAlert` *(Medium)*
- **Trigger:** inside a stock-decreasing handler, when the new quantity crosses the configured low/out-of-stock threshold.
- **Data changes:** derived condition on `Stock.CurrentStock`.
- **Who receives:** branch + admins. Event: `{ BranchId, ProductVariantId, CurrentStock }`.
- **UI reaction:** update the bell `notifications-popover.tsx` (it already reads dashboard low-stock) and optionally a `sonner` toast.
- **Immediate?** Yes (operationally useful).
- **Concurrency:** derived from the same locked stock update; no extra concern.

### 2.6 Stock transfer approved (two branches) — `TransferChanged` + `StockChanged` ×2 *(High)*
- **Trigger:** `Features/Transfers/Command/ApproveStockTransfer/ApproveStockTransferHandler.cs`.
- **Data changes:** −source stock / +destination stock, serials re-branched, `TransferOut` + `TransferIn` ledger rows, Status → Approved.
- **Who receives:** `branch(source)` **and** `branch(destination)` **and** `admins`. Emit `TransferChanged { ... }` plus a `StockChanged` for each affected branch/variant.
- **UI reaction:** invalidate `TRANSFERS_QUERY_KEY`, `STOCK_QUERY_KEY`, `BRANCH_STOCK_QUERY_KEY`, `INVENTORY_TX_QUERY_KEY`. Both branches' stock views update; the transfer list shows Approved.
- **Immediate?** Yes.
- **Concurrency:** handler locks both branches' stock rows; serialized by DB.

### 2.7 Transfer created / rejected — `TransferChanged` *(Medium)*
- **Trigger:** create (Draft/Pending, no stock move), reject.
- **Who receives:** branch + admins (approvers). **UI:** invalidate `TRANSFERS_QUERY_KEY`; approver sees the pending transfer. **Immediate?** Yes for pending (approver needs to act). **Concurrency:** none (no stock move).

### 2.8 Sale / POS sale created, edited, voided — `SaleChanged` + `StockChanged` *(High)*
- **Trigger:** `CreateSaleHandler.cs`, `CreatePosSale`, `EditSale`, `CancelSale`.
- **Data changes:** `CustomerSale`/`SaleDetails`, −stock (or restock on void), serials→Sold (or sellable), customer ledger (`CustomerTransaction`).
- **Who receives:** branch + admins. Emit `SaleChanged { BranchId, SaleId, Status }` + `StockChanged` per variant.
- **UI reaction:** invalidate `SALES_QUERY_KEY`, `SALE_QUERY_KEY`, stock/inventory/dashboard keys, `invalidatePartyQueries` (customer ledger) — mirroring the existing `useCreateSale.ts` fan-out.
- **Immediate?** Yes (stock availability + dashboard).
- **Concurrency:** sale creation decrements locked stock; `IdempotencyKey` on `CustomerSale` already guards double-submits.

### 2.9 Returns (sales / purchase) — `StockChanged` + `PartyChanged` *(Medium)*
- **Trigger:** create/cancel in `Features/SalesReturns`, `Features/PurchaseReturns`.
- **Data changes:** ± stock, `ReturnIn`/`ReturnOut` ledger, party ledger adjustments; non-restock lines mark serials Defective.
- **Who receives:** branch + admins. **UI:** invalidate stock/inventory/dashboard + returns list keys + `invalidatePartyQueries`. **Immediate?** Yes (stock + ledger). **Concurrency:** stock locked in handler.

### 2.10 Quotation status / convert-to-sale — `QuotationChanged` *(Low)*
- **Trigger:** change status, `ConvertQuotationToSale` (routes through CreateSale → moves stock).
- **Who receives:** branch + admins. **UI:** invalidate quotation list keys; on convert, also fire `SaleChanged` + `StockChanged`. **Immediate?** Status-only changes can rely on normal refetch (low frequency); **convert** should be immediate because it moves stock. **Concurrency:** `ConvertedSaleId` unique index prevents double-conversion.

### 2.11 Warranty claim transitions — `WarrantyChanged` *(Low)*
- **Trigger:** start repair / resolve / reject / deliver.
- **Who receives:** branch + admins. **UI:** invalidate warranty list/detail keys. **Immediate?** Normal refetch is usually sufficient (single-user workflow, low concurrency), but a thin event is cheap and keeps a shared claim list fresh. **Concurrency:** low; may consume a replacement serial (ties into stock).

### 2.12 Parties & payments — `PartyChanged` *(Medium)*
- **Trigger:** supplier/customer create/update; `CreateSupplierPayment`, `CreateCustomerPayment`.
- **Data changes:** party rows, ledger/account balances.
- **Who receives:** branch + admins (customers/suppliers are branch-scoped). **UI:** `invalidatePartyQueries(queryClient)` — covers customers, suppliers, ledgers, accounts, and related sales/purchases in one helper. **Immediate?** Yes for new party (so it appears in sale/purchase dropdowns) and for payments (ledger). **Concurrency:** payment posting is transactional; client refetches balances.

### 2.13 Dashboard — no dedicated event *(Medium)*
- The dashboard summary (`Features/Dashboard/Queries/GetDashboardSummary`) is derived from stock, inventory transactions, sales, and returns. It does **not** need its own trigger — it simply reacts to `StockChanged`, `SaleChanged`, `PurchaseChanged` by invalidating `DASHBOARD_SUMMARY_QUERY_KEY`. This avoids a redundant event type.

---

## 3. "Who receives what" — group routing cheat sheet

| Event | `catalog` (all) | `branch-{id}` | `admins` | Notes |
|-------|:---:|:---:|:---:|-------|
| `CatalogChanged` | ✅ | — | — | Product/Category/Brand are global (no BranchId) |
| `PurchaseChanged` | — | ✅ | ✅ | event carries BranchId |
| `StockChanged` | — | ✅ | ✅ | transfers emit for both branches |
| `LowStockAlert` | — | ✅ | ✅ | |
| `TransferChanged` | — | ✅ (src+dst) | ✅ | two branch groups |
| `SaleChanged` | — | ✅ | ✅ | |
| `QuotationChanged` | — | ✅ | ✅ | |
| `WarrantyChanged` | — | ✅ | ✅ | |
| `PartyChanged` | — | ✅ | ✅ | customers/suppliers branch-scoped |

> **Never broadcast business events to `Clients.All`** except global catalog data. Branch targeting keeps broadcasts small and respects the existing branch security boundary.

---

## 4. Deliberately excluded (normal refetch is enough)

| Area | Why excluded |
|------|--------------|
| Categories / Brands / Units of Measure (beyond the catalog signal) | Low-frequency admin edits; a `CatalogChanged`-style refresh already covers product search. Dedicated list events add noise for little value. |
| Barcodes, label templates, print jobs | Single-user, device-local workflow. |
| Office Expense | No cross-user dependency; isolated accounting entries. |
| Reports | On-demand, user explicitly runs them; always fetched fresh. |
| Roles / Menu Setup / System Setup / Users | Rare admin operations; affected users already re-auth or refetch. (The existing `OnTokenValidated` check already forces re-auth when a user's role/branch changes.) |
| Data Upload (bulk import) | Batch; an optional single "import complete" event could invalidate affected lists, but is not required for the core goal. |

Excluding these keeps the real-time surface focused on where it removes actual manual refreshes.

---

## 5. Concurrency & correctness principles (apply to every row)

1. **The DB is the source of truth.** A SignalR event is only a hint to refetch — the client never treats it as proof a transaction succeeded.
2. **Events fire only after `tx.CommitAsync()`.** Clients never react to uncommitted data.
3. **Idempotent reaction.** Reacting = invalidate + refetch, so duplicate or out-of-order events cause at most one extra harmless refetch.
4. **Existing locks handle simultaneous writes.** Row/stock locks in the handlers already serialize concurrent approvals and stock changes; SignalR adds nothing to contend with.
5. **Missed events self-heal.** On reconnect the client invalidates active queries, and the 60s `staleTime` is a backstop — so a dropped event never leaves a permanently stale screen.
