# Multi-Tenancy — Phase 1 Design Recommendation

> **Type:** Architecture analysis & entity design review (NO code written, NO migration created, NO database change).
> **Scope:** Phase 1 only = **Shared Schema Multi-Tenancy** (one database, one `public` schema, one `AppDbContext`, tenant rows separated by `TenantId`).
> **Out of scope (future phase):** isolated schema (schema-per-tenant), subscription/billing, tenant self-signup, per-tenant custom roles.
> **Date:** 2026-12-14
> **Companion file:** `tanentplan.md` (the step-by-step execution plan). This file explains the *design decisions and the reasons*; `tanentplan.md` explains the *order of work and the files to change*.

---

## 1. One-line summary

Your system today is **single-tenant with Branch-level row scoping**. Multi-tenancy is **not a rewrite** — `TenantId` sits as a new umbrella **on top of** the exact same pattern `BranchId` already uses. Same 6 layers, one new value.

```
Platform SuperAdmin (TenantId = null)
      └── creates ──> Tenant A ──> Tenant Admin (TenantId=A, BranchId=null)
                                        └── creates ──> Employee (TenantId=A, BranchId=X)
                                                              └── Sales / Stock / Purchase (TenantId=A, BranchId=X)
```

---

## 2. What the code really does today (verified, not guessed)

I read the actual source. These are facts, with the file each came from.

| Layer | How it works now | File |
|------|------------------|------|
| **Entity key** | `BaseEntity.Id` is **`int`** (identity). Audit + `IsActive` status on every row. | `Entities/BaseEntity.cs` |
| **User** | Custom entity `User` (NOT ASP.NET Identity). Password = **BCrypt**. Has `int? BranchId` (null = all branches/admin). | `Entities/User.cs` |
| **Branch scope source** | JWT `branchId` claim → read by `CurrentUserService` → captured in `AppDbContext` constructor. | `Shared/CurrentUser/ICurrentUser.cs`, `Database/AppDbContext.cs:17-23` |
| **Query filter** | `ApplyBranchFilters` puts `HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId)` on **12 entities**. `StockTransfer` checks both source+dest branch. | `Database/AppDbContext.cs:60-90` |
| **Login** | `LoginCommandHandler` takes an `Identifier` (email **or** username) + password, finds the user, `BCrypt.Verify`, builds role + permissions, issues JWT + refresh token. | `Features/Users/Command/Login/LoginCommandHandler.cs` |
| **Token claims** | `id`, `email`, `username`, `roleId`, `role`, `branchId`, `permission[]`. **No tenant claim yet.** | `Features/Users/Shared/Services/TokenService.cs:32-63` |
| **Token freshness** | `OnTokenValidated` → `MenuActionAccess.IsTokenCurrentAsync` rejects a token whose role/branch/status changed in DB. | `Shared/Extensions/DependencyExtensions/JwtAuthentication.cs:41-50` |
| **Existing "SuperAdmin"** | Already exists as the **maintenance team** role (`SuperAdminRoleName = "SuperAdmin"`). This is **NOT** the tenant-creating platform admin. | `Shared/CurrentUser/MenuActionAccess.cs:24` |
| **Tenant seam** | `ClientCatalog` is a hardcoded single client `("smartit","SmartIT")` with a comment saying "when clients get a tenant column, read from there". | `Features/Clients/Shared/ClientCatalog.cs` |
| **Seeding** | `DbSeeder.SeedAsync` runs `MigrateAsync()` at startup, then seeds `Admin`/`SuperAdmin`/`Staff` roles + an admin user. | `Database/DbSeeder.cs` |

### Important corrections to the original idea
| You assumed | Reality | Effect |
|-------------|---------|--------|
| "ASP.NET **Identity** / `ApplicationUser`" | Custom `User` entity, BCrypt, hand-built JWT. | Design extends the existing custom flow — **simpler**, no `UserManager`/`IdentityDbContext`. Everywhere this doc says "ApplicationUser", read it as `User`. |
| "`Tenant.Id = Guid`" | Good idea, but `BaseEntity.Id` is **`int`**. | So `Tenant` should **not** inherit `BaseEntity` (that would force `int`). See §4. |
| "`SuperAdmin` = tenant creator" | `SuperAdmin` already = maintenance team. | **Name clash.** Use a new role `PlatformAdmin`. See §8. |

