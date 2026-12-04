using Inventory_Management_System.Database;
using Inventory_Management_System.Entities.Common;
using static Inventory_Management_System.Entities.Common.EntityConstant;
using Inventory_Management_System.Features.Products.Queries.SearchProducts;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Sales.Queries.FindSaleSerial
{
    public class FindSaleSerialQueryHandler(
        AppDbContext _dbContext,
        ILogger<FindSaleSerialQueryHandler> _logger
    ) : IRequestHandler<FindSaleSerialQuery, Result>
    {
        public async Task<Result> Handle(FindSaleSerialQuery request, CancellationToken cancellationToken)
        {
            var serialNumber = request.SerialNumber?.Trim() ?? string.Empty;
            if (serialNumber.Length == 0)
                return Error(400, "Enter or scan a serial number.");
            if (request.BranchId <= 0)
                return Error(400, "Select a warehouse first.");

            try
            {
                // Scanners and typists differ in letter case; the stored spelling is what the sale sends.
                var lowered = serialNumber.ToLower();
                var units = await _dbContext.ProductSerials
                    .AsNoTracking()
                    .Where(s => s.SerialNumber.ToLower() == lowered)
                    .Select(s => new
                    {
                        s.Id,
                        s.SerialNumber,
                        s.WarrantyDays,
                        s.Status,
                        s.BranchId,
                        BranchName = s.Branch.Name,
                        s.ProductVariantId,
                        VariantActive = s.ProductVariant.IsActive == (int)EntityStatus.Active,
                    })
                    .ToListAsync(cancellationToken);

                if (units.Count == 0)
                    return Error(404, $"Serial number '{serialNumber}' was not found.");

                var sellable = units
                    .Where(u => u.BranchId == request.BranchId && u.Status == SerialStatus.InStock)
                    .ToList();
                if (sellable.Count == 0)
                    return Error(400, WhyNotSellable(serialNumber, units[0].Status, units[0].BranchId == request.BranchId, units[0].BranchName));
                if (sellable.Count > 1)
                    return Error(409, $"Serial number '{serialNumber}' belongs to more than one product here. Pick the product first, then choose the serial.");

                var unit = sellable[0];
                if (!unit.VariantActive)
                    return Error(400, $"Serial number '{unit.SerialNumber}' belongs to a product that is not active.");

                var branchId = request.BranchId;
                var variant = await _dbContext.ProductVariants
                    .AsNoTracking()
                    .Where(v => v.Id == unit.ProductVariantId)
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

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = "Serial number found",
                    Data = new FindSaleSerialResponse(unit.Id, unit.SerialNumber, unit.WarrantyDays, variant),
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error looking up serial {Serial} at branch {BranchId}", serialNumber, request.BranchId);
                return Error(500, "An error occurred while looking up the serial number.");
            }
        }

        private static string WhyNotSellable(string serial, SerialStatus status, bool sameBranch, string branchName) => status switch
        {
            SerialStatus.Sold => $"Serial number '{serial}' is already sold.",
            SerialStatus.Ordered => $"Serial number '{serial}' is on a purchase order that has not been received yet.",
            SerialStatus.RmaReturned => $"Serial number '{serial}' was returned to the supplier (RMA) and cannot be sold.",
            SerialStatus.Defective => $"Serial number '{serial}' is marked defective and cannot be sold.",
            _ when !sameBranch => $"Serial number '{serial}' is in stock at {branchName}, not in this warehouse.",
            _ => $"Serial number '{serial}' cannot be sold from this warehouse.",
        };

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }
}
