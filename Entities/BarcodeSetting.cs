namespace Inventory_Management_System.Entities
{
    // How product barcodes are made and which label layout is used first. There is one row for
    // the whole shop; until an admin saves Barcode & Label Settings there is no row and the
    // defaults below apply. The barcode itself lives on ProductVariant.Barcode.
    public class BarcodeSetting : BaseEntity
    {
        // Code128, Ean13 or UpcA (see Features/Barcodes/Shared/BarcodeRules.cs).
        public string DefaultFormat { get; set; } = "Code128";

        // On: a new product or variant saved without a barcode gets one made for it.
        public bool AutoGenerate { get; set; } = true;

        // Put in front of generated Code 128 barcodes, e.g. "SM". EAN-13 and UPC-A are digits only.
        public string Prefix { get; set; } = string.Empty;

        // The layout the Print Barcode page opens with.
        public int? DefaultLabelTemplateId { get; set; }
        public LabelTemplate? DefaultLabelTemplate { get; set; }
    }

    // One label layout: the paper, the grid of labels on it and what each label shows.
    // All sizes are in millimetres.
    public class LabelTemplate : BaseEntity
    {
        public required string Name { get; set; }

        // "A4", "A5" or "Custom". The width and height are stored for all three.
        public string PaperSize { get; set; } = "A4";
        public decimal PaperWidthMm { get; set; } = 210;
        public decimal PaperHeightMm { get; set; } = 297;

        public decimal LabelWidthMm { get; set; }
        public decimal LabelHeightMm { get; set; }
        public int Columns { get; set; } = 1;
        public int Rows { get; set; } = 1;
        public decimal HorizontalGapMm { get; set; }
        public decimal VerticalGapMm { get; set; }
        // From the paper's top-left corner to the first label.
        public decimal MarginTopMm { get; set; }
        public decimal MarginLeftMm { get; set; }

        public decimal FontSizePt { get; set; } = 8;
        public decimal BarcodeHeightMm { get; set; } = 10;
        // How much of the label's width the bars may use.
        public int BarcodeWidthPercent { get; set; } = 90;

        public bool ShowCompanyName { get; set; } = true;
        public bool ShowProductName { get; set; } = true;
        public bool ShowSku { get; set; }
        public bool ShowBarcode { get; set; } = true;
        // The digits / text under the bars.
        public bool ShowBarcodeText { get; set; } = true;
        public bool ShowPrice { get; set; } = true;
        public bool ShowVariant { get; set; } = true;
        public bool ShowSerial { get; set; } = true;
    }

    // One print (or PDF download) of labels, kept so the same labels can be printed again.
    public class LabelPrintJob : BaseEntity
    {
        public int? LabelTemplateId { get; set; }
        public LabelTemplate? LabelTemplate { get; set; }
        // Kept as text too, so the list still reads well after a template is deleted.
        public string TemplateName { get; set; } = string.Empty;

        public int ProductCount { get; set; }
        public int TotalLabels { get; set; }
        // Short text for the list, e.g. "Dell XPS 13 x3, Mouse x10".
        public string Summary { get; set; } = string.Empty;

        // What was printed: [{ "variantId": 1, "quantity": 3, "serialNumbers": [] }].
        public string ItemsJson { get; set; } = "[]";
    }
}