---

## 3. The core question: `TenantUser` join table vs. direct `TenantId`?

Your confirmed rule: **one regular user belongs to at most ONE tenant.**

### Recommendation: **Direct `User.TenantId` column. Do NOT build a `TenantUser` table.**

| Criteria | `TenantUser` join table | **Direct `TenantId` (recommended)** |
|----------|-------------------------|--------------------------------------|
| Enforce one-user-one-tenant at DB level | Needs composite PK + extra unique constraint | **Automatic** — one column can hold only one value |
| Matches existing `BranchId` pattern | No | **Yes, exactly** (nullable FK) |
| Resolve tenant at login | Extra JOIN | Already on the user row — **no extra query** |
| Code to add | New entity + config + joins everywhere | **One property + one filter** |
| Fit for your confirmed rule | Over-engineered (it is a many-to-many table for a one-to-one rule) | **Perfect** |

**When would `TenantUser` be right?** Only if (a) one user could work in several tenants (e.g. an accountant serving 3 companies), or (b) membership had its own lifecycle (invite → pending → accepted). You have neither in Phase 1. If you ever need it, migrating from `User.TenantId` to `TenantUser` later is straightforward.

> **Decision:** Direct `Guid? TenantId` on `User`. `null` = platform user; a value = that tenant's user.

---

## 4. `Tenant` entity design

```csharp
public class Tenant                       // does NOT inherit BaseEntity (BaseEntity.Id is int)
{
    public Guid Id { get; set; }          // primary key, auto-generated Guid
    public string Name { get; set; }      // organization name (SuperAdmin provides)
    public string Code { get; set; }      // auto-generated human-readable code, e.g. "ACME-7X2K"
    public int Status { get; set; }       // reuse EntityStatus: 0=Active, 1=InActive/Suspended, 2=Deleted
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    // FUTURE (do NOT add now): StorageMode, SchemaName, SubscriptionPlanId
}
```

**Why `Guid` for `Tenant.Id` (and for the `TenantId` column on business rows)?**

| | `int` identity | **`Guid` (recommended)** |
|-|----------------|---------------------------|
| Unique across many DBs/schemas (future isolated-schema) | No — each DB has its own sequence | **Yes, always** |
| Guessable / enumerable if exposed | Yes (1,2,3…) | **No** |
| Index size per business row | Small (4 bytes) | Larger (16 bytes) |

Because isolated-schema is on the roadmap, tenant identity must stay unique across databases — `int` sequences would collide. So **`Guid`**.

> **Honest trade-off:** `Guid TenantId` on every tenant-owned table makes indexes a bit bigger and writes slightly slower. If that ever becomes a real concern, the alternative is a hybrid (`int Id` internal + `Guid PublicId` exposed), but that adds int↔Guid mapping everywhere. For Phase 1 the simple, future-proof choice is plain `Guid`. ✅ **DECIDED: plain `Guid`.**

**Why a separate `TenantCode`?** A `Guid` is not human-readable. `Code` (e.g. `ACME-7X2K`) is for support tickets, invoice headers, admin panel display. It is **not** used for login (§6). System generates it, it is unique.

---

## 5. Which entities get `TenantId`

Not every table needs it. Classification (verified against the entity list):

