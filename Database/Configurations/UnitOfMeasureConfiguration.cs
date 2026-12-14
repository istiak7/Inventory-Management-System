using Inventory_Management_System.Shared.Search;
using Inventory_Management_System.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inventory_Management_System.Database.Configurations
{
    public class UnitOfMeasureConfiguration : IEntityTypeConfiguration<UnitOfMeasure>
    {
        public void Configure(EntityTypeBuilder<UnitOfMeasure> builder)
        {
            builder.ToTable("UnitOfMeasures");
            builder.HasKey(u => u.Id);
            builder.Property(u => u.Name).IsRequired().HasMaxLength(100);
            builder.Property(u => u.ShortName).IsRequired().HasMaxLength(20);
            builder.Property(u => u.Description).HasMaxLength(500);

            builder.Property(u => u.SearchVector)
                .HasColumnType("tsvector")
                .HasComputedColumnSql(FullTextSearch.LookupVectorSql(nameof(UnitOfMeasure.Name), nameof(UnitOfMeasure.ShortName), nameof(UnitOfMeasure.Description)), stored: true);
            builder.HasIndex(u => u.SearchVector).HasMethod("GIN");

            builder.HasIndex(u => new { u.TenantId, u.Name }).IsUnique();
            builder.HasIndex(u => new { u.TenantId, u.ShortName }).IsUnique();

            // A unit that products use can never be deleted.
            builder.HasMany(u => u.Products)
                   .WithOne(p => p.UnitOfMeasure)
                   .HasForeignKey(p => p.UnitOfMeasureId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
