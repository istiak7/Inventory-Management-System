namespace Inventory_Management_System.Entities
{
    // How the POS (Point of Sale) screen behaves. There is one row for the whole shop; until an
    // admin saves POS Settings for the first time there is no row and the defaults below apply.
    public class PosSetting : BaseEntity
    {
        public bool IsEnabled { get; set; } = true;

        // The warehouse an admin (who is not tied to one) starts in. Staff always use their own.
        public int? DefaultBranchId { get; set; }
        public Branch? DefaultBranch { get; set; }

        // The "walk-in" customer a sale goes to when the cashier picks nobody.
        public int? DefaultCustomerId { get; set; }
        public Customer? DefaultCustomer { get; set; }

        // Discounts: a changed price or an invoice discount. Also needs the POS "Discount" action.
        public bool AllowDiscount { get; set; } = true;
        // The most that may be given away on one sale, as a percent of the list-price total.
        public decimal MaxDiscountPercent { get; set; } = 100;

        // Added on top of every POS sale (after discount). 0 = no tax.
        public decimal DefaultTaxPercent { get; set; }

        public bool EnableBarcodeScan { get; set; } = true;
        // On: the cashier scans or picks each serial number. Off: the oldest units in stock are used.
        public bool EnableSerialSelection { get; set; } = true;

        // Off: every POS sale must be paid in full at the counter.
        public bool AllowCreditSale { get; set; } = true;
        public bool AllowHold { get; set; } = true;

        public string DefaultPaymentMethod { get; set; } = "Cash";
        // The methods the cashier may choose from (a subset of Shared/PaymentMethods).
        public List<string> PaymentMethods { get; set; } = [.. Shared.PaymentMethods.All];

        // Invoice number of a POS sale: PREFIX-[YEAR-]0001.
        public string InvoicePrefix { get; set; } = "POS";
        public bool InvoiceIncludeYear { get; set; } = true;
        public int InvoiceNumberDigits { get; set; } = 4;

        // Thermal receipt.
        public int ReceiptPaperWidth { get; set; } = 80;   // mm: 58 or 80
        public string ReceiptHeader { get; set; } = string.Empty;
        public string ReceiptFooter { get; set; } = "Thank you for shopping with us.";
        public bool ReceiptShowLogo { get; set; } = true;
        public bool AutoPrintReceipt { get; set; }
        // What prints after a sale: "Receipt" (thermal) or "Invoice" (the A4 sales invoice).
        public string DefaultPrintFormat { get; set; } = "Receipt";
    }
}
