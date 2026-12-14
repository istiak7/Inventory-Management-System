# Tenant Plan — Multi-Tenancy Phase 1 (Execution Plan)

> **This file = the PLAN (how & in what order).** For the *why* behind each design decision, read the companion file **`MULTI_TENANCY_PHASE1_RECOMMENDATION.md`**.
> **Phase 1 = Shared Schema only** — one database, one `public` schema, one `AppDbContext`, tenant rows separated by a `TenantId` column + EF global query filter.
> **Status: ANALYSIS / PLAN ONLY. No code is written. No migration created or applied. No database change.**
> **Date:** 2026-12-14 · **Branch:** `feature/multi-tenancy-phase1-design`

---

## 1. My approach (in plain words)

Multi-tenancy is **not a rewrite**. Your app already isolates data by **Branch** using a known pattern (a `BranchId` column + an EF global query filter + a JWT claim). I will add **`TenantId` as a bigger umbrella on top of Branch**, using the *same* pattern in the *same* places.

The whole change is the same 6 layers that Branch already uses, done once more for Tenant:

```
1. Entity      -> add  Guid? TenantId  (like BranchId)
2. JWT claim   -> add  "tenantId"      (like "branchId")
3. ICurrentUser-> add  Guid? TenantId  (like int? BranchId)
4. DbContext   -> capture _tenantId in constructor (like _branchId)
5. Query filter-> AND tenant condition onto the branch filter
6. Login/guard -> resolve tenant from the user row, never from the client
```

**Rule I follow everywhere:** `TenantId == null` means "all tenants" (Platform SuperAdmin) — exactly like `BranchId == null` means "all branches" (Admin) today. So the filter is a no-op for platform users, just like it already is for admins.

**Key design choices** (full reasoning in the recommendation file):
- **Direct `User.TenantId` column, NOT a `TenantUser` join table** — your rule "one user = one tenant" is enforced automatically by a single column.
- **`Tenant.Id` is a `Guid`** (not `int`), so it stays unique when isolated-schema/sharding arrives later. `Tenant` does **not** inherit `BaseEntity` (that would force `int`).
- **✅ Platform role = `SuperAdmin` only** (your decision). No `PlatformAdmin`. SuperAdmin creates tenants, creates tenant admins, manages all. `SuperAdmin.TenantId = null`.
- **✅ Per-tenant roles** (your decision). Each tenant manages its own `Role` + access. The `Permission` master-list stays global. `Role` gets `TenantId`; `CreateTenant` seeds each new tenant's default roles.
- **✅ SuperAdmin manages any tenant's roles via an "acting tenant"** (your requirement). SuperAdmin selects a tenant per request; the same role screens then scope to it. The one controlled exception to "never trust client TenantId". (§Slice 2b.)

---

## 2. Work is organized VERTICALLY (feature by feature)

I do **not** change all entities first, then all configs, then all handlers (horizontal = risky, one giant untestable change). Instead each slice is a **complete, testable vertical**: entity → config → filter → endpoint → test. After each slice the app still builds and runs.

### Slice 0 — Foundation plumbing (no behaviour change yet)
Add the tenant "pipes" but keep them empty (`TenantId` nullable, no data yet). App behaves exactly as before.

| Step | File(s) responsible | Change |
|------|---------------------|--------|
| Tenant entity | `Entities/Tenant.cs` *(new)* | `Guid Id`, `Name`, `Code`, `Status`, `CreatedAt`, `UpdatedAt` |
| Tenant config | `Database/Configurations/TenantConfiguration.cs` *(new)* | Guid key, unique index on `Code` |
| DbSet | `Database/AppDbContext.cs` | add `DbSet<Tenant> Tenants` |
| Current-user contract | `Shared/CurrentUser/ICurrentUser.cs` | add `Guid? TenantId { get; }` |
| Current-user reader | `Shared/CurrentUser/ICurrentUser.cs` (`CurrentUserService`) | read `tenantId` claim (`Guid.TryParse`) |
| Token | `Features/Users/Shared/Services/TokenService.cs` | add `new Claim("tenantId", user.TenantId?.ToString() ?? "")` |
| User entity | `Entities/User.cs` | add `Guid? TenantId` + `Tenant? Tenant` nav |
| User config | `Database/Configurations/UserConfiguration.cs` | `TenantId` FK → `Tenant` (`OnDelete: Restrict`) + non-unique index |
| DbContext capture | `Database/AppDbContext.cs:17-23` | capture `_filterByTenant` / `_tenantId` from `currentUser` |
| Migration | `Migrations/` *(new)* | one additive migration (all columns **nullable** → safe on existing data) |

> After Slice 0: compile, run, log in — everything works, `TenantId` is just `null` everywhere.

