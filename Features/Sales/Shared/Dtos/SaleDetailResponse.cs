namespace Inventory_Management_System.Features.Sales.Shared.Dtos
{
    public sealed record SaleDetailResponse(
        int Id,
        int CustomerId,
        string CustomerName,
        string CustomerPhoneNumber,
        string CustomerAddress,
        int BranchId,
        string BranchName,
        string InvoiceNumber,
        string? Remarks,
        DateTime SaleDate,
        string Status,
        string SaleType,
        decimal SubTotal,
        decimal DiscountAmount,
        decimal TaxAmount,
        decimal TotalAmount,
        decimal PaidAmount,
        decimal DueAmount,
        int ItemsCount,
        IReadOnlyList<SaleLineResponse> Items,
        IReadOnlyList<SalePaymentResponse> Payments,
        // Name of the user who entered the sale (CreatedById); null for sales recorded before
        // audit stamping, or by a user since removed.
        string? PreparedBy,
        // Set when the sale was voided (Status "Voided").
        DateTime? VoidedAt = null,
        string? VoidReason = null,
        // Value of goods taken back by sales returns (TotalAmount itself is never reduced by one).
        decimal ReturnedAmount = 0,
        // Paid money released from this invoice by earlier edits and not used elsewhere.
        decimal ReleasedPayment = 0,
        // Cash sale only: the cash receipts this invoice recorded itself, which an edit to Credit
        // reverses (the invoice is then due again). Payments made through Customer Payments stay.
        decimal ReversibleOnCredit = 0
    );
}
