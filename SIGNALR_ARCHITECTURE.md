# SIGNALR ARCHITECTURE

> Recommended real-time architecture for the Inventory Management System.
> Companion to `REALTIME_ARCHITECTURE_AUDIT.md`, `REALTIME_REQUIREMENTS_MATRIX.md`, `SIGNALR_IMPLEMENTATION_PLAN.md`.
> **Design document — no code is added by this document.** Code snippets are illustrative templates.

---

## Design decisions (locked in with the user)

| Decision | Choice | Why |
|----------|--------|-----|
| Event publishing | **Post-commit MediatR notification** | Reuses the existing `UserRegistrationEvent` seam; simplest thing that is correct |
| Event payload | **Thin — identifiers only** | DB/API stay the source of truth; no stale/trusted client data; tiny payloads |
| Reliability | **Best-effort (no outbox)** | Missed events self-heal via refetch on reconnect + `staleTime`; outbox not justified |
| Hub count | **One hub, group-routed** | Single bounded context; multiple hubs add connections with no benefit |

Guiding rule: **SignalR notifies clients that something changed; it never carries business truth.** A client treats an event only as a prompt to refetch from the REST API.

---

## A. Hub design — one hub, no business logic

- A single **`InventoryHub : Hub`**, mapped at **`/hubs/inventory`**, decorated `[Authorize]`.
- **Server → client only.** Clients never call hub methods to change data — all writes go through the existing REST endpoints. The hub's sole responsibility is **connection lifecycle + group membership**. It does **not** touch the database and contains **no business rules**.
- **Why one hub, not many:** the app is one bounded context. Multiple hubs would mean multiple WebSocket connections per user with no isolation gain — group routing already gives per-branch / per-role isolation. One hub = one connection per user = minimal overhead.

```csharp
// Features/Realtime/InventoryHub.cs  (illustrative)
[Authorize]
public sealed class InventoryHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var branchId = Context.User?.FindFirst("branchId")?.Value;   // "" => admin
        // Everyone can receive global catalog events:
        await Groups.AddToGroupAsync(Context.ConnectionId, "catalog");
        if (string.IsNullOrEmpty(branchId))
            await Groups.AddToGroupAsync(Context.ConnectionId, "admins");
        else
            await Groups.AddToGroupAsync(Context.ConnectionId, $"branch-{branchId}");
        await base.OnConnectedAsync();
    }
}
```

> Groups are rejoined automatically because `OnConnectedAsync` runs on every (re)connection. No client input is used to pick groups.

---

## B. Event naming convention

Backend notifications are C# `record`s implementing `INotification`; the client listens on matching method names. Events are **named after the business change, past tense/noun form**, and carry identifiers only.

