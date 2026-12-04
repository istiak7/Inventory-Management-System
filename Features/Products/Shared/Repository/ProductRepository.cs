using Inventory_Management_System.Shared.Search;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Products.Shared.Dtos;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using Inventory_Management_System.Shared.Repository;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Products.Shared.Repository
{
    public class ProductRepository(AppDbContext context)
        : BaseRepository<Product>(context), IProductRepository
    {
        private readonly AppDbContext _context = context;

        public async Task<PagedResult<ProductResponse>> GetAllPagedAsync(
            int pageNumber,
            int pageSize,
            string? search = null,
            int? subCategoryId = null,
            int? brandId = null,
            CancellationToken cancellationToken = default
        )
        {
            var source = _context.Products.AsQueryable();

            if (subCategoryId is int sc)
                source = source.Where(p => p.ProductSubCategoryId == sc);

            if (brandId is int b)
                source = source.Where(p => p.BrandId == b);

            var term = FullTextSearch.Normalize(search);
            if (term is null)
                return await Project(source).ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

            // Full-text search on the variants' GIN-indexed vector (product name, SKU, barcode,
            // attribute values) - the same index the product pickers search - best match first.
            if (FullTextSearch.PrefixQuery(term) is string tsQuery)
            {
                var found = await Select(source
                        .Where(p => p.ProductVariants.Any(v =>
                            v.SearchVector.Matches(EF.Functions.ToTsQuery(FullTextSearch.ProductConfig, tsQuery))))
                        .OrderByDescending(p => p.ProductVariants.Max(v =>
                            v.SearchVector.Rank(EF.Functions.ToTsQuery(FullTextSearch.ProductConfig, tsQuery))))
                        .ThenBy(p => p.Id))
                    .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

                if (found.TotalCount > 0) return found;
            }

            // No word starts with what was typed: fall back to "appears anywhere in the name".
            var like = FullTextSearch.LikeContains(term);
            return await Project(source.Where(p => EF.Functions.ILike(p.ProductName, like, FullTextSearch.LikeEscape)))
                .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);
        }

        public Task<PagedResult<ProductResponse>> GetBySubCategoryIdPagedAsync(
            int subCategoryId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default
        )
            => Project(_context.Products.Where(p => p.ProductSubCategoryId == subCategoryId))
                .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

        public Task<PagedResult<ProductResponse>> GetByBrandIdPagedAsync(
            int brandId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default
        )
            => Project(_context.Products.Where(p => p.BrandId == brandId))
                .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

        private static IQueryable<ProductResponse> Project(IQueryable<Product> source) =>
            Select(source.OrderBy(p => p.Id));

        private static IQueryable<ProductResponse> Select(IQueryable<Product> ordered) =>
            ordered
                .AsNoTracking()
                .Select(p => new ProductResponse(
                    p.Id,
                    p.ProductName,
                    p.ProductDescription,
                    p.ProductImageUrl,
                    p.ProductSubCategoryId,
                    p.BrandId,
                    p.CreatedAt,
                    p.ProductVariants.OrderBy(v => v.Id).Select(v => v.Id).FirstOrDefault(),
                    p.ProductVariants.OrderBy(v => v.Id).Select(v => v.SKU).FirstOrDefault() ?? string.Empty,
                    p.ProductVariants.OrderBy(v => v.Id).Select(v => v.SellingPrice).FirstOrDefault(),
                    p.ProductVariants.OrderBy(v => v.Id).Select(v => v.IsSerialized).FirstOrDefault(),
                    p.IsReturnable,
                    p.Warranty,
                    p.UnitOfMeasureId,
                    p.UnitOfMeasure == null ? null : p.UnitOfMeasure.Name,
                    p.UnitOfMeasure == null ? null : p.UnitOfMeasure.ShortName));
    }
}
