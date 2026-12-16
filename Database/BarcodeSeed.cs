using Inventory_Management_System.Entities;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Database
{
    // Start-up work of the Barcode module (Features/Barcodes).
    public static class BarcodeSeed
    {
        private const string TemplatesSeedName = "LabelTemplates.Defaults";
        // Per tenant (P-06): two tenants may sell the same manufacturer barcode. The old index
        // "UX_ProductVariants_Barcode_Lower" was global; it is dropped when found.
        private const string OldIndexName = "UX_ProductVariants_Barcode_Lower";
        private const string IndexName = "UX_ProductVariants_Tenant_Barcode_Lower";

        // The first label templates, written once (SeedHistory). After that they belong to the
        // admins (Barcode & Label Settings) and are never overwritten.
        public static async Task SeedTemplatesAsync(AppDbContext db, CancellationToken cancellationToken)
        {
            if (await db.SeedHistory.AnyAsync(s => s.Name == TemplatesSeedName, cancellationToken)) return;

            if (!await db.LabelTemplates.AnyAsync(cancellationToken))
            {
                db.LabelTemplates.AddRange(
                    // Common A4 sticker sheets (sizes of the usual 24-up and 65-up sheets).
                    new LabelTemplate
                    {
                        Name = "A4 - 24 labels (63.5 x 33.9 mm)",
                        PaperSize = "A4", PaperWidthMm = 210, PaperHeightMm = 297,
                        LabelWidthMm = 63.5m, LabelHeightMm = 33.9m, Columns = 3, Rows = 8,
                        HorizontalGapMm = 2.5m, VerticalGapMm = 0, MarginTopMm = 12.9m, MarginLeftMm = 7.25m,
                        FontSizePt = 8, BarcodeHeightMm = 10, BarcodeWidthPercent = 85,
                    },
                    new LabelTemplate
                    {
                        Name = "A4 - 65 labels (38.1 x 21.2 mm)",
                        PaperSize = "A4", PaperWidthMm = 210, PaperHeightMm = 297,
                        LabelWidthMm = 38.1m, LabelHeightMm = 21.2m, Columns = 5, Rows = 13,
                        HorizontalGapMm = 2.5m, VerticalGapMm = 0, MarginTopMm = 10.7m, MarginLeftMm = 4.75m,
                        FontSizePt = 6, BarcodeHeightMm = 7, BarcodeWidthPercent = 92,
                        ShowCompanyName = false, ShowVariant = false,
                    },
                    // A label printer with a roll: every label is its own page.
                    new LabelTemplate
                    {
                        Name = "Label roll 50 x 25 mm",
                        PaperSize = "Custom", PaperWidthMm = 50, PaperHeightMm = 25,
                        LabelWidthMm = 50, LabelHeightMm = 25, Columns = 1, Rows = 1,
                        FontSizePt = 7, BarcodeHeightMm = 8, BarcodeWidthPercent = 88,
                        ShowCompanyName = false,
                    });
            }

            db.SeedHistory.Add(new SeedHistory { Name = TemplatesSeedName, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync(cancellationToken);
        }

        // One barcode = one product per tenant, whatever the letter case, enforced by the database too.
        // It is not an ordinary migration because an older database may already hold the same
        // barcode twice (nothing stopped that before); there the index cannot be made, the
        // application's own check still stops new duplicates, and this tries again on every
        // start until the old duplicates have been fixed. Never stops the application starting.
        public static async Task EnsureUniqueIndexAsync(AppDbContext db, ILogger? logger, CancellationToken cancellationToken)
        {
            try
            {
#pragma warning disable EF1002 // Safe: only the constant index name is put into the SQL.
                await db.Database.ExecuteSqlRawAsync($"""
                    DO $$
                    BEGIN
                        DROP INDEX IF EXISTS "{OldIndexName}";
                        IF NOT EXISTS (SELECT 1 FROM pg_indexes WHERE schemaname = current_schema() AND indexname = '{IndexName}')
                           AND NOT EXISTS (SELECT 1 FROM "ProductVariants" WHERE "Barcode" <> ''
                                           GROUP BY "TenantId", lower("Barcode") HAVING count(*) > 1)
                        THEN
                            CREATE UNIQUE INDEX "{IndexName}" ON "ProductVariants" ("TenantId", lower("Barcode")) WHERE "Barcode" <> '';
                        END IF;
                    END $$;
                    """, cancellationToken);
#pragma warning restore EF1002

                var duplicates = await db.ProductVariants.AsNoTracking()
                    .Where(v => v.Barcode != "")
                    .GroupBy(v => new { v.TenantId, Barcode = v.Barcode.ToLower() })
                    .CountAsync(g => g.Count() > 1, cancellationToken);
                if (duplicates > 0)
                    logger?.LogWarning(
                        "{Count} barcode(s) are used by more than one product, so the unique barcode index was not created. " +
                        "Give those products different barcodes; the index is created on the next start.", duplicates);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger?.LogError(ex, "Could not create the unique barcode index");
            }
        }
    }
}
