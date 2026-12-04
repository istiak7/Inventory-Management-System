using Inventory_Management_System.Shared.Search;
using Inventory_Management_System.Database;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Products.Queries.SearchProducts
{
    public class SearchProductsQueryHandler(
        AppDbContext _dbContext,
        ILogger<SearchProductsQueryHandler> _logger
    ) : IRequestHandler<SearchProductsQuery, Result>
    {
        public async Task<Result> Handle(SearchProductsQuery request, CancellationToken cancellationToken)
        {
            try
            {
                var pageNumber = Math.Max(request.PageNumber, 1);
                var pageSize = Math.Clamp(request.PageSize, 1, SearchProductsValidator.MaxPageSize);

                var term = FullTextSearch.Normalize(request.Term);

                var query = _dbContext.ProductVariants.AsNoTracking();

                if (request.ProductId is int productId)
                    query = query.Where(v => v.ProductId == productId);

                if (request.VariantId is int variantId)
                    query = query.Where(v => v.Id == variantId);

                if (request.SubCategoryId is int subCategoryId)
                    query = query.Where(v => v.Product.ProductSubCategoryId == subCategoryId);

                if (request.BrandId is int brandId)
                    query = query.Where(v => v.Product.BrandId == brandId);

                var branchId = request.BranchId;
                if (branchId is not null)
                    query = query.Where(v => v.Stocks.Any(s => s.BranchId == branchId));

                if (request.IsSerialized is bool isSerialized)
                    query = query.Where(v => v.IsSerialized == isSerialized);

                if (request.MinPrice is decimal minPrice)
                    query = query.Where(v => v.SellingPrice >= minPrice);

                if (request.MaxPrice is decimal maxPrice)
                    query = query.Where(v => v.SellingPrice <= maxPrice);

                IQueryable<SearchProductsResponse> projected;

                if (term is null)
                {
                    projected = query
                        .OrderBy(v => v.ProductId).ThenBy(v => v.Id)
                        .Select(v => new SearchProductsResponse(
                            v.Id, v.ProductId, v.Product.ProductName, v.SKU, v.Barcode,
                            v.SellingPrice, v.IsSerialized, v.AttributesJson, 0f,
                            branchId == null
                                ? null
                                : v.Stocks.Where(s => s.BranchId == branchId)
                                          .Select(s => (int?)s.CurrentStock)
                                          .FirstOrDefault() ?? 0,
                            v.Product.ProductSubCategoryId,
                            v.Product.ProductSubCategories.SubCategoryName,
                            v.Product.BrandId,
                            v.Product.Brand.Name,
                            v.Product.UnitOfMeasure == null ? null : v.Product.UnitOfMeasure.ShortName));
                }
                else
                {
                    // Every word typed must start a word of the product (name, SKU, barcode,
                    // attribute values), so "hp moni" already finds "HP 24 Monitor". The text
                    // never matches the vector when it is all stop words or punctuation; the
                    // handler then falls back to a plain "starts with" below.
                    var tsQuery = FullTextSearch.PrefixQuery(term) ?? string.Empty;

                    projected = query
                        .Where(v => v.SearchVector.Matches(EF.Functions.ToTsQuery(FullTextSearch.ProductConfig, tsQuery)))
                        .OrderByDescending(v => v.SearchVector.Rank(
                            EF.Functions.ToTsQuery(FullTextSearch.ProductConfig, tsQuery)))
                        .ThenBy(v => v.Id)
                        .Select(v => new SearchProductsResponse(
                            v.Id, v.ProductId, v.Product.ProductName, v.SKU, v.Barcode,
                            v.SellingPrice, v.IsSerialized, v.AttributesJson,
                            v.SearchVector.Rank(EF.Functions.ToTsQuery(FullTextSearch.ProductConfig, tsQuery)),
                            branchId == null
                                ? null
                                : v.Stocks.Where(s => s.BranchId == branchId)
                                          .Select(s => (int?)s.CurrentStock)
                                          .FirstOrDefault() ?? 0,
                            v.Product.ProductSubCategoryId,
                            v.Product.ProductSubCategories.SubCategoryName,
                            v.Product.BrandId,
                            v.Product.Brand.Name,
                            v.Product.UnitOfMeasure == null ? null : v.Product.UnitOfMeasure.ShortName));
                }

                var pagedResult = await projected.ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

                if (term is not null && pagedResult.TotalCount == 0)
                {
                    // Nothing in the index (a stop word such as "the", or a word typed only as far
                    // as a stem does not reach): the name, SKU or barcode starting with the text.
                    var prefix = FullTextSearch.LikePrefix(term);

                    pagedResult = await query
                        .Where(v => EF.Functions.ILike(v.Product.ProductName, prefix, FullTextSearch.LikeEscape)
                                 || EF.Functions.ILike(v.SKU, prefix, FullTextSearch.LikeEscape)
                                 || EF.Functions.ILike(v.Barcode, prefix, FullTextSearch.LikeEscape))
                        .OrderBy(v => v.Product.ProductName).ThenBy(v => v.Id)
                        .Select(v => new SearchProductsResponse(
                            v.Id, v.ProductId, v.Product.ProductName, v.SKU, v.Barcode,
                            v.SellingPrice, v.IsSerialized, v.AttributesJson, 0f,
                            branchId == null
                                ? null
                                : v.Stocks.Where(s => s.BranchId == branchId)
                                          .Select(s => (int?)s.CurrentStock)
                                          .FirstOrDefault() ?? 0,
                            v.Product.ProductSubCategoryId,
                            v.Product.ProductSubCategories.SubCategoryName,
                            v.Product.BrandId,
                            v.Product.Brand.Name,
                            v.Product.UnitOfMeasure == null ? null : v.Product.UnitOfMeasure.ShortName))
                        .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);
                }

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = "Products retrieved successfully",
                    Data = pagedResult
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching products");
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Status = "Error",
                    Message = "An error occurred while searching products."
                };
            }
        }
    }
}
