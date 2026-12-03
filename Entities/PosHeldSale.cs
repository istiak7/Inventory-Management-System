namespace Inventory_Management_System.Entities
{
    // A POS sale put on hold (parked) so the cashier can serve the next customer. It is only a
    // saved cart: no stock is reserved and nothing is written to the ledgers. It is removed when
    // the sale is completed or discarded. Who held it is CreatedById.
    public class PosHeldSale : BaseEntity
    {
        public int BranchId { get; set; }
        public required Branch Branch { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        // Shown in the held list so the cashier can tell the sales apart.
        public string CustomerName { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public int ItemCount { get; set; }
        public decimal TotalAmount { get; set; }

        // The cart as the POS screen saved it (see Features/Pos/Shared/PosCart). Prices and stock
        // are checked again when the sale is completed, so an old cart can never sell at an old price.
        public string CartJson { get; set; } = "{}";
    }
}