| Class | Entities | Gets `TenantId`? |
|------|----------|------------------|
| **A. Tenant-owned root** | `Branch` | ✅ Yes — Branch now belongs to a tenant |
| **B. Branch transactional** (already have `int BranchId`) | `Stock`, `InventoryTransaction`, `ProductSerial`, `CustomerSale`, `CustomerPayment`, `SupplierPurchase`, `SupplierPayment`, `SalesReturn`, `PurchaseReturn`, `WarrantyClaim`, `Quotation`, `StockTransfer`, `Expense`, `PosHeldSale`, `CompanySetting` | ✅ Yes |
| **C. Tenant master data** | `Product`, `ProductVariant`, `Supplier`, `Customer`, `SupplierTransaction`, `CustomerTransaction`, `PartySettlement` + line/detail tables | ✅ Yes |
| **D. Auth** | `User` ✅, `UserRefreshToken` (via user) | ✅ `User`; others follow the user |
| **E. Platform catalog** | `AppModule`, `AppMenu`, `AppMenuAction`, `SeedHistory`, `Permission` | ❌ No — shared product structure/feature catalog, same for all tenants |
| **F. Roles** | `Role`, `RolePermission`, `RoleMenuAction`, `UserPermission` | ✅ **Per-tenant** (`Role` gets `TenantId`; see §9b) |
| **G. Brand / Category / UoM** | `Brand`, `ProductCategories`, `ProductSubCategories`, `UnitOfMeasure` | ✅ **Tenant-owned** (decided) — each tenant has its own |

> ✅ **DECIDED:** stamp `TenantId` on child/detail/line tables too (not only the parent). This is safer for direct queries and for composite unique indexes, and avoids accidental cross-tenant reads when a child is queried without its parent. `SaveChanges` auto-stamps `TenantId` from the acting tenant (like it already stamps `CreatedById`), so handlers do not have to set it by hand.

---

## 6. Login without a TenantId — how it works, and its hidden condition

Your rule: user logs in with **only email/username + password** — no TenantId, TenantCode, or org identifier.

**How tenant is resolved:** email/username → find the `User` row → the `User` row already carries `TenantId`. That's it. Tenant comes from the user record, server-side.

**The hidden condition:** this works **only if email (and username) are GLOBALLY unique.** If two tenants could share an email (`(TenantId, Email)` composite unique), then email alone could not identify the tenant — and login would have to ask for a tenant id, which breaks your rule.

| Email strategy | Login-by-email works? | Cost |
|----------------|----------------------|------|
| **Global unique (current, recommended)** | ✅ Yes | Same email cannot be reused in two tenants |
| `(TenantId, Email)` composite | ❌ No | Login would need a tenant id → breaks your rule |

> **Decision:** Keep `User.Email` **globally unique** (as it is today, `UserConfiguration.cs:16`). Keep username global unique too (same logic). This is a **required precondition** for passwordless-of-tenant login, not a coincidence.

---

## 7. Unique indexes that WILL collide in a shared schema (verified list)

This is the biggest data-correctness risk. Today these are **global** unique indexes. In a shared schema, two tenants will collide on them. Each must become composite **`(TenantId, X)`** — **except `User.Email`/username which stay global (§6).**

