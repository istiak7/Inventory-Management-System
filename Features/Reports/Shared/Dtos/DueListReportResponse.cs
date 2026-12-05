using Inventory_Management_System.Shared.Extensions.PaginationExtensions;

namespace Inventory_Management_System.Features.Reports.Shared.Dtos
{
    /// <summary>One invoice a customer still owes on.</summary>
    public sealed record DueInvoiceRow(
        int SaleId,
        string InvoiceNumber,
        DateTime SaleDate,
        int CustomerId,
        string CustomerName,
        string PhoneNumber,
        int BranchId,
        string BranchName,
        string SaleType,
        decimal TotalAmount,
        decimal PaidAmount,
        decimal ReturnedAmount,
        decimal DueAmount,
        /// <summary>Unpaid or Partial (see <see cref="DuePaymentStatuses"/>).</summary>
        string PaymentStatus,
        /// <summary>Shop calendar days since the invoice date.</summary>
        int DaysOutstanding,
        IReadOnlyList<ReportPaymentAllocation> Payments
    );

    /// <summary>Everything one customer still owes, over the invoices the filters match.</summary>
    public sealed record DueCustomerRow(
        int CustomerId,
        string CustomerName,
        string PhoneNumber,
        int InvoiceCount,
        decimal TotalAmount,
        decimal PaidAmount,
        decimal ReturnedAmount,
        decimal DueAmount,
        DateTime OldestInvoiceDate,
        DateTime LatestInvoiceDate,
        /// <summary>Shop calendar days since the oldest unpaid invoice.</summary>
        int DaysOutstanding
    );

    public sealed record DueListSummary(
        decimal TotalDue,
        long CustomerCount,
        long InvoiceCount,
        decimal TotalInvoiceAmount,
        decimal TotalPaid,
        decimal TotalReturned
    );

    /// <summary>
    /// The summary always covers every invoice the filters match. Exactly one of the two pages is
    /// filled, by the view that was asked for.
    /// </summary>
    public sealed record DueListReportResponse(
        DueListSummary Summary,
        string View,
        PagedResult<DueInvoiceRow>? Rows,
        PagedResult<DueCustomerRow>? Customers
    );
}
