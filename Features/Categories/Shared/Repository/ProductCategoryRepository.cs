using Inventory_Management_System.Shared.Search;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Categories.Shared.Dtos;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using Inventory_Management_System.Shared.Repository;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Categories.Shared.Repository
{
    public class ProductCategoryRepository(AppDbContext context)
        : BaseRepository<ProductCategories>(context), IProductCategoryRepository
    {
        private readonly AppDbContext _context = context;

        public async Task<PagedResult<CategoryResponse>> GetAllPagedAsync(
            int pageNumber,
            int pageSize,
            string? search = null,
            CancellationToken cancellationToken = default
        )
        {
            var query = _context.ProductCategories.AsNoTracking();

            var term = FullTextSearch.Normalize(search);
            if (term is null)
                return await Project(query.OrderBy(c => c.Id))
                    .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

            // Full-text search on the GIN-indexed vector (name, code, description), best match first.
            if (FullTextSearch.PrefixQuery(term) is string tsQuery)
            {
                var found = await Project(query
                        .Where(c => c.SearchVector.Matches(EF.Functions.ToTsQuery(FullTextSearch.LookupConfig, tsQuery)))
                        .OrderByDescending(c => c.SearchVector.Rank(EF.Functions.ToTsQuery(FullTextSearch.LookupConfig, tsQuery)))
                        .ThenBy(c => c.Id))
                    .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

                if (found.TotalCount > 0) return found;
            }

            // No word starts with what was typed: fall back to "appears anywhere in the name or code".
            var like = FullTextSearch.LikeContains(term);
            return await Project(query
                    .Where(c => EF.Functions.ILike(c.CategoryName, like, FullTextSearch.LikeEscape)
                             || EF.Functions.ILike(c.Code, like, FullTextSearch.LikeEscape))
                    .OrderBy(c => c.Id))
                .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);
        }

        private static IQueryable<CategoryResponse> Project(IQueryable<ProductCategories> source) =>
            source.Select(c => new CategoryResponse(
                c.Id,
                c.CategoryName,
                c.Description,
                c.ImageUrl,
                c.Code,
                c.CreatedAt));
    }
}
