using System.Text.Json.Serialization;
using Inventory_Management_System.Entities;

namespace Inventory_Management_System.Features.Barcodes.Shared
{
    public sealed record BarcodeSettingsResponse(
        string DefaultFormat,
        bool AutoGenerate,
        string Prefix,
        int? DefaultLabelTemplateId,
        // Every format the system can make, so the settings page can offer them all.
        IReadOnlyList<string> AvailableFormats,
        // Products that still have no barcode of their own (their SKU is printed instead).
        int VariantsWithoutBarcode,
        bool IsSaved
    );

    public sealed record LabelTemplateResponse(
        int Id,
        string Name,
        string PaperSize,
        decimal PaperWidthMm,
        decimal PaperHeightMm,
        decimal LabelWidthMm,
        decimal LabelHeightMm,
        int Columns,
        int Rows,
        decimal HorizontalGapMm,
        decimal VerticalGapMm,
        decimal MarginTopMm,
        decimal MarginLeftMm,
        decimal FontSizePt,
        decimal BarcodeHeightMm,
        int BarcodeWidthPercent,
        bool ShowCompanyName,
        bool ShowProductName,
        bool ShowSku,
        bool ShowBarcode,
        bool ShowBarcodeText,
        bool ShowPrice,
        bool ShowVariant,
        bool ShowSerial,
        bool IsDefault
    )
    {
        public static LabelTemplateResponse From(LabelTemplate t, int? defaultTemplateId) => new(
            t.Id, t.Name, t.PaperSize, t.PaperWidthMm, t.PaperHeightMm,
            t.LabelWidthMm, t.LabelHeightMm, t.Columns, t.Rows,
            t.HorizontalGapMm, t.VerticalGapMm, t.MarginTopMm, t.MarginLeftMm,
            t.FontSizePt, t.BarcodeHeightMm, t.BarcodeWidthPercent,
            t.ShowCompanyName, t.ShowProductName, t.ShowSku, t.ShowBarcode, t.ShowBarcodeText,
            t.ShowPrice, t.ShowVariant, t.ShowSerial,
            t.Id == defaultTemplateId);
    }

    // One line of a print job as it is stored (LabelPrintJob.ItemsJson) and sent by the page.
    public sealed class LabelJobItem
    {
        public int VariantId { get; set; }
        // Used when no serial numbers are listed.
        public int Quantity { get; set; } = 1;
        // One label per serial number; its barcode is the serial itself.
        public List<string> SerialNumbers { get; set; } = [];

        [JsonIgnore]
        public int LabelCount => SerialNumbers.Count > 0 ? SerialNumbers.Count : Quantity;
    }

    // A print job's line with the product as it is today, ready to print again.
    public sealed record LabelItemResponse(
        int VariantId,
        int ProductId,
        string ProductName,
        string SKU,
        string Barcode,
        decimal SellingPrice,
        bool IsSerialized,
        string AttributesJson,
        int Quantity,
        IReadOnlyList<string> SerialNumbers
    );

    public sealed record LabelPrintJobListItem(
        int Id,
        DateTime CreatedAt,
        string? CreatedByName,
        string TemplateName,
        int ProductCount,
        int TotalLabels,
        string Summary
    );

    public sealed record LabelPrintJobResponse(
        int Id,
        DateTime CreatedAt,
        int? LabelTemplateId,
        string TemplateName,
        int TotalLabels,
        IReadOnlyList<LabelItemResponse> Items
    );

    public sealed record GenerateBarcodesResponse(
        int Updated,
        IReadOnlyList<GeneratedBarcode> Items,
        IReadOnlyList<SkippedBarcode> Skipped
    );

    public sealed record GeneratedBarcode(int VariantId, string Barcode);
    public sealed record SkippedBarcode(int VariantId, string SKU, string Reason);
}
