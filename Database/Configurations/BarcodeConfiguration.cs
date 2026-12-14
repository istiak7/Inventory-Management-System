using Inventory_Management_System.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inventory_Management_System.Database.Configurations
{
    public class BarcodeSettingConfiguration : IEntityTypeConfiguration<BarcodeSetting>
    {
        public void Configure(EntityTypeBuilder<BarcodeSetting> builder)
        {
            builder.HasKey(s => s.Id);
            builder.Property(s => s.DefaultFormat).IsRequired().HasMaxLength(20);
            builder.Property(s => s.Prefix).IsRequired().HasMaxLength(10);

            // Deleting the template only clears the default, never the settings.
            builder.HasOne(s => s.DefaultLabelTemplate)
                   .WithMany()
                   .HasForeignKey(s => s.DefaultLabelTemplateId)
                   .OnDelete(DeleteBehavior.SetNull);
        }
    }

    public class LabelTemplateConfiguration : IEntityTypeConfiguration<LabelTemplate>
    {
        public void Configure(EntityTypeBuilder<LabelTemplate> builder)
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Name).IsRequired().HasMaxLength(100);
            builder.HasIndex(t => new { t.TenantId, t.Name }).IsUnique();
            builder.Property(t => t.PaperSize).IsRequired().HasMaxLength(10);

            builder.Property(t => t.PaperWidthMm).HasPrecision(7, 2);
            builder.Property(t => t.PaperHeightMm).HasPrecision(7, 2);
            builder.Property(t => t.LabelWidthMm).HasPrecision(7, 2);
            builder.Property(t => t.LabelHeightMm).HasPrecision(7, 2);
            builder.Property(t => t.HorizontalGapMm).HasPrecision(7, 2);
            builder.Property(t => t.VerticalGapMm).HasPrecision(7, 2);
            builder.Property(t => t.MarginTopMm).HasPrecision(7, 2);
            builder.Property(t => t.MarginLeftMm).HasPrecision(7, 2);
            builder.Property(t => t.FontSizePt).HasPrecision(5, 2);
            builder.Property(t => t.BarcodeHeightMm).HasPrecision(7, 2);
        }
    }

    public class LabelPrintJobConfiguration : IEntityTypeConfiguration<LabelPrintJob>
    {
        public void Configure(EntityTypeBuilder<LabelPrintJob> builder)
        {
            builder.HasKey(j => j.Id);
            builder.Property(j => j.TemplateName).IsRequired().HasMaxLength(100);
            builder.Property(j => j.Summary).IsRequired().HasMaxLength(300);
            builder.Property(j => j.ItemsJson).IsRequired().HasColumnType("jsonb");

            // The history is always read newest first.
            builder.HasIndex(j => j.CreatedAt);

            // A deleted template keeps its print history (the name stays on the job).
            builder.HasOne(j => j.LabelTemplate)
                   .WithMany()
                   .HasForeignKey(j => j.LabelTemplateId)
                   .OnDelete(DeleteBehavior.SetNull);
        }
    }
}