| Index | File | Change to |
|-------|------|-----------|
| `ProductVariant.SKU` | `ProductCategoriesConfigurations.cs:68` | `(TenantId, SKU)` |
| `ProductSerial.SerialNumber` | `InventoryConfiguration.cs:65` | `(TenantId, SerialNumber)` |
| `Stock (BranchId, ProductVariantId)` | `InventoryConfiguration.cs:13` | `(TenantId, BranchId, ProductVariantId)` |
| `CustomerSale.InvoiceNumber` | `CustomerConfiguration.cs:59` | `(TenantId, InvoiceNumber)` |
| `SupplierPurchase.InvoiceNumber` | `SupplierConfiguration.cs:55` | `(TenantId, InvoiceNumber)` |
| `Customer.PhoneNumber` | `CustomerConfiguration.cs:21` | `(TenantId, PhoneNumber)` |
| `Supplier.Email` (filtered) | `SupplierConfiguration.cs:18` | `(TenantId, Email)` filtered |
| `Quotation.QuotationNumber` | `QuotationConfiguration.cs:14` | `(TenantId, QuotationNumber)` |
| `SalesReturn.ReturnNumber` / `PurchaseReturn.ReturnNumber` | `ReturnConfiguration.cs:59,101` | `(TenantId, ReturnNumber)` |
| `StockTransfer.Reference` | `StockTransferConfiguration.cs:13` | `(TenantId, Reference)` |
| `WarrantyClaim.ClaimNumber` | `WarrantyConfiguration.cs:14` | `(TenantId, ClaimNumber)` |
| `UnitOfMeasure.Name` / `ShortName` | `UnitOfMeasureConfiguration.cs:23,24` | **`(TenantId, …)`** — UoM is tenant-owned (decided) |
| `Role.Name` | `AccessControlConfiguration.cs:14` | **`(TenantId, Name)`** — per-tenant roles confirmed (§9b). Platform roles use `TenantId = null`. |
| `LabelTemplate.Name` | `BarcodeConfiguration.cs:29` | **`(TenantId, Name)`** — tenant-owned |
| `Permission.Name` | `AccessControlConfiguration.cs:25` | **KEEP GLOBAL** — master action catalog |
| `CompanySetting.BranchId` (unique) | `CompanySettingConfiguration.cs:20` | safe if Branch is tenant-scoped; add `TenantId` for clarity |
| `User.Email`, `UserRefreshToken.TokenHash` | `UserConfiguration.cs:16,39` | **KEEP GLOBAL** |
| `SeedHistory.Name` | `SeedHistoryConfiguration.cs:14` | **KEEP GLOBAL** (platform) |

> ⚠️ Some money handlers use `.IgnoreQueryFilters()` for cross-branch uniqueness checks (e.g. invoice numbers). Those calls will also bypass the tenant filter — each one must get an explicit `.Where(e => e.TenantId == currentTenantId)`. This is a per-call audit during implementation.

---

## 8. Combined Tenant + Branch query filter

The tenant condition is added to the existing branch filter with **AND**.

```csharp
// AppDbContext constructor — add alongside the existing branch capture:
_filterByTenant = currentUser.TenantId.HasValue;          // normal tenant user
_tenantId       = currentUser.TenantId ?? Guid.Empty;
_filterByBranch = currentUser.BranchId.HasValue;          // unchanged

// tenant + branch owned entity:
modelBuilder.Entity<Stock>().HasQueryFilter(e =>
    (!_filterByTenant || e.TenantId == _tenantId) &&
    (!_filterByBranch || e.BranchId == _branchId));

// tenant-owned but no branch (Product, Supplier, Customer):
modelBuilder.Entity<Product>().HasQueryFilter(e =>
    !_filterByTenant || e.TenantId == _tenantId);
```

**Behaviour matrix:**

| User type | TenantId | BranchId | Sees |
|-----------|----------|----------|------|
| Platform SuperAdmin | null | null | everything (both filters are no-ops) |
| Tenant Admin | A | null | tenant A, all its branches |
| Employee | A | X | tenant A, branch X only |

This mirrors exactly how `BranchId == null` is a no-op for admins today.

---

## 9. Platform role — SuperAdmin ONLY (no PlatformAdmin) — ✅ YOUR DECISION

**Confirmed decision:** There is **only `SuperAdmin`** at the platform level. **No separate `PlatformAdmin` role.** The existing `SuperAdmin` becomes THE platform owner — it creates tenants, creates each tenant's first Admin, and manages everything. From SuperAdmin you manage all admins.

| Role | Purpose | TenantId |
|------|---------|----------|
| `SuperAdmin` | platform owner: create/suspend tenants, create tenant admins, manage all | **null** |
| `Admin` (per tenant) | manage own organization (all its branches) | tenant value |
| staff/employee roles (per tenant) | work inside own tenant/branch | tenant value |

- `SuperAdmin` has `TenantId = null` → all tenant filters are no-ops (sees everything), exactly like `BranchId = null` today.
- Platform-only APIs (e.g. `POST /create-tenant`) sit behind a **SuperAdmin-only authorization policy**; a tenant Admin cannot call them.
- Tenant Admin cannot create tenants.
- The old "maintenance team" meaning of `SuperAdmin` and the new "platform owner" meaning are now the **same role** — this is fine, because both already run with full access and no tenant (`TenantId = null`). We keep one top role and avoid name confusion.

