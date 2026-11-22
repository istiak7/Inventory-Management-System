namespace Inventory_Management_System.Features.Products.Queries.GetVariantPurchasePrice
{
    /// <summary>
    /// Weighted-average purchase (cost) price for one variant. There is no stored purchase price
    /// on a variant - it is derived from received purchase-order lines, so this is the same figure
    /// the system uses for cost of goods sold.
    /// </summary>
    public sealed record GetVariantPurchasePriceResponse(int VariantId, decimal PurchasePrice);
}
