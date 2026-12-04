using Inventory_Management_System.Entities.Common;
using Inventory_Management_System.Features.Sales.Shared.Dtos;
using Inventory_Management_System.Shared;
using MediatR;
using Inventory_Management_System.Shared.CurrentUser;

namespace Inventory_Management_System.Features.Sales.Command.CreateSale
{
    public class CreateSaleCommand : IRequest<Result>, IBranchScopedRequest
    {
        public bool IsAllowedForBranch(int userBranchId) => BranchId == userBranchId;

        public int? CustomerId { get; set; }
        public SaleCustomerRequest? Customer { get; set; }

        public int BranchId { get; set; }
        public DateTime? SaleDate { get; set; }
        public string? InvoiceNumber { get; set; }
        public string? Remarks { get; set; }
        public List<SaleItemRequest> Items { get; set; } = [];
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public string? PaymentType { get; set; }
        public SalePaymentRequest? Payment { get; set; }

        // Set only by convert-quotation-to-sale: the Accepted quotation this sale is made from.
        // Not part of CreateSaleRequest, so /create-sale cannot convert a quotation.
        public int? QuotationId { get; set; }

        // The fields below are set only by the POS checkout (Features/Pos). They are not part of
        // CreateSaleRequest, so /create-sale cannot send them.

        // Where the sale was entered.
        public SaleSource Source { get; set; } = SaleSource.Standard;
        // One sale per key: a repeated request with the same key gets the first sale back.
        public string? IdempotencyKey { get; set; }
        // Start of the generated invoice number, e.g. "POS-2026-". Null = the normal "INV-<year>-".
        public string? InvoicePrefix { get; set; }
        public int InvoiceNumberDigits { get; set; } = 4;
        // A serialized line without a serial number takes the oldest unit in stock.
        public bool AutoAssignSerials { get; set; }
        // The held (parked) POS sale this sale completes; it is removed in the same transaction.
        public int? PosHeldSaleId { get; set; }
    }
}