---

## 9b. Roles & Permissions — PER-TENANT — ✅ YOUR DECISION

**Confirmed decision:** Each tenant **manages its own roles and access**. This is the normal SaaS model and matches your goal ("we manage per-tenant permission, access").

### What becomes per-tenant and what stays global

| Entity | Scope | Why |
|--------|-------|-----|
| `Permission` (master list of *what actions exist*) | **GLOBAL** | This is your product's feature catalog, tied to `AppMenuAction`. Tenants **pick from** it; they cannot invent new permissions. |
| `Role` (a named group of permissions a tenant defines) | **PER-TENANT** (`Guid? TenantId`) | Each tenant builds its own roles (e.g. "Senior Cashier") |
| `RolePermission`, `RoleMenuAction` (role → permission / menu mapping) | **PER-TENANT** | they hang off a tenant's `Role` |
| `UserPermission` (extra grants to a user) | **PER-TENANT** | hangs off a tenant's `User` |
| `AppModule` / `AppMenu` / `AppMenuAction`/ `AppSubModule(if exist)` | **GLOBAL** | your app's menu structure, same for everyone |

### How it works
- `Role.TenantId = null` → a **platform role** (only `SuperAdmin`), hidden from tenants.
- `Role.TenantId = A` → a role that belongs to tenant A. Tenant A's users see and assign only tenant A's roles (via the same query filter).
- The permission list is global, so when a tenant builds a role it chooses from the fixed set of actions your app supports — it cannot create permissions your code does not implement.

### The main extra work (be aware)
1. `Role` gets `Guid? TenantId`; its unique index `Role.Name` → **`(TenantId, Name)`** (two tenants can both have a role named "Manager").
2. **`CreateTenant` must seed that tenant's starting roles** — at least an `Admin` role (all permissions) so the first tenant admin can log in and work. Optionally seed a couple of common roles (Manager, Cashier). This replaces today's *global* role seeding in `DbSeeder`.
3. Today `DbSeeder` seeds global `Admin`/`Staff` and re-grants all permissions on every startup — that moves **per tenant** (into `CreateTenant`), while `SuperAdmin` stays a global seed.
4. Existing data backfill (§migration): the default/legacy tenant needs its own roles created, and existing users re-pointed from the old global roles to the new tenant roles.

> **Decision:** `Permission` = global catalog. `Role` + its mappings = per-tenant. `SuperAdmin` role = global (`TenantId = null`). `CreateTenant` seeds each new tenant's default roles.

---

## 9c. Can SuperAdmin manage a tenant's roles/permissions "over" the Admin? — ✅ YES, via an "acting tenant"

**Your question:** today the tenant **Admin** manages role-wise permissions perfectly (inside its own org). Can **SuperAdmin** manage each tenant's role-permissions, over the Admin?

**Answer: Yes — but it needs one new idea, because SuperAdmin has no tenant of its own.**

### Why it is not automatic
- A tenant **Admin** has `TenantId = A`. The role screen is auto-scoped to A **from the Admin's own user row** — that is why it works today.
- A **SuperAdmin** has `TenantId = null` (no tenant). So the system cannot know *which* tenant's roles SuperAdmin wants to edit. SuperAdmin must **say** "I am managing Tenant A now." The missing piece is *which tenant*, not permission (SuperAdmin already has full access).

### Solution — an "acting tenant" (effective tenant)
Add a small scoped service `ITenantContext` that answers "which tenant is this request about?":

| Who | Acting tenant |
|-----|---------------|
| Normal user / tenant Admin | their **own** `TenantId` (from JWT, never from client) |
| **SuperAdmin** | the tenant they **select** this request (header `X-Acting-Tenant` or a `tenantId` param), **validated** against `Tenants`. No selection → platform view (all tenants). |

`AppDbContext` then reads the tenant from `ITenantContext` (not straight from `ICurrentUser`), for both the query filter and for stamping `TenantId` on new rows.