### Slice 1 — Tenant management feature (SuperAdmin only)
| Step | File(s) responsible | Change |
|------|---------------------|--------|
| Create-tenant command | `Features/Tenants/Command/CreateTenant/` *(new: Command, Handler, Validator, Endpoint)* | **in one transaction:** generate `Guid` + unique `TenantCode`; save `Tenant`; **seed that tenant's default roles** (Admin = all permissions); save first Tenant Admin `User` pointing to the tenant's Admin role |
| List tenants | `Features/Tenants/Query/GetAllTenants/` *(new)* | SuperAdmin only |
| SuperAdmin auth policy | endpoint `.RequireAuthorization(...)` / `Shared/CurrentUser/MenuActionAuthorization.cs` | tenant endpoints are **SuperAdmin-only**. No new role added — reuse existing `SuperAdmin`. |
| Replace hardcoded client | `Features/Clients/Shared/ClientCatalog.cs` | read tenants from DB instead of the hardcoded `("smartit","SmartIT")` list |

> Note: **no `PlatformAdmin` role** (your decision). The existing `SuperAdmin` role is the platform owner. `DbSeeder` keeps seeding `SuperAdmin` as a global role (`TenantId = null`).

### Slice 2 — Login & token become tenant-aware
*(see below)*

### Slice 2b — "Acting tenant" so SuperAdmin can manage any tenant's roles (your requirement)
SuperAdmin has `TenantId = null`, so it must **select** which tenant it is managing. This is the single controlled exception to "never trust client TenantId".

| Step | File(s) responsible | Change |
|------|---------------------|--------|
| Acting-tenant service | `Shared/CurrentUser/ITenantContext.cs` *(new, scoped)* | normal user → own `TenantId`; SuperAdmin → validated selected tenant (header `X-Acting-Tenant`/param), else platform view |
| Validate selection | `Middleware/` *(new small middleware)* | validate SuperAdmin's selected tenant once per request (avoids circular dep: `AppDbContext` can't validate the tenant it depends on) |
| Use it in context | `Database/AppDbContext.cs` | read tenant from `ITenantContext` (filter + stamping) instead of straight from `ICurrentUser` |
| Role endpoints | role/permission endpoints | SuperAdmin may pass acting-tenant; normal users' client tenant id ignored |

> With this, SuperAdmin selecting Tenant A reuses the **same** role screens the Admin uses, scoped to A, and can override what the Admin set ("over the admin").
| Step | File(s) responsible | Change |
|------|---------------------|--------|
| Tenant resolution + checks | `Features/Users/Command/Login/LoginCommandHandler.cs` | after password verify: if `TenantId` set → check `Tenant.Status == Active`; regular user with `TenantId == null` → deny tenant API access |
| Response (optional) | `Features/Users/Command/Login/LoginResponse.cs` | optionally surface tenant name/code |
| Token freshness | `Shared/CurrentUser/MenuActionAccess.cs` (`IsTokenCurrentAsync`) + `JwtAuthentication.cs:41-50` | also compare `tenantId` → suspending a tenant invalidates old tokens |

### Slice 3 — Turn on tenant isolation, entity group by entity group
Add `Guid TenantId` + its filter to one group at a time, test cross-tenant leakage after each.

| Order | Entity group | Files |
|-------|--------------|-------|
| 3a | `Branch` | `Entities/Branch.cs`, `Database/Configurations/BranchConfiguration.cs` |
| 3b | Branch transactional (12): `Stock`, `InventoryTransaction`, `ProductSerial`, `CustomerSale`, `CustomerPayment`, `SupplierPurchase`, `SupplierPayment`, `SalesReturn`, `PurchaseReturn`, `WarrantyClaim`, `Quotation`, `StockTransfer` | the matching `Entities/*.cs` + `Database/Configurations/*.cs` + `AppDbContext.ApplyBranchFilters` → extend to `ApplyTenantAndBranchFilters` |
| 3c | Master data (all tenant-owned): `Product`, `ProductVariant`, `Supplier`, `Customer`, ledgers, **`Brand`, `ProductCategories`, `ProductSubCategories`, `UnitOfMeasure`** | matching entities/configs; tenant-only filter (no branch) |
| 3d | Settings: `CompanySetting`, `PosSetting`, `BarcodeSetting`, `Expense`, `PosHeldSale` | matching entities/configs |
| 3e | **Per-tenant roles**: add `Guid? TenantId` to `Role`; tenant filter on `Role` (`null` = platform `SuperAdmin`, hidden from tenants). `RolePermission`/`RoleMenuAction`/`UserPermission` follow their parent `Role`/`User`. `Permission` stays **global**. | `Entities/Role.cs`, `Database/Configurations/AccessControlConfiguration.cs`, `AppDbContext` filters |
| 3f | Move role seeding: `DbSeeder` keeps global `SuperAdmin`; the per-tenant `Admin`/staff roles now get seeded **inside `CreateTenant`**, not globally. | `Database/DbSeeder.cs`, `Features/Tenants/Command/CreateTenant/` |
| 3g | Unique indexes → composite `(TenantId, X)` (incl. `Role.Name` → `(TenantId, Name)`; keep `Permission.Name` global) | see §4 list |

