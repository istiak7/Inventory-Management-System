using Inventory_Management_System.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inventory_Management_System.Database.Configurations
{
    public class StockConfiguration : IEntityTypeConfiguration<Stock>
    {
        public void Configure(EntityTypeBuilder<Stock> builder)
        {
            builder.HasKey(s => s.Id);
            builder.Property(s => s.CurrentStock).IsRequired();
            builder.HasIndex(s => new { s.TenantId, s.BranchId, s.ProductVariantId }).IsUnique();

            // Last safety net against overselling: the database itself refuses negative stock.
            builder.ToTable(t => t.HasCheckConstraint("CK_Stocks_CurrentStock_NotNegative", "\"CurrentStock\" >= 0"));

            builder.HasOne(s => s.Branch)
                   .WithMany(b => b.Stocks)
                   .HasForeignKey(s => s.BranchId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(s => s.ProductVariant)
                   .WithMany(v => v.Stocks)
                   .HasForeignKey(s => s.ProductVariantId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class InventoryTransactionConfiguration : IEntityTypeConfiguration<InventoryTransaction>
    {
        public void Configure(EntityTypeBuilder<InventoryTransaction> builder)
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.TransactionType).IsRequired().HasConversion<string>().HasMaxLength(20);
            builder.Property(t => t.QuantityIn).IsRequired();
            builder.Property(t => t.QuantityOut).IsRequired();
            builder.Property(t => t.BalanceAfter).IsRequired();

            builder.HasIndex(t => new { t.BranchId, t.ProductVariantId, t.TransactionDate });

            builder.HasOne(t => t.Branch)
                   .WithMany(b => b.InventoryTransactions)
                   .HasForeignKey(t => t.BranchId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(t => t.ProductVariant)
                   .WithMany(v => v.InventoryTransactions)
                   .HasForeignKey(t => t.ProductVariantId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(t => t.SupplierPurchaseDetails)
                   .WithMany()
                   .HasForeignKey(t => t.SupplierPurchaseDetailsId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class ProductSerialConfiguration : IEntityTypeConfiguration<ProductSerial>
    {
        public void Configure(EntityTypeBuilder<ProductSerial> builder)
        {
            builder.HasKey(s => s.Id);
            builder.Property(s => s.SerialNumber).IsRequired().HasMaxLength(100);
            // Per-tenant unique: a serial number only needs to be unique within an organization.
            builder.HasIndex(s => new { s.TenantId, s.SerialNumber }).IsUnique();
            builder.Property(s => s.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
            builder.Property(s => s.WarrantyDays).IsRequired();

            builder.HasOne(s => s.ProductVariant)
                   .WithMany(v => v.ProductSerials)
                   .HasForeignKey(s => s.ProductVariantId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(s => s.SupplierPurchaseDetails)
                   .WithMany(d => d.ProductSerials)
                   .HasForeignKey(s => s.SupplierPurchaseDetailsId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(s => s.Branch)
                   .WithMany()
                   .HasForeignKey(s => s.BranchId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(s => s.StockTransferDetails)
                   .WithMany()
                   .HasForeignKey(s => s.StockTransferDetailsId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
