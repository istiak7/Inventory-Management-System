using System.Reflection;
using Inventory_Management_System.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Inventory_Management_System.Database
{
    public class AppDbContext : DbContext
    {
        // Platform-global tables: shared by all tenants, so NOT tenant-scoped (no tenant
        // filter, no tenant FK). Everything else that derives from BaseEntity is tenant-owned.
        private static readonly HashSet<Type> PlatformGlobalTypes =
        [
            typeof(AppModule), typeof(AppSubmodule), typeof(AppMenu), typeof(AppMenuAction),
            typeof(Permission), typeof(SeedHistory), typeof(UserRefreshToken),
        ];

        // Tenant-owned tables that ALSO carry a single BranchId and are branch-scoped today.
        // These get a combined tenant+branch filter; StockTransfer (two branches) is separate.
        private static readonly HashSet<Type> BranchScopedTypes =
        [
            typeof(Stock), typeof(InventoryTransaction), typeof(ProductSerial),
            typeof(CustomerSale), typeof(CustomerPayment), typeof(SupplierPurchase),
            typeof(SupplierPayment), typeof(SalesReturn), typeof(PurchaseReturn),
            typeof(WarrantyClaim), typeof(Quotation),
        ];

        private static readonly MethodInfo TenantOnlyFilterMethod =
            typeof(AppDbContext).GetMethod(nameof(ApplyTenantOnlyFilter),
                BindingFlags.Instance | BindingFlags.NonPublic)!;

        // Tenant scoping: a tenant user only sees their own organization's data.
        // Platform users (SuperAdmin, TenantId null) see everything (filter is a no-op),
        // exactly like a branch-less admin sees every branch.
        private readonly bool _filterByTenant;
        private readonly Guid _tenantId;

        // Branch scoping: staff are tied to a single branch and only see that
        // branch's data. Admins (no branch) and system operations see everything.
        private readonly bool _filterByBranch;
        private readonly int _branchId;

        // The logged-in user, stamped on every row they create or change (null = system).
        private readonly int? _currentUserId;

        public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser, ITenantContext tenantContext)
            : base(options)
        {
            // Tenant comes from ITenantContext (own tenant for a normal user; the selected tenant
            // for a SuperAdmin), NOT straight from the claim — so "act as tenant" works.
            _filterByTenant = tenantContext.EffectiveTenantId.HasValue;
            _tenantId = tenantContext.EffectiveTenantId ?? Guid.Empty;
            _filterByBranch = currentUser.BranchId.HasValue;
            _branchId = currentUser.BranchId ?? 0;
            _currentUserId = currentUser.UserId;
        }

        // The tenant this context works for (null = platform view). Used for per-tenant locks.
        public Guid? CurrentTenantId => _filterByTenant ? _tenantId : null;

        // Every BRANCH of the current tenant, and nothing of any other tenant.
        // Use this instead of IgnoreQueryFilters() when a rule must look across all branches
        // (document numbers, uniqueness checks): IgnoreQueryFilters() also switches the tenant
        // filter off, which let one tenant's numbers collide with, and reveal, another's (P-07/P-08).
        public IQueryable<T> AllBranches<T>() where T : BaseEntity =>
            Set<T>().IgnoreQueryFilters().Where(e => !_filterByTenant || e.TenantId == _tenantId);

        private static readonly ValueConverter<DateTime, DateTime> UtcConverter = new(
            v => v.Kind == DateTimeKind.Utc ? v
               : v.Kind == DateTimeKind.Local ? v.ToUniversalTime()
               : DateTime.SpecifyKind(v, DateTimeKind.Utc),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        private static readonly ValueConverter<DateTime?, DateTime?> NullableUtcConverter = new(
            v => v.HasValue
                ? (v.Value.Kind == DateTimeKind.Utc ? v.Value
                   : v.Value.Kind == DateTimeKind.Local ? v.Value.ToUniversalTime()
                   : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc))
                : v,
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

            ApplyTenantAndBranchScoping(modelBuilder);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties())
                {
                    if (property.ClrType == typeof(DateTime))
                        property.SetValueConverter(UtcConverter);
                    else if (property.ClrType == typeof(DateTime?))
                        property.SetValueConverter(NullableUtcConverter);
                }
            }
        }

        // Tenant scoping sits on top of branch scoping. A tenant user only sees their tenant's
        // rows; a platform user (TenantId null) sees everything — exactly like a branch-less
        // admin. This adds, to every tenant-owned BaseEntity table: a TenantId index, a FK to
        // Tenant, and a query filter (tenant-only, or combined tenant+branch for branch tables).
        private void ApplyTenantAndBranchScoping(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var clr = entityType.ClrType;
                if (!typeof(BaseEntity).IsAssignableFrom(clr)) continue;
                if (PlatformGlobalTypes.Contains(clr)) continue;

                // User's tenant index, FK and navigation are defined in UserConfiguration.
                if (clr != typeof(User))
                {
                    modelBuilder.Entity(clr).HasIndex("TenantId");
                    modelBuilder.Entity(clr)
                        .HasOne(typeof(Tenant)).WithMany()
                        .HasForeignKey("TenantId")
                        .OnDelete(DeleteBehavior.Restrict);
                }

                // Branch tables get a combined tenant+branch filter below; every other
                // tenant-owned table gets a tenant-only filter here.
                if (!BranchScopedTypes.Contains(clr) && clr != typeof(StockTransfer))
                    TenantOnlyFilterMethod.MakeGenericMethod(clr).Invoke(this, [modelBuilder]);
            }

            ApplyBranchFilters(modelBuilder);
        }

        // tenant-only: show the row when there is no tenant context (platform) or it matches.
        private void ApplyTenantOnlyFilter<T>(ModelBuilder modelBuilder) where T : class =>
            modelBuilder.Entity<T>().HasQueryFilter(
                e => !_filterByTenant || EF.Property<Guid?>(e, "TenantId") == _tenantId);

        // Branch tables: must match the tenant (if any) AND the branch (if any).
        // When no tenant/branch is set the matching part is a no-op (returns everything).
        private void ApplyBranchFilters(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Stock>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));
            modelBuilder.Entity<InventoryTransaction>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));
            modelBuilder.Entity<ProductSerial>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));
            modelBuilder.Entity<CustomerSale>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));
            modelBuilder.Entity<CustomerPayment>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));
            modelBuilder.Entity<SupplierPurchase>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));
            modelBuilder.Entity<SupplierPayment>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));
            modelBuilder.Entity<SalesReturn>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));
            modelBuilder.Entity<PurchaseReturn>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));
            modelBuilder.Entity<WarrantyClaim>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));
            modelBuilder.Entity<Quotation>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId) && (!_filterByBranch || e.BranchId == _branchId));

            // A transfer touches two branches: staff see it if their branch is either side.
            modelBuilder.Entity<StockTransfer>().HasQueryFilter(e =>
                (!_filterByTenant || e.TenantId == _tenantId)
                && (!_filterByBranch || e.SourceBranchId == _branchId || e.DestinationBranchId == _branchId));
        }

        public override async Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            await SyncSearchTextAsync(cancellationToken);
            StampTenant();
            StampAuditFields();
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            SyncSearchText();
            StampTenant();
            StampAuditFields();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        // New tenant-owned rows get the current tenant automatically, so handlers never have
        // to set TenantId by hand (the same idea as stamping CreatedById). Only a tenant-scoped
        // request stamps; a platform request (SuperAdmin with no tenant) leaves it untouched —
        // when SuperAdmin acts on a tenant, that tenant is the current one and gets stamped.
        private void StampTenant()
        {
            if (!_filterByTenant) return;

            foreach (var entry in ChangeTracker.Entries<BaseEntity>())
            {
                if (entry.State != EntityState.Added) continue;
                if (PlatformGlobalTypes.Contains(entry.Entity.GetType())) continue;
                if (entry.Entity.TenantId is null || entry.Entity.TenantId == Guid.Empty)
                    entry.Entity.TenantId = _tenantId;
            }
        }

        #region Full-text search projection

        private async Task SyncSearchTextAsync(CancellationToken cancellationToken)
        {
            var renamedProductIds = RenamedProductIds();

            if (renamedProductIds.Count > 0)
            {
                var ids = renamedProductIds.ToArray();
                await ProductVariants.Where(v => ids.Contains(v.ProductId)).LoadAsync(cancellationToken);
            }

            var variants = CollectVariantsToReindex(renamedProductIds);
            if (variants.Count == 0) return;

            var names = TrackedProductNames();
            var missing = MissingProductIds(variants, names);

            if (missing.Count > 0)
            {
                var fetched = await Products.AsNoTracking()
                    .Where(p => missing.Contains(p.Id))
                    .Select(p => new { p.Id, p.ProductName })
                    .ToListAsync(cancellationToken);

                foreach (var product in fetched)
                    names[product.Id] = product.ProductName;
            }

            ApplySearchText(variants, names);
        }

        private void SyncSearchText()
        {
            var renamedProductIds = RenamedProductIds();

            if (renamedProductIds.Count > 0)
            {
                var ids = renamedProductIds.ToArray();
                ProductVariants.Where(v => ids.Contains(v.ProductId)).Load();
            }

            var variants = CollectVariantsToReindex(renamedProductIds);
            if (variants.Count == 0) return;

            var names = TrackedProductNames();
            var missing = MissingProductIds(variants, names);

            if (missing.Count > 0)
            {
                var fetched = Products.AsNoTracking()
                    .Where(p => missing.Contains(p.Id))
                    .Select(p => new { p.Id, p.ProductName })
                    .ToList();

                foreach (var product in fetched)
                    names[product.Id] = product.ProductName;
            }

            ApplySearchText(variants, names);
        }

        private HashSet<int> RenamedProductIds()
        {
            var ids = new HashSet<int>();

            foreach (var entry in ChangeTracker.Entries<Product>())
            {
                if (entry.State != EntityState.Modified || entry.Entity.Id == 0) continue;

                var property = entry.Property(p => p.ProductName);
                if (property.IsModified &&
                    !string.Equals(property.OriginalValue, property.CurrentValue, StringComparison.Ordinal))
                {
                    ids.Add(entry.Entity.Id);
                }
            }

            return ids;
        }

        private List<ProductVariant> CollectVariantsToReindex(HashSet<int> renamedProductIds) =>
            [.. ChangeTracker.Entries<ProductVariant>()
                .Where(e => e.State is EntityState.Added or EntityState.Modified
                         || (e.State == EntityState.Unchanged && renamedProductIds.Contains(e.Entity.ProductId)))
                .Select(e => e.Entity)];

        private Dictionary<int, string> TrackedProductNames() =>
            ChangeTracker.Entries<Product>()
                .Where(e => e.State != EntityState.Deleted && e.Entity.Id != 0)
                .ToDictionary(e => e.Entity.Id, e => e.Entity.ProductName);

        private static List<int> MissingProductIds(
            List<ProductVariant> variants,
            Dictionary<int, string> names) =>
            [.. variants
                .Where(v => v.ProductId != 0 && v.Product is null && !names.ContainsKey(v.ProductId))
                .Select(v => v.ProductId)
                .Distinct()];

        private static void ApplySearchText(List<ProductVariant> variants, Dictionary<int, string> names)
        {
            foreach (var variant in variants)
            {
                names.TryGetValue(variant.ProductId, out var productName);
                variant.RebuildSearchText(productName);
            }
        }

        #endregion

        private void StampAuditFields()
        {
            var now = DateTime.UtcNow;

            foreach (var entry in ChangeTracker.Entries<BaseEntity>())
            {
                if (entry.State == EntityState.Added)
                {
                    if (entry.Entity.CreatedAt == default)
                        entry.Entity.CreatedAt = now;
                    entry.Entity.UpDatedAt = now;
                    entry.Entity.CreatedById ??= _currentUserId;
                    entry.Entity.UpdatedById = _currentUserId ?? entry.Entity.CreatedById;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Entity.UpDatedAt = now;
                    entry.Entity.UpdatedById = _currentUserId;
                }
            }
        }

        #region DbSets

        public DbSet<Tenant> Tenants { get; set; }
        public DbSet<Supplier> Suppliers { get; set; }
        public DbSet<Brand> Brands { get; set; }
        public DbSet<UnitOfMeasure> UnitOfMeasures { get; set; }
        public DbSet<ProductCategories> ProductCategories { get; set; }
        public DbSet<ProductSubCategories> ProductSubCategories { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<ProductVariant> ProductVariants { get; set; }
        public DbSet<ProductSerial> ProductSerials { get; set; }
        public DbSet<Branch> Branches { get; set; }
        public DbSet<SupplierPurchase> SupplierPurchases { get; set; }
        public DbSet<SupplierPurchaseDetails> SupplierPurchaseDetails { get; set; }
        public DbSet<SupplierPayment> SupplierPayments { get; set; }
        public DbSet<SupplierPurchasePayment> SupplierPurchasePayments { get; set; }
        public DbSet<SupplierTransaction> SupplierTransactions { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<CustomerSale> CustomerSales { get; set; }
        public DbSet<SaleDetails> SaleDetails { get; set; }
        public DbSet<CustomerPayment> CustomerPayments { get; set; }
        public DbSet<SaleCustomerPayment> SaleCustomerPayments { get; set; }
        public DbSet<CustomerTransaction> CustomerTransactions { get; set; }
        public DbSet<PartySettlement> PartySettlements { get; set; }
        public DbSet<SaleEdit> SaleEdits { get; set; }
        public DbSet<PurchaseEdit> PurchaseEdits { get; set; }
        public DbSet<SalesReturn> SalesReturns { get; set; }
        public DbSet<SalesReturnLine> SalesReturnLines { get; set; }
        public DbSet<PurchaseReturn> PurchaseReturns { get; set; }
        public DbSet<PurchaseReturnLine> PurchaseReturnLines { get; set; }
        public DbSet<PurchaseReturnSerial> PurchaseReturnSerials { get; set; }
        public DbSet<Quotation> Quotations { get; set; }
        public DbSet<QuotationDetails> QuotationDetails { get; set; }
        public DbSet<Stock> Stocks { get; set; }
        public DbSet<InventoryTransaction> InventoryTransactions { get; set; }
        public DbSet<WarrantyClaim> WarrantyClaims { get; set; }
        public DbSet<StockTransfer> StockTransfers { get; set; }
        public DbSet<StockTransferDetails> StockTransferDetails { get; set; }
        public DbSet<ExpenseCategory> ExpenseCategories { get; set; }
        public DbSet<CompanySetting> CompanySettings { get; set; }
        public DbSet<PosSetting> PosSettings { get; set; }
        public DbSet<PosHeldSale> PosHeldSales { get; set; }
        public DbSet<BarcodeSetting> BarcodeSettings { get; set; }
        public DbSet<LabelTemplate> LabelTemplates { get; set; }
        public DbSet<LabelPrintJob> LabelPrintJobs { get; set; }
        public DbSet<AppModule> AppModules { get; set; }
        public DbSet<AppSubmodule> AppSubmodules { get; set; }
        public DbSet<AppMenu> AppMenus { get; set; }
        public DbSet<AppMenuAction> AppMenuActions { get; set; }
        public DbSet<RoleMenuAction> RoleMenuActions { get; set; }
        public DbSet<SeedHistory> SeedHistory { get; set; }
        public DbSet<Expense> Expenses { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<UserRefreshToken> UserRefreshTokens { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<UserPermission> UserPermissions { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<Designation> Designations { get; set; }

        #endregion

    }
}
