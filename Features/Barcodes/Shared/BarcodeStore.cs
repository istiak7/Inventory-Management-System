using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Microsoft.EntityFrameworkCore;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Features.Barcodes.Shared
{
    // The barcode work that needs the database: reading the settings, checking that a barcode
    // is free, making a new one and finding the product a scanned code means.
    public static class BarcodeStore
    {
        // The saved settings, or the built-in defaults while nothing has been saved yet.
        public static async Task<BarcodeSetting> LoadSettingsAsync(AppDbContext db, CancellationToken cancellationToken) =>
            await db.BarcodeSettings.AsNoTracking().OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken)
            ?? new BarcodeSetting();

        // Null when no other variant uses this barcode, otherwise the message to show.
        // A barcode may also not be another variant's SKU: a scan looks both up, so the same
        // text on two products could not be told apart.
        public static async Task<string?> FindClashAsync(
            AppDbContext db, string barcode, int exceptVariantId, CancellationToken cancellationToken)
        {
            var lowered = barcode.ToLower();
            var clash = await db.ProductVariants.AsNoTracking()
                .Where(v => v.Id != exceptVariantId
                            && (v.Barcode.ToLower() == lowered || v.SKU.ToLower() == lowered))
                .OrderByDescending(v => v.Barcode.ToLower() == lowered)
                .Select(v => new { v.SKU, v.Product.ProductName, SameBarcode = v.Barcode.ToLower() == lowered })
                .FirstOrDefaultAsync(cancellationToken);

            if (clash is null) return null;
            return clash.SameBarcode
                ? $"Barcode '{barcode}' is already used by {clash.ProductName} ({clash.SKU})."
                : $"Barcode '{barcode}' is the SKU of {clash.ProductName}. Choose a different barcode.";
        }

        // Checks a hand-typed barcode. Returns the cleaned barcode, or the message to show.
        public static async Task<(string Barcode, string? Error)> CheckManualAsync(
            AppDbContext db, string? typed, int exceptVariantId, CancellationToken cancellationToken)
        {
            var barcode = BarcodeRules.Normalize(typed);
            if (barcode.Length == 0) return (barcode, null);

            var error = BarcodeRules.Validate(barcode)
                        ?? await FindClashAsync(db, barcode, exceptVariantId, cancellationToken);
            return (barcode, error);
        }

        // A new barcode nobody uses yet. "reserved" holds the ones given out earlier in the same
        // request (they are not saved yet, so the database check cannot see them).
        public static async Task<string?> GenerateAsync(
            AppDbContext db, string format, string prefix, int variantId,
            HashSet<string>? reserved, CancellationToken cancellationToken)
        {
            for (var attempt = 0; attempt < 10; attempt++)
            {
                var candidate = BarcodeRules.Build(format, prefix, variantId, attempt);
                if (reserved is not null && reserved.Contains(candidate.ToLower())) continue;
                if (await FindClashAsync(db, candidate, variantId, cancellationToken) is not null) continue;

                reserved?.Add(candidate.ToLower());
                return candidate;
            }
            return null;
        }

        // Gives a just-saved variant its barcode when it has none and automatic generation is on.
        // A failure here is only logged: the product itself is already saved, and a barcode can
        // be made later from the Print Barcode page.
        public static async Task AutoAssignAsync(
            AppDbContext db, ProductVariant variant, ILogger logger, CancellationToken cancellationToken)
        {
            if (variant.Barcode.Length > 0) return;
            try
            {
                var settings = await LoadSettingsAsync(db, cancellationToken);
                if (!settings.AutoGenerate) return;

                var barcode = await GenerateAsync(db, settings.DefaultFormat, settings.Prefix, variant.Id, null, cancellationToken);
                if (barcode is null) return;

                variant.Barcode = barcode;
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                variant.Barcode = string.Empty;
                logger.LogWarning(ex, "Could not generate a barcode for variant {VariantId}", variant.Id);
            }
        }

        // The products a scanned or typed code means: by barcode first, then by SKU. Only products
        // still in use are found. More than one id = the code is not unique (old data).
        public static async Task<List<int>> FindVariantIdsAsync(
            AppDbContext db, string code, CancellationToken cancellationToken)
        {
            const int active = (int)EntityStatus.Active;
            var forms = BarcodeRules.ScanForms(code);

            var matches = await db.ProductVariants.AsNoTracking()
                .Where(v => v.IsActive == active && v.Product.IsActive == active)
                .Where(v => forms.Contains(v.Barcode.ToLower()) || forms.Contains(v.SKU.ToLower()))
                .Select(v => new { v.Id, IsBarcode = forms.Contains(v.Barcode.ToLower()) })
                .Take(5)
                .ToListAsync(cancellationToken);

            // A barcode match wins over a SKU match that happens to share the same text.
            var byBarcode = matches.Where(m => m.IsBarcode).Select(m => m.Id).ToList();
            return byBarcode.Count > 0 ? byBarcode : matches.Select(m => m.Id).ToList();
        }
    }
}
