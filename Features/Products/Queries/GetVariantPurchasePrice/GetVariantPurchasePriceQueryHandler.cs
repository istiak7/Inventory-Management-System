using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Sales.Shared;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Products.Queries.GetVariantPurchasePrice
{
    public class GetVariantPurchasePriceQueryHandler(
        AppDbContext _dbContext,
        ILogger<GetVariantPurchasePriceQueryHandler> _logger
    ) : IRequestHandler<GetVariantPurchasePriceQuery, Result>
    {
        public async Task<Result> Handle(GetVariantPurchasePriceQuery request, CancellationToken cancellationToken)
        {
            try
            {
                var exists = await _dbContext.ProductVariants
                    .AsNoTracking()
                    .AnyAsync(v => v.Id == request.VariantId, cancellationToken);

                if (!exists)
                    return new Result { IsSuccess = false, StatusCode = 404, Status = "Not Found", Message = $"Variant with id {request.VariantId} was not found." };

                // Reuse the same weighted-average logic sales uses for cost of goods sold, so the
                // cost shown here matches the profit reports. Returns 0 when nothing received yet.
                var resolver = new ProductCostResolver(_dbContext);
                var purchasePrice = await resolver.GetAverageCostAsync(request.VariantId, cancellationToken);

                var response = new GetVariantPurchasePriceResponse(request.VariantId, purchasePrice);
                return new Result { IsSuccess = true, StatusCode = 200, Status = "Success", Message = "Purchase price retrieved successfully", Data = response };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving purchase price for variant {VariantId}", request.VariantId);
                return new Result { IsSuccess = false, StatusCode = 500, Status = "Error", Message = "An error occurred while retrieving the purchase price." };
            }
        }
    }
}
