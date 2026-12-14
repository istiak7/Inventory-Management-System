using Inventory_Management_System.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Inventory_Management_System.Database
{
    public class AppDbContext : DbContext
    {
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

        public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser)
            : base(options)
        {
            _filterByTenant = currentUser.TenantId.HasValue;
            _tenantId = currentUser.TenantId ?? Guid.Empty;
            _filterByBranch = currentUser.BranchId.HasValue;
            _branchId = currentUser.BranchId ?? 0;
            _currentUserId = currentUser.UserId;
        }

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

            ApplyBranchFilters(modelBuilder);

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

        // Only rows of the current user's branch are visible when a branch is set.
        // When no branch is set (admin/system) the filter is a no-op (returns everything).
        private void ApplyBranchFilters(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Stock>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);
            modelBuilder.Entity<InventoryTransaction>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);
            modelBuilder.Entity<ProductSerial>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);
            modelBuilder.Entity<CustomerSale>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);
            modelBuilder.Entity<CustomerPayment>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);
            modelBuilder.Entity<SupplierPurchase>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);
            modelBuilder.Entity<SupplierPayment>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);
            modelBuilder.Entity<SalesReturn>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);
            modelBuilder.Entity<PurchaseReturn>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);
            modelBuilder.Entity<WarrantyClaim>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);
            modelBuilder.Entity<Quotation>()
                .HasQueryFilter(e => !_filterByBranch || e.BranchId == _branchId);

            // A transfer touches two branches: staff see it if their branch is either side.
            modelBuilder.Entity<StockTransfer>()
                .HasQueryFilter(e => !_filterByBranch
                    || e.SourceBranchId == _branchId
                    || e.DestinationBranchId == _branchId);
        }

        public override async Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            await SyncSearchTextAsync(cancellationToken);
            StampAuditFields();
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            SyncSearchText();
            StampAuditFields();
            return base.SaveChanges(acceptAllChangesOnSuccess);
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
