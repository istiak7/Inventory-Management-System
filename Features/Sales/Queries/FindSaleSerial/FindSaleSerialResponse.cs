using Inventory_Management_System.Features.Products.Queries.SearchProducts;

namespace Inventory_Management_System.Features.Sales.Queries.FindSaleSerial
{
    // The unit and its product. Variant has the same shape as a /search-products row, so the sale
    // screen fills a line with it exactly as if the product had been picked by hand.
    public sealed record FindSaleSerialResponse(
        int ProductSerialId,
        string SerialNumber,
        int WarrantyDays,
        SearchProductsResponse Variant
    );
}