| Event (C# notification & client method) | Payload (identifiers only) | Group(s) |
|------------------------------------------|----------------------------|----------|
| `CatalogChanged` | `{ int? ProductId, int? ProductVariantId, string Action }` | `catalog` |
| `PurchaseChanged` | `{ int BranchId, int PurchaseId, string Status }` | `branch-{id}` + `admins` |
| `StockChanged` | `{ int BranchId, int ProductVariantId }` | `branch-{id}` + `admins` |
| `LowStockAlert` | `{ int BranchId, int ProductVariantId, int CurrentStock }` | `branch-{id}` + `admins` |
| `TransferChanged` | `{ int TransferId, int SourceBranchId, int DestinationBranchId, string Status }` | both branches + `admins` |
| `SaleChanged` | `{ int BranchId, int SaleId, string Status }` | `branch-{id}` + `admins` |
| `QuotationChanged` | `{ int BranchId, int QuotationId, string Status }` | `branch-{id}` + `admins` |
| `WarrantyChanged` | `{ int BranchId, int ClaimId, string Status }` | `branch-{id}` + `admins` |
| `PartyChanged` | `{ int BranchId, int PartyId, string PartyType }` | `branch-{id}` + `admins` |

Keep this list small and stable. The dashboard has **no** event of its own — it reacts to `StockChanged`/`SaleChanged`/`PurchaseChanged`.

---

## C. Group management & security

- **Groups are assigned server-side from validated JWT claims only.** The client never sends a group name or user id to join — this prevents a user from subscribing to another branch's stream.
- Group model (mirrors the EF branch query filters in `AppDbContext.cs`):
  - `catalog` — all authenticated connections (global product data).
  - `branch-{branchId}` — staff of that branch.
  - `admins` — Admin/SuperAdmin (null branch). **Branch-scoped events are published to both `branch-{id}` and `admins`,** so admins see every branch without joining dozens of groups.
  - Transfers publish to **both** branch groups plus `admins`.
- **Why this is safe:** a stray invalidation signal carries only ids; the client then calls the REST API, which re-applies the branch query filter and SuperAdmin-only menu visibility (`MenuVisibility.cs`). So even if a signal were over-delivered, no unauthorized data can be read. The REST layer remains the authority.
- **Role-targeted toasts (optional, later):** if we want "you have an approval waiting" to reach only approvers, add a permission-scoped sub-group (e.g. `branch-{id}:approvers`). Not required initially because the client already hides Approve/Reject buttons behind permissions.

---

## D. Authentication & authorization (reuse existing JWT)

- **No new auth system.** The hub uses the existing JWT bearer scheme.
- **Required small addition** — the current `Shared/Extensions/DependencyExtensions/JwtAuthentication.cs` wires only `OnTokenValidated`. Add `OnMessageReceived` so the hub can read the token from the `?access_token=` query string (browsers cannot set the `Authorization` header on the WebSocket handshake):

```csharp
// append to the existing JwtBearerEvents object (keep OnTokenValidated as-is)
OnMessageReceived = context =>
{
    var accessToken = context.Request.Query["access_token"];
    var path = context.HttpContext.Request.Path;
    if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
        context.Token = accessToken;
    return Task.CompletedTask;
}
```

- The existing `OnTokenValidated` check (user still active, same role/branch) also runs on hub connect — desirable: a deactivated or re-roled user cannot hold a live hub connection with a stale token.
- **CORS** already satisfies the credentialed WebSocket handshake (`CorsExtension.cs`: explicit origins + `AllowCredentials()`). Only requirement: the frontend origin must be in `AllowedOrigins` (it is, for dev ports 3000/3001).
- **Pipeline placement:** `MapHub<InventoryHub>("/hubs/inventory")` must be mapped **after** `UseAuthentication()` / `UseAuthorization()`. The current `Program.cs` endpoint-discovery loop runs *before* auth, so the hub is mapped explicitly in the correct pipeline region (not via the `IEndpoint` reflection loop).

---

## E. Event publishing architecture (post-commit, with failure analysis)

### Where events are published
In each relevant write handler, **immediately after `await transaction.CommitAsync(...)`** and before returning `Result`, publish the thin notification — exactly mirroring how `CreateUserCommandHandler` publishes `UserRegistrationEvent` after `SaveChangesAsync`:

```csharp
await transaction.CommitAsync(cancellationToken);   // DB change is now durable
await _mediator.Publish(new StockChanged(branchId, variantId), cancellationToken);  // then announce
return new Result { IsSuccess = true, ... };
```

A single `INotificationHandler<T>` per event injects `IHubContext<InventoryHub>` and pushes to the right group:

```csharp
public sealed class StockChangedHandler(IHubContext<InventoryHub> hub, ILogger<StockChangedHandler> log)
    : INotificationHandler<StockChanged>
{
    public async Task Handle(StockChanged n, CancellationToken ct)
    {
        try
        {
            await hub.Clients.Groups($"branch-{n.BranchId}", "admins")
                     .SendAsync("StockChanged", n, ct);
        }
        catch (Exception ex)
        {
            // DB already committed — a push failure is non-fatal; the client recovers via refetch.
            log.LogWarning(ex, "SignalR push failed for StockChanged {Variant}", n.ProductVariantId);
        }
    }
}
```

### Failure scenario analysis
| Scenario | Outcome | Mitigation |
|----------|---------|-----------|
| DB commit **fails** | Notification is **never published** (publish is after commit) | Correct by construction — no false signal |
| DB commit **succeeds**, SignalR push **fails** (hub transient error) | Other users miss this one signal | **Non-fatal:** `try/catch` + log; clients recover on next `staleTime` refetch or on reconnect invalidation |
| Client is **offline** when event fires | Client never receives it | On reconnect the client invalidates all active queries (see §F); plus 60s `staleTime` backstop |
| Two users act **simultaneously** | Both commits serialize via existing row/stock locks; two signals fire | Idempotent reaction — each client refetches the final authoritative state |

### Why NOT a transactional outbox (now)
An outbox (events written in the same DB transaction, dispatched by a background worker) guarantees delivery even if the app crashes between commit and push. For this application it is **not justified**:
- The UX requirement is "screens become fresh quickly," not "every event is guaranteed exactly-once."
- Missed events **self-heal** because the DB/API are the source of truth and the client refetches on reconnect.
- An outbox adds a table, a migration, and a background service — new infrastructure and failure modes the system does not otherwise have.

> Documented as a **future option**: if a hard real-time SLA (e.g. guaranteed alerting) ever becomes a requirement, introduce an outbox table + a hosted dispatcher without changing the client contract.

### A note on latency
`_mediator.Publish` runs the handler in-process, so the hub push happens inline after commit (before the HTTP response returns). Pushes are fast and payloads are tiny, so the added latency is negligible; the `try/catch` ensures a slow/failed push never fails the business request. If future profiling shows it matters, the publish can be made fire-and-forget — but start simple.

---

## F. Frontend integration architecture (React 19 + TanStack Query)

Reuse the **existing** data layer; add the smallest possible real-time surface.

### Pieces
1. **Dependency:** add `@microsoft/signalr` (not present today).
2. **`src/lib/signalr/signalr-service.ts`** — a plain module singleton (no React):
```ts
import * as signalR from '@microsoft/signalr';
import appConfig from '@/config/app.config';
import { getToken } from '@/lib/auth-session';
import { queryClient } from '@/lib/query-client';     // module singleton — no hook needed
import { PRODUCTS_QUERY_KEY, PRODUCT_SEARCH_QUERY_KEY } from '@/features/products/hooks/...';
// ...import the other existing key constants + invalidatePartyQueries

let connection: signalR.HubConnection | null = null;

export function startRealtime() {
  if (connection) return;
  connection = new signalR.HubConnectionBuilder()
    .withUrl(`${appConfig.api.baseURL}/hubs/inventory`, {
      accessTokenFactory: () => getToken() ?? '',   // re-read lazily on each (re)connect
    })
    .withAutomaticReconnect()
    .build();

  const inv = (keys: unknown[][]) =>
    keys.forEach((queryKey) => queryClient.invalidateQueries({ queryKey }));

  connection.on('CatalogChanged', () => inv([[PRODUCTS_QUERY_KEY], [PRODUCT_SEARCH_QUERY_KEY]]));
  connection.on('StockChanged',   () => inv([['stock'], ['branch-stock'], ['inventory-transactions'], ['dashboard-summary']]));
  connection.on('PurchaseChanged',() => inv([['purchase-orders'], ['purchase-order'], ['dashboard-summary']]));
  connection.on('SaleChanged',    () => { inv([['sales'], ['sale'], ['stock'], ['dashboard-summary']]); /* invalidatePartyQueries(queryClient) */ });
  connection.on('TransferChanged',() => inv([['stock-transfers'], ['stock'], ['branch-stock'], ['inventory-transactions']]));
  // ...LowStockAlert, QuotationChanged, WarrantyChanged, PartyChanged

  connection.onreconnected(() => queryClient.invalidateQueries());   // recover missed events
  connection.start().catch(() => {/* badge shows disconnected; axios/staleTime still work */});
}

export function stopRealtime() { connection?.stop(); connection = null; }
```
   Use the **actual exported key constants** (imported), not string literals — the literals above are only for illustration.

3. **`src/providers/signalr-provider.tsx`** — starts `startRealtime()` when `isLoggedIn()` (`src/lib/auth-session.ts`) and calls `stopRealtime()` on logout/`clearSession`. Mount inside **`src/components/layout/dashboard-layout.tsx`** (guaranteed authenticated, so the connection only opens for logged-in users). Expose connection state (`connected`/`reconnecting`/`disconnected`) via context.

4. **Connection-state badge** — a small indicator next to `src/components/layout/notifications-popover.tsx` in the topbar. None exists today.

### How each event maps to a UI reaction
- `CatalogChanged` → invalidate product + product-search keys → a user on Purchase/Sales/POS sees the new product in search, no reload.
- `PurchaseChanged` → invalidate purchase list/detail (+ dashboard) → approver sees the new pending PO and its Approve/Reject; creator sees Approved/Rejected.
- `StockChanged` → invalidate stock/branch-stock/inventory-tx/dashboard → stock pages and dashboard valuation refresh.
- `SaleChanged` → invalidate sales + stock + dashboard + party ledgers.
- `TransferChanged` → invalidate transfers + stock (both branches).
- `LowStockAlert` → refresh the bell; optional `sonner` toast.

This **reuses the exact invalidation convention** already in `useCreateSale.ts`, `useSales.ts`, `useTransfers.ts`, and `invalidatePartyQueries` — no new state-management abstraction.

### Branch filtering on the client
Primarily handled **server-side** by groups (a staff client only receives its branch's events). Optional refinement: an admin with a pinned branch can read `useBranchScopeStore.getState()` to decide whether to also show a toast. Default behavior — always invalidate; it's cheap and guarantees freshness.

### Token expiry & reconnection
- `accessTokenFactory` re-reads `getToken()` lazily, so after axios's single-flight `/refresh-token` updates `localStorage`, SignalR's auto-reconnect uses the fresh token.
- Handle `onreconnecting` / `onreconnected` / `onclose` to drive the badge. **On `onreconnected`, invalidate all active queries** so any events missed while disconnected are recovered.
- Duplicate events are harmless (invalidation is idempotent); event ordering doesn't matter because the client always refetches the final state.

---

## G. Performance, scalability & production

| Concern | Approach |
|---------|----------|
| Broadcast size | **Never `Clients.All` except `catalog` events.** Branch/admin targeting keeps fan-out small. |
| Payload size | Identifiers only — a few integers/strings per event. |
| Connections / memory | One hub ⇒ one WebSocket per user; low overhead. |
| Missed messages | On-reconnect full invalidation + 60s `staleTime` backstop. |
| Duplicate / out-of-order | Idempotent invalidation; client refetches authoritative state. |
| Concurrent writes | Existing row/stock locks serialize DB mutations; SignalR only announces committed results. |
| Scale-out (multiple API instances) | **Not needed now** (single Kestrel per `appsettings.Production.json`). If multiple instances are introduced later, add a **Redis backplane** (`AddStackExchangeRedis`) — no client contract change. |
| Logging / monitoring | Structured logs in each notification handler on push success/failure; **no PII in payloads** (ids only), consistent with the existing audit-log handler. |
| Security | `[Authorize]` hub; groups from validated claims only; REST re-applies branch filter + SuperAdmin visibility on every refetch. |

### When to use which SignalR target
- `Clients.Group("catalog")` → global product/category/brand changes (everyone).
- `Clients.Groups($"branch-{id}", "admins")` → branch-scoped business events (the common case).
- `Clients.Groups($"branch-{src}", $"branch-{dst}", "admins")` → stock transfers (two branches).
- `Clients.User(userId)` → reserved for a future "this is about you specifically" message (e.g. direct approval assignment); not needed initially.
- `Clients.All` → **avoid** except where catalog truly means everyone (and even then a `catalog` group is cleaner).

---

## H. Reliability summary (the three invariants)

1. **No event before commit** — published only after `tx.CommitAsync()`.
2. **No business truth in events** — identifiers only; the client always refetches from the REST API.
3. **No permanent staleness** — reconnect invalidation + `staleTime` ensure any missed event self-heals.

These three keep the system correct without an outbox, without fat payloads, and without the client ever trusting a notification as proof of a committed transaction.