### Slice 4 — Data migration (existing data into a default tenant)
| Step | File(s) responsible | Change |
|------|---------------------|--------|
| Default tenant + backfill | one-time migration or `Database/DbSeeder.cs` | create a "Default/Legacy" `Tenant`; set every existing row's `TenantId` to it; attach existing users |
| Backfill roles | same | create the default tenant's own `Admin`/staff roles; **re-point existing users' `RoleId`** from the old global roles to the new tenant roles (per-tenant roles decision) |
| Make columns NOT NULL | `Migrations/` *(new)* | after backfill, flip `TenantId` to required where appropriate |

### Slice 5 — Verification
Create two tenants, add data in each, confirm **no cross-tenant leakage** (the single most important test). Then the `.IgnoreQueryFilters()` audit (see risks).

---

## 3. Responsible files — quick index

| Area | File | Change type |
|------|------|-------------|
| New entity | `Entities/Tenant.cs` | new |
| New config | `Database/Configurations/TenantConfiguration.cs` | new |
| New feature | `Features/Tenants/**` | new (CreateTenant, GetAllTenants) |
| Core user | `Entities/User.cs`, `Database/Configurations/UserConfiguration.cs` | edit |
| Context | `Database/AppDbContext.cs` (ctor + `ApplyBranchFilters` + DbSet; read tenant from `ITenantContext`) | edit |
| Identity read | `Shared/CurrentUser/ICurrentUser.cs` | edit |
| Acting tenant | `Shared/CurrentUser/ITenantContext.cs` (new) + validation middleware (new) | new |
| Token | `Features/Users/Shared/Services/TokenService.cs` | edit |
| Login | `Features/Users/Command/Login/LoginCommandHandler.cs` | edit |
| Token freshness | `Shared/CurrentUser/MenuActionAccess.cs`, `Shared/Extensions/DependencyExtensions/JwtAuthentication.cs` | edit |
| Roles (per-tenant) | `Entities/Role.cs`, `Database/Configurations/AccessControlConfiguration.cs` | edit (add `TenantId`, `(TenantId, Name)` index, filter) |
| Roles seed | `Database/DbSeeder.cs` | edit (keep global `SuperAdmin`; move per-tenant role seeding into `CreateTenant`) |
| Tenant seam | `Features/Clients/Shared/ClientCatalog.cs` | edit (read from DB) |
| All tenant-owned entities | `Entities/*.cs` | edit (add `Guid TenantId`) |
| All matching configs | `Database/Configurations/*.cs` | edit (FK + composite unique indexes) |
| Unique-index collisions | see §4 | edit |
| Migrations | `Migrations/**` | new (additive first, NOT NULL after backfill) |

---

## 4. Unique indexes that must become `(TenantId, X)`

In a shared schema these **global** unique indexes collide between tenants. **Keep `User.Email`, username, `UserRefreshToken.TokenHash`, `SeedHistory.Name` global** (login/platform need them global).

| Index | File |
|-------|------|
| `ProductVariant.SKU` | `ProductCategoriesConfigurations.cs:68` |
| `ProductSerial.SerialNumber` | `InventoryConfiguration.cs:65` |
| `Stock (BranchId, ProductVariantId)` → `(TenantId, BranchId, ProductVariantId)` | `InventoryConfiguration.cs:13` |
| `CustomerSale.InvoiceNumber` | `CustomerConfiguration.cs:59` |
| `SupplierPurchase.InvoiceNumber` | `SupplierConfiguration.cs:55` |
| `Customer.PhoneNumber` | `CustomerConfiguration.cs:21` |
| `Supplier.Email` (filtered) | `SupplierConfiguration.cs:18` |
| `Quotation.QuotationNumber` | `QuotationConfiguration.cs:14` |
| `SalesReturn.ReturnNumber`, `PurchaseReturn.ReturnNumber` | `ReturnConfiguration.cs:59,101` |
| `StockTransfer.Reference` | `StockTransferConfiguration.cs:13` |
| `WarrantyClaim.ClaimNumber` | `WarrantyConfiguration.cs:14` |
| `UnitOfMeasure.Name`/`ShortName` → `(TenantId, …)` **(UoM tenant-owned, confirmed)** | `UnitOfMeasureConfiguration.cs:23,24` |
| `Role.Name` → `(TenantId, Name)` **(per-tenant roles confirmed)** | `AccessControlConfiguration.cs:14` |
| `LabelTemplate.Name` → `(TenantId, Name)` **(tenant-owned)** | `BarcodeConfiguration.cs:29` |
| `Permission.Name` → **KEEP GLOBAL** (master action catalog) | `AccessControlConfiguration.cs:25` |

