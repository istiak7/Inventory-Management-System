using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Shared;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Pos.Shared
{
    // The POS pages and the action codes the handlers check themselves (System Setup -> Menu Action).
    public static class PosPage
    {
        public const string Route = "/pos";
        public const string SettingsRoute = "/pos-settings";

        // Giving a discount or changing a price is not one API route, so the checkout checks
        // this action on the POS page itself.
        public const string DiscountAction = "discount";
    }

    public static class PosPrintFormats
    {
        public const string Receipt = "Receipt";
        public const string Invoice = "Invoice";
        public static readonly string[] All = [Receipt, Invoice];
    }

    public static class PosSettingsReader
    {
        // The saved settings, or the built-in defaults while nothing has been saved yet.
        public static async Task<PosSetting> LoadAsync(AppDbContext db, CancellationToken cancellationToken) =>
            await db.PosSettings.AsNoTracking().OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken)
            ?? new PosSetting();

        // Start of a POS invoice number for a sale made now, e.g. "POS-2026-".
        public static string InvoicePrefixFor(PosSetting settings, DateTime saleDate) =>
            settings.InvoiceIncludeYear
                ? $"{settings.InvoicePrefix}-{BusinessClock.ToLocal(saleDate).Year}-"
                : $"{settings.InvoicePrefix}-";

        public static async Task<PosSettingsResponse> ToResponseAsync(
            AppDbContext db, PosSetting s, CancellationToken cancellationToken)
        {
            var branchName = s.DefaultBranchId is int branchId
                ? await db.Branches.AsNoTracking().Where(b => b.Id == branchId).Select(b => b.Name).FirstOrDefaultAsync(cancellationToken)
                : null;

            var customer = s.DefaultCustomerId is int customerId
                ? await db.Customers.AsNoTracking().Where(c => c.Id == customerId)
                    .Select(c => new { c.Name, c.PhoneNumber }).FirstOrDefaultAsync(cancellationToken)
                : null;

            return new PosSettingsResponse(
                s.IsEnabled,
                s.DefaultBranchId, branchName,
                s.DefaultCustomerId, customer?.Name, customer?.PhoneNumber,
                s.AllowDiscount, s.MaxDiscountPercent, s.DefaultTaxPercent,
                s.EnableBarcodeScan, s.EnableSerialSelection,
                s.AllowCreditSale, s.AllowHold,
                s.DefaultPaymentMethod, s.PaymentMethods, PaymentMethods.All,
                s.InvoicePrefix, s.InvoiceIncludeYear, s.InvoiceNumberDigits,
                s.ReceiptPaperWidth, s.ReceiptHeader, s.ReceiptFooter, s.ReceiptShowLogo,
                s.AutoPrintReceipt, s.DefaultPrintFormat,
                // Id 0 = these are the defaults, nothing has been saved yet.
                IsSaved: s.Id != 0);
        }
    }

    public sealed record PosSettingsResponse(
        bool IsEnabled,
        int? DefaultBranchId,
        string? DefaultBranchName,
        int? DefaultCustomerId,
        string? DefaultCustomerName,
        string? DefaultCustomerPhone,
        bool AllowDiscount,
        decimal MaxDiscountPercent,
        decimal DefaultTaxPercent,
        bool EnableBarcodeScan,
        bool EnableSerialSelection,
        bool AllowCreditSale,
        bool AllowHold,
        string DefaultPaymentMethod,
        IReadOnlyList<string> PaymentMethods,
        // Every method the shop knows, so the settings page can offer them all.
        IReadOnlyList<string> AvailablePaymentMethods,
        string InvoicePrefix,
        bool InvoiceIncludeYear,
        int InvoiceNumberDigits,
        int ReceiptPaperWidth,
        string ReceiptHeader,
        string ReceiptFooter,
        bool ReceiptShowLogo,
        bool AutoPrintReceipt,
        string DefaultPrintFormat,
        bool IsSaved
    );
}
