using Inventory_Management_System.Entities.Common;

namespace Inventory_Management_System.Entities
{
    public class CustomerSale : BaseEntity
    {
        public int CustomerId { get; set; } 
        public int BranchId { get; set; } 
        public DateTime SaleDate { get; set; } = DateTime.UtcNow;
        public required string InvoiceNumber { get; set; } 
        public SaleStatus Status { get; set; } = SaleStatus.Completed;
        public SaleType SaleType { get; set; } = SaleType.Cash;   
        public decimal SubTotal { get; set; }         
        public decimal DiscountAmount { get; set; } 
        public decimal TaxAmount { get; set; }      
        public decimal TotalAmount { get; set; }     
        public decimal PaidAmount { get; set; }  
        public decimal DueAmount { get; set; }
        // Value of goods returned (active returns only). TotalAmount is never changed by a
        // return, so Total = Paid + Due + Returned.
        public decimal ReturnedAmount { get; set; }  
        public string? Remarks { get; set; }

        // Set when the sale is voided (see SaleStatus.Voided); who voided it is UpdatedById.
        public DateTime? VoidedAt { get; set; }
        public string? VoidReason { get; set; }

        // Where the sale was entered (the sale form or the POS screen).
        public SaleSource Source { get; set; } = SaleSource.Standard;
        // A key the POS screen makes once per checkout. The same key can never save a second
        // sale (unique index), so a double click or a retry after a lost reply is harmless.
        public string? IdempotencyKey { get; set; }

        // Navigation property
        public required Customer Customer { get; set; }
        public required Branch Branch { get; set; }
        public ICollection<SaleDetails> SaleDetails { get; set; } = [];
        public ICollection<SaleCustomerPayment> SaleCustomerPayments { get; set; } = [];

        public void ApplyPayment(decimal amount)
        {
            if (amount <= 0)
                throw new InvalidOperationException("Payment amount must be positive.");
            if (amount > DueAmount)
                throw new InvalidOperationException($"Payment {amount} exceeds the outstanding due {DueAmount}.");

            PaidAmount += amount;
            DueAmount -= amount;
        }

        // Undoes part of an earlier payment (a cash refund or a reversed settlement on a return).
        public void ReversePayment(decimal amount)
        {
            if (amount <= 0)
                throw new InvalidOperationException("Reversal amount must be positive.");
            if (amount > PaidAmount)
                throw new InvalidOperationException($"Reversal {amount} exceeds the paid amount {PaidAmount}.");

            PaidAmount -= amount;
            DueAmount += amount;
        }

        // A discount given while taking a payment: we waive part of what the customer owes.
        // It shrinks the net payable (TotalAmount) and the due, and is tracked in DiscountAmount.
        public void ApplyDiscount(decimal amount)
        {
            if (amount <= 0)
                throw new InvalidOperationException("Discount amount must be positive.");
            if (amount > DueAmount)
                throw new InvalidOperationException($"Discount {amount} exceeds the outstanding due {DueAmount}.");

            DiscountAmount += amount;
            TotalAmount -= amount;
            DueAmount -= amount;
        }
    }
}