---

## 5. Risks & guesses (honest)

### Risks
| # | Risk | Mitigation |
|---|------|-----------|
| R1 | **`.IgnoreQueryFilters()` leaks across tenants.** Money handlers (Sales/Purchase/Transfer/Returns) use it for cross-branch uniqueness checks; it bypasses the tenant filter too. | Audit every `.IgnoreQueryFilters()` call; add explicit `.Where(e => e.TenantId == currentTenantId)`. Do this in Slice 3/5. |
| R2 | **Advisory lock names** (e.g. `pg_advisory_xact_lock` in `CreateSale`) are not tenant-scoped → two tenants could serialize on the same lock. | Include `TenantId` in the lock name string. |
| R3 | **`MenuActionAccess` is a Singleton** caching per-user/role state globally. | Partition its cache by tenant, or key cache entries by `(tenantId, userId)`. |
| R4 | **Migration of existing data.** Making `TenantId` NOT NULL before backfill breaks startup (`MigrateAsync` runs at boot in `DbSeeder`). | Two-step: add nullable → backfill default tenant → then NOT NULL. Never one step. |
| R5 | **Stale JWTs** issued before tenant rollout have no `tenantId` claim. | Treat missing claim as `null`; `IsTokenCurrentAsync` + token expiry force re-login. |
| R6 | **Email global-unique conflict.** If two existing installations are merged, duplicate emails block the global-unique rule. | One installation today (single client "SmartIT"), so no conflict now. Flag if that changes. |
| R7 | **Composite-index data conflicts at backfill.** Existing rows all go to one default tenant, so no collision now; collisions only appear once a 2nd tenant exists. | Low risk in Phase 1. |
| R8 | **Acting-tenant circular dependency / security.** `AppDbContext` depends on the acting tenant, but validating that tenant needs the DB. Also SuperAdmin's selected tenant id comes from the client. | Validate the selection in a **middleware** before the context is used; accept a client tenant id **only** for SuperAdmin, always validated; ignore it for everyone else. |

### Decisions — ALL CONFIRMED ✅
| # | Decision | Status |
|---|----------|--------|
| G1 | Only **one real tenant** exists today (the hardcoded "SmartIT" client), so backfill into one default tenant is safe. | Assumed true — flag if a 2nd live dataset exists |
| G2 | **Brand/Category/UoM = tenant-owned.** | ✅ Confirmed |
| G3 | **Per-tenant roles.** `Role` gets `TenantId`; `Permission` catalog global; `CreateTenant` seeds each tenant's default roles. | ✅ Confirmed |
| G3b | **SuperAdmin manages any tenant's roles via acting-tenant** (one validated exception). | ✅ Confirmed |
| G3c | **Subscription = future phase.** Zero subscription code now; keep `Tenant` ready. | ✅ Confirmed |
| G4 | **`SuperAdmin` only, no `PlatformAdmin`.** SuperAdmin manages all. | ✅ Confirmed |
| G5 | `Tenant.Id` = **plain `Guid`** (not hybrid int+Guid). | ✅ Confirmed |
| G6 | **Stamp `TenantId` on child/detail/line tables too**; `SaveChanges` auto-stamps it from the acting tenant (like `CreatedById`). | ✅ Confirmed |

---

## 6. Phase 1 checklist (high-level order)

1. Slice 0 — `Tenant` entity + plumbing (nullable, no behaviour change). ✅ app still runs.
2. Slice 1 — `CreateTenant` feature (SuperAdmin-only; seeds the tenant's roles + first admin). **No `PlatformAdmin` role.**
3. Slice 2 — login tenant resolution + token `tenantId` claim + freshness check.
   - Slice 2b — **acting tenant** (`ITenantContext` + middleware) so SuperAdmin can manage any tenant's roles over the Admin.
4. Slice 3 — add `TenantId` + filters, group by group (incl. **per-tenant `Role`**); composite unique indexes.
5. Slice 4 — default tenant + backfill existing data (incl. re-pointing user roles) → NOT NULL.
6. Slice 5 — two-tenant leakage test + `.IgnoreQueryFilters()` / advisory-lock / cache audit.

> Nothing above is implemented yet. This is the plan.
> **✅ ALL decisions confirmed:** `Tenant.Id` = plain `Guid` · `SuperAdmin` only (no PlatformAdmin) · per-tenant roles (`Permission` catalog global) · SuperAdmin manages tenant roles via acting-tenant · Brand/Category/UoM tenant-owned · stamp `TenantId` on child/line tables (auto-stamped in `SaveChanges`) · subscription = future phase (none now).
> **Nothing is open. Ready to implement Slice 0 on your go.**
