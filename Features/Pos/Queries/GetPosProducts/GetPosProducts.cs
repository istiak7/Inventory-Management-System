using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Pos.Shared;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Pos.Queries.GetPosProducts
{
    // The product grid of the POS screen: sellable variants with price, picture and the stock on
    // hand at one warehouse. Search covers name, SKU, barcode and attributes.
    public sealed record GetPosProductsQuery(
        int BranchId,
        string? Term = null,
        int? CategoryId = null,
        int? SubCategoryId = null,
        // Only these variants (the cart refreshes its prices and stock with it).
        int[]? VariantIds = null,
        bool InStockOnly = false,
        int PageNumber = 1,
        int PageSize = 24
    ) : IRequest<Result>;

    public class GetPosProductsQueryHandler(
        AppDbContext _db,
        ILogger<GetPosProductsQueryHandler> _logger
    ) : IRequestHandler<GetPosProductsQuery, Result>
    {
        private const string SearchConfig = "english";
        private const int MaxPageSize = 100;
        private const int MaxTermLength = 200;

        public async Task<Result> Handle(GetPosProductsQuery request, CancellationToken cancellationToken)
        {
            if (request.BranchId <= 0)
                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = "Select a warehouse first." };

            try
            {
                var branchId = request.BranchId;
                var query = _db.ProductVariants.AsNoTracking().Sellable();

                if (request.CategoryId is int categoryId)
                    query = query.Where(v => v.Product.ProductSubCategories.ProductCategoryId == categoryId);

                if (request.SubCategoryId is int subCategoryId)
                    query = query.Where(v => v.Product.ProductSubCategoryId == subCategoryId);

                if (request.VariantIds is { Length: > 0 } variantIds)
                    query = query.Where(v => variantIds.Contains(v.Id));

                if (request.InStockOnly)
                    query = query.Where(v => v.Stocks.Any(s => s.BranchId == branchId && s.CurrentStock > 0));

                var term = request.Term?.Trim();
                if (term?.Length > MaxTermLength)
                    term = term[..MaxTermLength];

                if (string.IsNullOrEmpty(term))
                {
                    // What can be sold right now comes first; out-of-stock products follow.
                    query = query
                        .OrderByDescending(v => v.Stocks.Any(s => s.BranchId == branchId && s.CurrentStock > 0))
                        .ThenBy(v => v.Product.ProductName)
                        .ThenBy(v => v.Id);
                }
                else
                {
                    var prefix = term.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
                    query = query
                        .Where(v => v.SearchVector.Matches(EF.Functions.WebSearchToTsQuery(SearchConfig, term))
                                 || EF.Functions.ILike(v.Product.ProductName, prefix, @"\")
                                 || EF.Functions.ILike(v.SKU, prefix, @"\")
                                 || EF.Functions.ILike(v.Barcode, prefix, @"\"))
                        .OrderByDescending(v => v.Stocks.Any(s => s.BranchId == branchId && s.CurrentStock > 0))
                        .ThenByDescending(v => v.SearchVector.Rank(EF.Functions.WebSearchToTsQuery(SearchConfig, term)))
                        .ThenBy(v => v.Id);
                }

                var page = await query
                    .ToPosProducts(branchId)
                    .ToPagedResultAsync(Math.Max(request.PageNumber, 1), Math.Clamp(request.PageSize, 1, MaxPageSize), cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = "Products retrieved successfully",
                    Data = page
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error loading POS products for branch {BranchId}", request.BranchId);
                return new Result { IsSuccess = false, StatusCode = 500, Status = "Error", Message = "An error occurred while loading products." };
            }
        }
    }

    public class GetPosProductsEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/get-pos-products", async (
                IMediator mediator,
                int branchId,
                string? term = null,
                int? categoryId = null,
                int? subCategoryId = null,
                // Comma-separated variant ids, e.g. "12,15,40".
                string? variantIds = null,
                bool inStockOnly = false,
                int pageNumber = 1,
                int pageSize = 24) =>
            {
                var ids = variantIds?
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(v => int.TryParse(v, out var id) ? id : 0)
                    .Where(id => id > 0)
                    .Distinct()
                    .Take(200)
                    .ToArray();

                var result = await mediator.Send(new GetPosProductsQuery(
                    branchId, term, categoryId, subCategoryId, ids, inStockOnly, pageNumber, pageSize));
                return Results.Ok(result);
            }).WithTags("POS").RequirePermission(Permissions.SalesView);
        }
    }
}