**Result:** SuperAdmin picks Tenant A → the **same** role/permission endpoints the Admin uses now operate on A; new roles get `TenantId = A`; and because SuperAdmin has full access, they can create/edit/override any role the tenant Admin set → **"over the admin."**

### The ONE security exception
Our rule is "never trust a client-supplied TenantId." This adds the **only** exception:
- **Only a logged-in SuperAdmin** may send a target tenant id (validated: exists + active).
- For everyone else, a client-sent tenant id is **ignored** — their tenant always comes from their own user row.

This keeps tenants isolated while giving SuperAdmin controlled override (standard "manage tenant / sign in as tenant" SaaS pattern).

### Files
- `Shared/CurrentUser/ITenantContext.cs` *(new)* — resolves the acting tenant.
- `Database/AppDbContext.cs` — use `ITenantContext` for filter + stamping.
- Role/permission endpoints — optional acting-tenant selector (SuperAdmin only).
- A **middleware** validates the SuperAdmin's selected tenant once per request → avoids a circular dependency (AppDbContext can't both depend on the tenant and validate it via the DB). *(small implementation risk — see plan §5.)*

### Simpler alternative (only if you change your mind)
SuperAdmin only **creates** a tenant + first Admin and can **reset/replace** a locked-out Admin, but does **not** edit roles inside a tenant (the Admin owns them). Less code. You chose the full-control option, so the acting-tenant approach above is the recommendation.

> **Decision:** Yes, SuperAdmin manages any tenant's roles via a validated **acting-tenant** selection — the single controlled exception to "never trust client TenantId."

---

## 9d. SuperAdmin responsibilities — now (Phase 1) vs future (subscription)

Subscription is a **future phase — we build NONE of it now.** But here is SuperAdmin's full picture so Phase 1 points the right way and nothing has to be redone later.

**Mental model:** a tenant **Admin** runs one organization; **SuperAdmin** runs the whole **platform** that rents the system to many organizations. Subscription (plans, billing, limits) is naturally a SuperAdmin/platform job — the tenant just lives inside the limits it is given.

| Area | **Phase 1 — NOW (build)** | **Future — subscription (NOT now)** |
|------|---------------------------|--------------------------------------|
| Tenants | create (Guid + Code + seed roles + first Admin), list, suspend/reactivate/delete (`Tenant.Status`) | same |
| Tenant users | create/reset a tenant's Admin; manage any tenant's roles via acting-tenant (§9c) | same |
| Cross-tenant view | see all tenants (`TenantId=null` → filters off) for support | same |
| Platform catalog | manage `AppModule`/`AppMenu`/`AppMenuAction` + global `Permission` list | same |
| Plans | ❌ none | create/edit `SubscriptionPlan` (price, features, limits: max branches/users/products) |
| Assign plan | ❌ none | assign/change a tenant's plan; trial/expiry dates |
| Billing | ❌ none | invoices, payment status, auto-suspend on expiry/unpaid |
| Feature-gating | ❌ none | enable features / enforce quotas per plan |

### Why subscription plugs in later with NO rewrite
1. **`Tenant` is a standalone catalog entity** (not `BaseEntity`, §4) → later just **add columns** `SubscriptionPlanId`, `PlanStatus`, `TrialEndsAt`, `ExpiresAt` + a new `SubscriptionPlan` entity. Additive = non-breaking.
2. **The login tenant-status check is the hook** (§10). Phase 1 already checks `Tenant.Status == Active`; later the same spot also checks "subscription valid / not expired". One place to extend.
3. **Feature-gating reuses the acting-tenant + claims** already built — a plan just decides which features/permissions a tenant may use.

> **Decision:** Phase 1 = **tenant management only, zero subscription code.** Keep the design ready (standalone `Tenant`, login hook), add plans/billing/quotas as a clean separate phase.

---

## 10. Authentication & tenant-context flow (target)

