using Inventory_Management_System.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inventory_Management_System.Database.Configurations
{
    public class PosSettingConfiguration : IEntityTypeConfiguration<PosSetting>
    {
        public void Configure(EntityTypeBuilder<PosSetting> builder)
        {
            builder.HasKey(s => s.Id);

            builder.Property(s => s.MaxDiscountPercent).HasPrecision(5, 2);
            builder.Property(s => s.DefaultTaxPercent).HasPrecision(5, 2);
            builder.Property(s => s.DefaultPaymentMethod).IsRequired().HasMaxLength(30);
            builder.Property(s => s.InvoicePrefix).IsRequired().HasMaxLength(10);
            builder.Property(s => s.ReceiptHeader).HasMaxLength(300);
            builder.Property(s => s.ReceiptFooter).HasMaxLength(300);
            builder.Property(s => s.DefaultPrintFormat).IsRequired().HasMaxLength(20);

            builder.ToTable(t =>
            {
                t.HasCheckConstraint("CK_PosSettings_MaxDiscountPercent", "\"MaxDiscountPercent\" >= 0 AND \"MaxDiscountPercent\" <= 100");
                t.HasCheckConstraint("CK_PosSettings_DefaultTaxPercent", "\"DefaultTaxPercent\" >= 0 AND \"DefaultTaxPercent\" <= 100");
            });

            // Deleting the warehouse or the customer only clears the default, never the settings.
            builder.HasOne(s => s.DefaultBranch)
                   .WithMany()
                   .HasForeignKey(s => s.DefaultBranchId)
                   .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne(s => s.DefaultCustomer)
                   .WithMany()
                   .HasForeignKey(s => s.DefaultCustomerId)
                   .OnDelete(DeleteBehavior.SetNull);
        }
    }

    public class PosHeldSaleConfiguration : IEntityTypeConfiguration<PosHeldSale>
    {
        public void Configure(EntityTypeBuilder<PosHeldSale> builder)
        {
            builder.HasKey(h => h.Id);

            builder.Property(h => h.CustomerName).HasMaxLength(200);
            builder.Property(h => h.Note).HasMaxLength(200);
            builder.Property(h => h.TotalAmount).HasPrecision(18, 2);
            builder.Property(h => h.CartJson).IsRequired().HasColumnType("jsonb");

            // The held list is always read per warehouse.
            builder.HasIndex(h => h.BranchId);

            builder.HasOne(h => h.Branch)
                   .WithMany()
                   .HasForeignKey(h => h.BranchId)
                   .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(h => h.Customer)
                   .WithMany()
                   .HasForeignKey(h => h.CustomerId)
                   .OnDelete(DeleteBehavior.SetNull);
        }
    }
}
