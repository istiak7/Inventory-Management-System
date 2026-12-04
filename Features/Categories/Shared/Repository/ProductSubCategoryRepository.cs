using Inventory_Management_System.Shared.Search;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Categories.Shared.Dtos;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using Inventory_Management_System.Shared.Repository;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Categories.Shared.Repository
{
    public class ProductSubCategoryRepository(AppDbContext context)
        : BaseRepository<ProductSubCategories>(context), IProductSubCategoryRepository
    {
        private readonly AppDbContext _context = context;

        public async Task<PagedResult<SubCategoryResponse>> GetAllPagedAsync(
            int pageNumber,
            int pageSize,
            string? search = null,
            CancellationToken cancellationToken = default
        )
        {
            var query = _context.ProductSubCategories.AsNoTracking();

            var term = FullTextSearch.Normalize(search);
            if (term is null)
                return await Project(query.OrderBy(s => s.Id))
                    .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

            // Full-text search on the GIN-indexed vector (name, code, description), best match first.
            if (FullTextSearch.PrefixQuery(term) is string tsQuery)
            {
                var found = await Project(query
                        .Where(s => s.SearchVector.Matches(EF.Functions.ToTsQuery(FullTextSearch.LookupConfig, tsQuery)))
                        .OrderByDescending(s => s.SearchVector.Rank(EF.Functions.ToTsQuery(FullTextSearch.LookupConfig, tsQuery)))
                        .ThenBy(s => s.Id))
                    .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

                if (found.TotalCount > 0) return found;
            }

            // No word starts with what was typed: fall back to "appears anywhere in the name or code".
            var like = FullTextSearch.LikeContains(term);
            return await Project(query
                    .Where(s => EF.Functions.ILike(s.SubCategoryName, like, FullTextSearch.LikeEscape)
                             || EF.Functions.ILike(s.Code, like, FullTextSearch.LikeEscape))
                    .OrderBy(s => s.Id))
                .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);
        }

        private static IQueryable<SubCategoryResponse> Project(IQueryable<ProductSubCategories> source) =>
            source.Select(s => new SubCategoryResponse(
                s.Id,
                s.SubCategoryName,
                s.Description,
                s.ImageUrl,
                s.Code,
                s.ProductCategoryId,
                s.CreatedAt));

        public async Task<PagedResult<SubCategoryResponse>> GetByCategoryIdPagedAsync(
            int categoryId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default
        )
        {
            return await _context.ProductSubCategories
                .AsNoTracking()
                .Where(s => s.ProductCategoryId == categoryId)
                .OrderBy(s => s.Id)
                .Select(s => new SubCategoryResponse(
                    s.Id,
                    s.SubCategoryName,
                    s.Description,
                    s.ImageUrl,
                    s.Code,
                    s.ProductCategoryId,
                    s.CreatedAt))
                .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);
        }
    }
}
