using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Parties.Shared;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Sales.Shared
{
    // Undoes the cash receipts an invoice recorded itself, for when a Cash sale turns out to have
    // been a Credit sale: the money booked with it was never received.
    //
    // "Recorded by the invoice" = a cash payment whose "Payment" ledger row points at the sale:
    // the money taken at the counter by CreateSale and what an invoice edit collected. Money the
    // customer paid through Customer Payments has no sale on its ledger row; it was really received
    // and stays on the invoice.
    //
    // Nothing is deleted. Each receipt gets a reversal written the way a refund is: a negative
    // payment (method "Reversal", ReversalOfId = the receipt, dated like the receipt so that day's
    // cash nets to zero), a negative allocation on the sale and a "PaymentReversal" ledger row that
    // puts the amount back on what the customer owes. Code that weighs a payment's share of an
    // invoice counts a reversal's allocations against its receipt (ReversalOfId ?? Id).
    //
    // Call inside the caller's transaction, after the document and customer locks.
    public class SaleReceiptReversal(AppDbContext db)
    {
        public const string PaymentMethod = "Reversal";
        public const string LedgerType = "PaymentReversal";
        private const string RefundMethod = "Refund";

        // How much of what is paid on the sale is the invoice's own cash receipts (net of anything
        // already released, reversed or refunded), i.e. what ReverseAsync would take back.
        public async Task<decimal> ReversibleAsync(int saleId, int customerId, decimal paidAmount, CancellationToken cancellationToken)
        {
            var receipts = await ReceiptsAsync(saleId, customerId, cancellationToken);
            // Refunds are not tied to one payment; what they handed back is no longer on the invoice.
            var refunded = await db.SaleCustomerPayments.IgnoreQueryFilters()
                .Where(a => a.SaleId == saleId
                            && a.CustomerPayment.CustomerId == customerId
                            && a.CustomerPayment.PaymentMethod == RefundMethod)
                .SumAsync(a => (decimal?)a.Amount, cancellationToken) ?? 0m;
            var reversible = receipts.Sum(r => r.OnSale) + refunded;
            return Math.Clamp(reversible, 0m, Math.Max(0m, paidAmount));
        }

        // Reverses the invoice's own receipts, newest first. Returns what was reversed, the
        // customer's new running balance and the receipts touched (a release of overpaid money
        // later in the same edit works from rows loaded before this, so it must skip them).
        // The caller adjusts sale.PaidAmount / DueAmount.
        public async Task<(decimal Reversed, decimal Balance, HashSet<int> ReceiptIds)> ReverseAsync(
            CustomerSale sale, Customer customer, decimal balance, string reason, CancellationToken cancellationToken)
        {
            var left = await ReversibleAsync(sale.Id, customer.Id, sale.PaidAmount, cancellationToken);
            var total = left;
            var reversedIds = new HashSet<int>();
            var now = DateTime.UtcNow;
            foreach (var (receipt, onSale) in (await ReceiptsAsync(sale.Id, customer.Id, cancellationToken))
                         .OrderByDescending(r => r.Payment.Id))
            {
                if (left <= 0) break;
                var take = Math.Min(onSale, left);
                var reversal = new CustomerPayment
                {
                    CustomerId = customer.Id,
                    BranchId = sale.BranchId,
                    Amount = -take,
                    PaymentDate = receipt.PaymentDate,
                    PaymentMethod = PaymentMethod,
                    Remarks = $"Reverses receipt #{receipt.Id} on invoice {sale.InvoiceNumber}: {reason}",
                    ReversalOf = receipt,
                    Customer = customer,
                    Branch = sale.Branch,
                };
                await db.CustomerPayments.AddAsync(reversal, cancellationToken);
                await db.SaleCustomerPayments.AddAsync(new SaleCustomerPayment
                {
                    Amount = -take,
                    AllocationDate = now,
                    CustomerSale = sale,
                    CustomerPayment = reversal,
                }, cancellationToken);
                balance += take;
                await db.CustomerTransactions.AddAsync(
                    CustomerTransaction.ForPaymentReversal(reversal, customer, take, balance, sale), cancellationToken);
                left -= take;
                reversedIds.Add(receipt.Id);
            }
            // Written now (still inside the caller's transaction) so the ledger rows get their ids
            // before any row the caller adds next: EF orders inserts by dependency, not by Add, and a
            // ledger row waiting on its new payment would otherwise land after a later SaleEdit /
            // SaleCancel row and break the running balance order.
            if (reversedIds.Count > 0)
                await db.SaveChangesAsync(cancellationToken);
            return (total - left, balance, reversedIds);
        }

        // The invoice's own receipts and what each still has on it (its allocations plus those of
        // its reversals), only where that is positive.
        private async Task<List<(CustomerPayment Payment, decimal OnSale)>> ReceiptsAsync(
            int saleId, int customerId, CancellationToken cancellationToken)
        {
            var rows = await db.CustomerPayments.IgnoreQueryFilters()
                .Where(p => p.CustomerId == customerId
                            && p.Amount > 0
                            && p.PaymentMethod != PartySettlement.PaymentMethod
                            && p.PaymentMethod != RefundMethod
                            && p.PaymentMethod != PaymentMethod
                            && db.CustomerTransactions.Any(t => t.CustomerPaymentId == p.Id
                                                                && t.SaleId == saleId
                                                                && t.TransactionType == "Payment"))
                .Select(p => new
                {
                    Payment = p,
                    OnSale = db.SaleCustomerPayments.IgnoreQueryFilters()
                        .Where(a => a.SaleId == saleId
                                    && (a.CustomerPaymentId == p.Id || a.CustomerPayment.ReversalOfId == p.Id))
                        .Sum(a => (decimal?)a.Amount) ?? 0m,
                })
                .ToListAsync(cancellationToken);
            return rows.Where(r => r.OnSale > 0).Select(r => (r.Payment, r.OnSale)).ToList();
        }
    }
}
