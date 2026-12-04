using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Barcodes.Shared;
using Inventory_Management_System.Features.Products.Queries.SearchProducts;
using Inventory_Management_System.Features.Sales.Queries.FindSaleSerial;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Sales.Queries.FindSaleItem
{
    // A code scanned or typed on the sale screen. It is looked up as a product barcode first,
    // then as a SKU, then as a serial number (with the sale's own rule: in stock at this
    // warehouse). It only ever finds an existing product; nothing is created.
    public sealed record FindSaleItemQuery(string Code, int BranchId) : IRequest<Result>;

    // Variant has the same shape as a /search-products row, so the sale screen fills a line with
    // it exactly as if the product had been picked by hand. The serial fields are set only when
    // the code was a unit's serial number.
    public sealed record FindSaleItemResponse(
        SearchProductsResponse Variant,
        int? ProductSerialId,
        string? SerialNumber,
        int? WarrantyDays
    );

    public class FindSaleItemQueryHandler(
        AppDbContext _db,
        IMediator _mediator,
        ILogger<FindSaleItemQueryHandler> _logger
    ) : IRequestHandler<FindSaleItemQuery, Result>
    {
        public async Task<Result> Handle(FindSaleItemQuery request, CancellationToken cancellationToken)
        {
            var code = request.Code?.Trim() ?? string.Empty;
            if (code.Length == 0)
                return Error(400, "Scan or type a barcode, SKU or serial number.");
            if (code.Length > 100)
                return Error(400, "That code is too long.");
            if (request.BranchId <= 0)
                return Error(400, "Select a warehouse first.");

            try
            {
                var variantIds = await BarcodeStore.FindVariantIdsAsync(_db, code, cancellationToken);
                if (variantIds.Count > 1)
                    return Error(409, $"'{code}' matches more than one product. Search by name and pick the right one.");

                if (variantIds.Count == 1)
                {
                    var variantId = variantIds[0];
                    var branchId = request.BranchId;
                    var variant = await _db.ProductVariants.AsNoTracking()
                        .Where(v => v.Id == variantId)
                        .Select(v => new SearchProductsResponse(
                            v.Id, v.ProductId, v.Product.ProductName, v.SKU, v.Barcode,
                            v.SellingPrice, v.IsSerialized, v.AttributesJson,
                            0f,
                            v.Stocks.Where(s => s.BranchId == branchId)
                                    .Select(s => (int?)s.CurrentStock)
                                    .FirstOrDefault() ?? 0,
                            v.Product.ProductSubCategoryId,
                            v.Product.ProductSubCategories.SubCategoryName,
                            v.Product.BrandId,
                            v.Product.Brand.Name,
                            v.Product.UnitOfMeasure == null ? null : v.Product.UnitOfMeasure.ShortName))
                        .FirstAsync(cancellationToken);

                    return Found(new FindSaleItemResponse(variant, null, null, null));
                }

                // Not a barcode or SKU: try it as a serial number.
                var serialResult = await _mediator.Send(new FindSaleSerialQuery(code, request.BranchId), cancellationToken);
                if (serialResult.IsSuccess && serialResult.Data is FindSaleSerialResponse serial)
                    return Found(new FindSaleItemResponse(serial.Variant, serial.ProductSerialId, serial.SerialNumber, serial.WarrantyDays));

                return serialResult.StatusCode == 404
                    ? Error(404, $"No product barcode, SKU or serial number matches '{code}'.")
                    : Error(serialResult.StatusCode, serialResult.Message);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error looking up sale code {Code} at branch {BranchId}", code, request.BranchId);
                return Error(500, "An error occurred while looking up that code.");
            }
        }

        private static Result Found(FindSaleItemResponse data) =>
            new() { IsSuccess = true, StatusCode = 200, Status = "Success", Message = "Item found", Data = data };

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }

    public class FindSaleItemEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/find-sale-item", async (IMediator mediator, string code, int branchId) =>
            {
                var result = await mediator.Send(new FindSaleItemQuery(code, branchId));
                return Results.Ok(result);
            }).WithTags("Sales").RequirePermission(Permissions.SalesView);
        }
    }
}
