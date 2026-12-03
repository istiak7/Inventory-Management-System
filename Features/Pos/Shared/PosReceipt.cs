using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Entities.Common;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Pos.Shared
{
    // Everything the POS screen needs to show and print a completed sale.
    public sealed record PosReceiptResponse(
        int SaleId,
        string InvoiceNumber,
        DateTime SaleDate,
        int BranchId,
        string BranchName,
        int CustomerId,
        string CustomerName,
        string CustomerPhoneNumber,
        string? CashierName,
        string SaleType,
        string? PaymentMethod,
        decimal SubTotal,
        decimal DiscountAmount,
        decimal TaxAmount,
        decimal TotalAmount,
        decimal PaidAmount,
        decimal DueAmount,
        // What the customer handed over and what they got back (this checkout only).
        decimal AmountReceived,
        decimal ChangeAmount,
        string? Remarks,
        IReadOnlyList<PosReceiptLine> Items,
        // True when this answer repeats a sale that was already saved (same checkout key).
        bool IsDuplicate
    );

    public sealed record PosReceiptLine(
        int ProductVariantId,
        string ProductName,
        string Sku,
        int Quantity,
        decimal UnitPrice,
        decimal LineTotal,
        IReadOnlyList<string> SerialNumbers
    );

    public static class PosReceipts
    {
        public static async Task<PosReceiptResponse?> BuildAsync(
            AppDbContext db,
            int saleId,
            decimal amountReceived,
            bool isDuplicate,
            CancellationToken cancellationToken)
        {
            var sale = await db.CustomerSales.AsNoTracking()
                .Where(s => s.Id == saleId)
                .Select(s => new
                {
                    s.Id,
                    s.InvoiceNumber,
                    s.SaleDate,
                    s.BranchId,
                    BranchName = s.Branch.Name,
                    s.CustomerId,
                    CustomerName = s.Customer.Name,
                    CustomerPhoneNumber = s.Customer.PhoneNumber,
                    CashierName = db.Users.Where(u => u.Id == s.CreatedById).Select(u => u.Name).FirstOrDefault(),
                    s.SaleType,
                    // The money taken at the counter (not a cross-ledger settlement).
                    PaymentMethod = s.SaleCustomerPayments
                        .Where(a => a.Amount > 0 && a.CustomerPayment.PaymentMethod != PartySettlement.PaymentMethod)
                        .OrderBy(a => a.Id)
                        .Select(a => a.CustomerPayment.PaymentMethod)
                        .FirstOrDefault(),
                    s.SubTotal,
                    s.DiscountAmount,
                    s.TaxAmount,
                    s.TotalAmount,
                    s.PaidAmount,
                    s.DueAmount,
                    s.Remarks,
                    Lines = s.SaleDetails
                        .Where(d => d.Status == SaleLineStatus.Completed)
                        .OrderBy(d => d.Id)
                        .Select(d => new
                        {
                            d.ProductVariantId,
                            d.ProductVariant.Product.ProductName,
                            Sku = d.ProductVariant.SKU,
                            d.Quantity,
                            d.UnitPrice,
                            d.TotalAmount,
                            SerialNumber = d.ProductSerial == null ? null : d.ProductSerial.SerialNumber,
                        })
                        .ToList(),
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (sale == null) return null;

            // Serialized units are stored one per line; the receipt shows one row per product and
            // price, with its serial numbers under it.
            var items = sale.Lines
                .GroupBy(l => new { l.ProductVariantId, l.UnitPrice })
                .Select(g => new PosReceiptLine(
                    g.Key.ProductVariantId,
                    g.First().ProductName,
                    g.First().Sku,
                    g.Sum(l => l.Quantity),
                    g.Key.UnitPrice,
                    g.Sum(l => l.TotalAmount),
                    g.Where(l => l.SerialNumber != null).Select(l => l.SerialNumber!).ToList()))
                .ToList();

            return new PosReceiptResponse(
                sale.Id, sale.InvoiceNumber, sale.SaleDate, sale.BranchId, sale.BranchName,
                sale.CustomerId, sale.CustomerName, sale.CustomerPhoneNumber, sale.CashierName,
                sale.SaleType.ToString(), sale.PaymentMethod,
                sale.SubTotal, sale.DiscountAmount, sale.TaxAmount, sale.TotalAmount,
                sale.PaidAmount, sale.DueAmount,
                amountReceived, Math.Max(0m, amountReceived - sale.TotalAmount),
                sale.Remarks, items, isDuplicate);
        }
    }
}
