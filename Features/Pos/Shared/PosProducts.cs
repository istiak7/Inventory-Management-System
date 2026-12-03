using Inventory_Management_System.Entities;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Features.Pos.Shared
{
    // One sellable item on the POS screen: a product variant with its price, picture and the
    // stock on hand at the cashier's warehouse.
    public sealed record PosProductResponse(
        int VariantId,
        int ProductId,
        string ProductName,
        string SKU,
        string Barcode,
        decimal SellingPrice,
        bool IsSerialized,
        string AttributesJson,
        int AvailableStock,
        int CategoryId,
        string CategoryName,
        int SubCategoryId,
        string SubCategoryName,
        string BrandName,
        string ImageUrl,
        string? UomShortName
    );

    public static class PosProducts
    {
        // Only products and variants that are still in use can be sold.
        public static IQueryable<ProductVariant> Sellable(this IQueryable<ProductVariant> variants)
        {
            const int active = (int)EntityStatus.Active;
            return variants.Where(v => v.IsActive == active && v.Product.IsActive == active);
        }

        public static IQueryable<PosProductResponse> ToPosProducts(this IQueryable<ProductVariant> variants, int branchId) =>
            variants.Select(v => new PosProductResponse(
                v.Id,
                v.ProductId,
                v.Product.ProductName,
                v.SKU,
                v.Barcode,
                v.SellingPrice,
                v.IsSerialized,
                v.AttributesJson,
                v.Stocks.Where(s => s.BranchId == branchId).Select(s => (int?)s.CurrentStock).FirstOrDefault() ?? 0,
                v.Product.ProductSubCategories.ProductCategoryId,
                v.Product.ProductSubCategories.ProductCategories.CategoryName,
                v.Product.ProductSubCategoryId,
                v.Product.ProductSubCategories.SubCategoryName,
                v.Product.Brand.Name,
                v.Product.ProductImageUrl,
                v.Product.UnitOfMeasure == null ? null : v.Product.UnitOfMeasure.ShortName));
    }
}