**Login:**
1. User sends `Identifier` (email/username) + password (no tenant id). *(unchanged request shape)*
2. Find user by email (global unique) → fallback username. *(as today)*
3. `BCrypt.Verify`. *(as today)*
4. **NEW:** user active? If `TenantId` is set, is that `Tenant.Status == Active`? Block suspended tenants.
5. **NEW:** regular (non-platform) user with `TenantId == null` → deny tenant business API access.
6. **NEW:** add `tenantId` claim to the JWT (empty/absent for platform users).
7. `ICurrentUser.TenantId` reads the claim → `AppDbContext` uses it in the filter.

**Security rules (from your vision):**
- **Never trust a client-supplied TenantId.** It always comes server-side from the user row, never from request body/header.
- **Do not leak tenant info before credentials are validated.** A failed login must not reveal which tenant an email belongs to.
- **Token freshness:** extend `MenuActionAccess.IsTokenCurrentAsync` to also compare `tenantId` — so suspending/moving a tenant invalidates old tokens immediately.
- **Platform SuperAdmin** uses a platform-level authorization scope; it needs no tenant membership.

**Tenant creation (new feature):** SuperAdmin sends `{ OrganizationName, AdminName, AdminEmail, TempPassword }` → handler, **in one transaction**:
1. generates `Guid` + unique `TenantCode`, saves `Tenant` (Active);
2. **seeds that tenant's default roles** (at least an `Admin` role carrying all permissions — see §9b), with `Role.TenantId = new`;
3. saves the first `User { TenantId=new, BranchId=null, RoleId=<that tenant's Admin role>, BCrypt(temp) }`.

New feature folder: `Features/Tenants/Command/CreateTenant/`. Only `SuperAdmin` can call it.

---

## 11. Decisions — ALL CONFIRMED ✅

Every design question is now settled. Nothing is left open; implementation can start.

| # | Question | ✅ Final decision |
|---|----------|-------------------|
| 1 | `Tenant.Id` type? | **Plain `Guid`** (simple + future-proof; no hybrid int/Guid) |
| 2 | Platform role? | **`SuperAdmin` only, no `PlatformAdmin`** — SuperAdmin manages everything (§9) |
| 3 | Roles/Permissions? | **Per-tenant roles**; `Permission` catalog stays global (§9b) |
| 3b | SuperAdmin manage a tenant's roles over the Admin? | **Yes, via a validated "acting tenant"** — the one exception to never-trust-client-TenantId (§9c) |
| 3c | Subscription? | **Future phase — NOT in Phase 1.** Keep `Tenant` ready (standalone catalog + login hook), build zero subscription code now (§9d) |
| 4 | Brand / Category / UoM? | **Tenant-owned** (each tenant has its own) |
| 5 | Existing single-tenant data? | Create one **"default/legacy" Tenant**, backfill all existing rows into it |
| 6 | Username global-unique like email? | **Yes** (same tenant-resolution logic) |
| 7 | Child/line tables? | **Stamp `TenantId`** on them too; `SaveChanges` auto-stamps from the acting tenant (§5) |

---

## 12. What stays OUT of Phase 1

- Isolated schema (schema-per-tenant): `HasDefaultSchema`, custom `IModelCacheKeyFactory`, schema provisioning, `search_path` routing.
- Subscription / billing / plans / quotas / feature-gating.
- Tenant self-signup / onboarding automation (only SuperAdmin creates tenants now).

> Note: **per-tenant roles ARE in Phase 1** now (§9b). What stays out is tenants inventing brand-new *permissions* — the permission catalog stays global (tenants only combine existing permissions into their own roles).

`Tenant` is a catalog entity, so adding `StorageMode`/`SubscriptionPlanId` columns later is non-breaking. We intentionally leave them out now to avoid premature complexity.

- When apply db-update use "DbConnectionString": "User ID=postgres;Password=istiakahmed;Host= localhost;Port=5432;Database=Inventory-Management;Minimum Pool Size=4;Maximum Pool Size=20; Timeout = 60; Command Timeout = 60;Keepalive=10;" only