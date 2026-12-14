using Inventory_Management_System.Entities;
using Inventory_Management_System.Entities.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inventory_Management_System.Database.Configurations
{
    public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
    {
        public void Configure(EntityTypeBuilder<Customer> builder)
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Group).HasMaxLength(100);
            builder.Property(c => c.Name).IsRequired().HasMaxLength(100);
            builder.Property(c => c.Description).HasMaxLength(500);
            builder.Property(c => c.PhoneNumber).IsRequired().HasMaxLength(20);
            builder.Property(c => c.Email).HasMaxLength(100);
            builder.Property(c => c.Address).HasMaxLength(250);
            builder.Property(c => c.NID).HasMaxLength(20);
            builder.Property(c => c.OpeningBalance).IsRequired().HasPrecision(18, 2);
            // Per-tenant unique: two tenants may each have a customer with the same phone number.
            builder.HasIndex(c => new { c.TenantId, c.PhoneNumber }).IsUnique();

            // One supplier row per customer at most. Deleting the supplier only unlinks.
            builder.HasOne(c => c.Supplier)
                   .WithOne(s => s.Customer)
                   .HasForeignKey<Customer>(c => c.SupplierId)
                   .OnDelete(DeleteBehavior.SetNull);
        }
    }

    public class PartySettlementConfiguration : IEntityTypeConfiguration<PartySettlement>
    {
        public void Configure(EntityTypeBuilder<PartySettlement> builder)
        {
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Amount).HasPrecision(18, 2);

            builder.HasOne(p => p.Customer).WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(p => p.Supplier).WithMany().HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(p => p.CustomerPayment).WithMany().HasForeignKey(p => p.CustomerPaymentId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(p => p.SupplierPayment).WithMany().HasForeignKey(p => p.SupplierPaymentId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(p => p.SourceSale).WithMany().HasForeignKey(p => p.SourceSaleId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(p => p.SourcePurchase).WithMany().HasForeignKey(p => p.SourcePurchaseId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(p => p.ReversalOf).WithMany().HasForeignKey(p => p.ReversalOfId).OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(p => p.CustomerPaymentId).IsUnique();
            builder.HasIndex(p => p.SupplierPaymentId).IsUnique();
        }
    }

    public class CustomerSaleConfiguration : IEntityTypeConfiguration<CustomerSale>
    {
        public void Configure(EntityTypeBuilder<CustomerSale> builder)
        {
            builder.HasKey(s => s.Id); 
            builder.Property(s => s.CustomerId).IsRequired();
            builder.Property(s => s.BranchId).IsRequired();
            builder.Property(s => s.InvoiceNumber).IsRequired().HasMaxLength(100);
            // Per-tenant unique: invoice numbers only need to be unique within an organization.
            builder.HasIndex(s => new { s.TenantId, s.InvoiceNumber }).IsUnique();
            builder.Property(s => s.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
            builder.Property(s => s.SaleType).IsRequired().HasConversion<string>().HasMaxLength(20);
            builder.Property(s => s.Remarks).HasMaxLength(500);   
            builder.Property(s => s.VoidReason).HasMaxLength(500);
            builder.Property(s => s.SubTotal).HasPrecision(18, 2);
            builder.Property(s => s.DiscountAmount).HasPrecision(18, 2);
            builder.Property(s => s.TaxAmount).HasPrecision(18, 2);
            builder.Property(s => s.TotalAmount).HasPrecision(18, 2);
            builder.Property(s => s.PaidAmount).HasPrecision(18, 2);
            builder.Property(s => s.DueAmount).HasPrecision(18, 2);
            builder.Property(s => s.ReturnedAmount).HasPrecision(18, 2);
            builder.Property(s => s.Source).IsRequired().HasConversion<string>().HasMaxLength(20)
                   .HasDefaultValue(SaleSource.Standard);
            builder.Property(s => s.IdempotencyKey).HasMaxLength(64);
            // One sale per checkout key, enforced by the database as the last line of defence.
            builder.HasIndex(s => s.IdempotencyKey)
                   .IsUnique()
                   .HasFilter("\"IdempotencyKey\" IS NOT NULL");

            builder.HasOne(s => s.Customer)
                   .WithMany(c => c.CustomerSales)
                   .HasForeignKey(s => s.CustomerId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(s => s.Branch)
                   .WithMany(b => b.CustomerSales)
                   .HasForeignKey(s => s.BranchId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class SaleDetailsConfiguration : IEntityTypeConfiguration<SaleDetails>
    {
        public void Configure(EntityTypeBuilder<SaleDetails> builder)
        {
            builder.HasKey(d => d.Id);
            builder.Property(d => d.SaleId).IsRequired();
            builder.Property(d => d.Quantity).IsRequired();
            builder.Property(d => d.UnitPrice).HasPrecision(18, 2);
            builder.Property(d => d.UnitCost).HasPrecision(18, 2);
            builder.Property(d => d.TotalAmount).HasPrecision(18, 2);
            builder.Property(d => d.Status).IsRequired().HasConversion<string>().HasMaxLength(20);

            builder.HasOne(d => d.CustomerSale)
                   .WithMany(s => s.SaleDetails)
                   .HasForeignKey(d => d.SaleId)
                   .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(d => d.ProductVariant)
                   .WithMany(v => v.SaleDetails)
                   .HasForeignKey(d => d.ProductVariantId)
                   .OnDelete(DeleteBehavior.Restrict);

            // A unit is on at most one live sale line. A voided or fully returned line keeps its
            // serial for the record, but no longer blocks the unit from being sold again.
            builder.HasOne(d => d.ProductSerial)
                   .WithMany()
                   .HasForeignKey(d => d.ProductSerialId)
                   .OnDelete(DeleteBehavior.ClientSetNull);
            builder.HasIndex(d => d.ProductSerialId)
                   .IsUnique()
                   .HasDatabaseName("IX_SaleDetails_ProductSerialId")
                   .HasFilter("\"Status\" <> 'Voided' AND \"ReturnedQuantity\" < \"Quantity\"");
        }
    }

    public class CustomerPaymentConfiguration : IEntityTypeConfiguration<CustomerPayment>
    {
        public void Configure(EntityTypeBuilder<CustomerPayment> builder)
        {
            builder.HasKey(p => p.Id); 
            builder.Property(p => p.PaymentMethod).IsRequired().HasMaxLength(50);
            builder.Property(p => p.Amount).HasPrecision(18, 2);
            builder.Property(p => p.Remarks).HasMaxLength(500);   
            // A "Reversal" payment points at the cash receipt it takes back (see SaleReceiptReversal).
            builder.HasOne(p => p.ReversalOf).WithMany().HasForeignKey(p => p.ReversalOfId).OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(p => p.Customer)
                   .WithMany(c => c.CustomerPayments)
                   .HasForeignKey(p => p.CustomerId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(p => p.Branch)
                   .WithMany(b => b.CustomerPayments)
                   .HasForeignKey(p => p.BranchId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class SaleCustomerPaymentConfiguration : IEntityTypeConfiguration<SaleCustomerPayment>
    {
        public void Configure(EntityTypeBuilder<SaleCustomerPayment> builder)
        {
            builder.HasKey(sp => sp.Id);
            builder.Property(sp => sp.Amount).HasPrecision(18, 2);
            builder.Property(sp => sp.Discount).HasPrecision(18, 2);

            builder.HasOne(sp => sp.CustomerSale)
                   .WithMany(s => s.SaleCustomerPayments)
                   .HasForeignKey(sp => sp.SaleId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(sp => sp.CustomerPayment)
                   .WithMany(p => p.SaleCustomerPayments)
                   .HasForeignKey(sp => sp.CustomerPaymentId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class CustomerTransactionConfiguration : IEntityTypeConfiguration<CustomerTransaction>
    {
        public void Configure(EntityTypeBuilder<CustomerTransaction> builder)
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.TransactionType).IsRequired().HasMaxLength(20);
            builder.Property(t => t.Debit).HasPrecision(18, 2);
            builder.Property(t => t.Credit).HasPrecision(18, 2);
            builder.Property(t => t.BalanceAfter).HasPrecision(18, 2);

            builder.HasIndex(t => new { t.CustomerId, t.TransactionDate });

            builder.HasOne(t => t.Customer)
                   .WithMany(c => c.CustomerTransactions)
                   .HasForeignKey(t => t.CustomerId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(t => t.CustomerSale)
                   .WithMany()
                   .HasForeignKey(t => t.SaleId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(t => t.CustomerPayment)
                   .WithMany()
                   .HasForeignKey(t => t.CustomerPaymentId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
