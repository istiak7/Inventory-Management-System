using Inventory_Management_System.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inventory_Management_System.Database.Configurations
{
    public class CompanySettingConfiguration : IEntityTypeConfiguration<CompanySetting>
    {
        public void Configure(EntityTypeBuilder<CompanySetting> builder)
        {
            builder.HasKey(c => c.Id);

            // Each branch has at most one override row. The global default (BranchId == null)
            // is kept single by the save handler, so the index only guards the branch rows.
            builder.HasOne(c => c.Branch)
                .WithMany()
                .HasForeignKey(c => c.BranchId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(c => new { c.TenantId, c.BranchId })
                .IsUnique()
                .HasFilter("\"BranchId\" IS NOT NULL");

            builder.Property(c => c.Name).IsRequired().HasMaxLength(150);
            builder.Property(c => c.Tagline).HasMaxLength(200);
            builder.Property(c => c.Address).HasMaxLength(500);
            builder.Property(c => c.Phone).HasMaxLength(100);
            builder.Property(c => c.Email).HasMaxLength(150);
            builder.Property(c => c.Website).HasMaxLength(200);
            // No length limit: these hold either a short path (/assets/images/…) or an uploaded
            // image as a base64 data-URL, which is far longer than 500 chars. Maps to text.
            builder.Property(c => c.LogoUrl);
            builder.Property(c => c.QrUrl);
            builder.Property(c => c.InvoiceFooter).HasMaxLength(500);
        }
    }
}
