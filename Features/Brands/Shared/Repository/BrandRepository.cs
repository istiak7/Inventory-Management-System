using Inventory_Management_System.Shared.Search;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Brands.Shared.Dtos;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using Inventory_Management_System.Shared.Repository;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Brands.Shared.Repository
{
    public class BrandRepository(AppDbContext context)
        : BaseRepository<Brand>(context), IBrandRepository
    {
        private readonly AppDbContext _context = context;

        public async Task<PagedResult<BrandResponse>> GetAllPagedAsync(
            int pageNumber,
            int pageSize,
            string? search = null,
            CancellationToken cancellationToken = default
        )
        {
            var query = _context.Brands.AsNoTracking();

            var term = FullTextSearch.Normalize(search);
            if (term is null)
                return await Project(query.OrderBy(b => b.Id))
                    .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

            // Full-text search on the GIN-indexed vector (name, description), best match first.
            if (FullTextSearch.PrefixQuery(term) is string tsQuery)
            {
                var found = await Project(query
                        .Where(b => b.SearchVector.Matches(EF.Functions.ToTsQuery(FullTextSearch.LookupConfig, tsQuery)))
                        .OrderByDescending(b => b.SearchVector.Rank(EF.Functions.ToTsQuery(FullTextSearch.LookupConfig, tsQuery)))
                        .ThenBy(b => b.Id))
                    .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);

                if (found.TotalCount > 0) return found;
            }

            // No word starts with what was typed: fall back to "appears anywhere in the name".
            var like = FullTextSearch.LikeContains(term);
            return await Project(query
                    .Where(b => EF.Functions.ILike(b.Name, like, FullTextSearch.LikeEscape))
                    .OrderBy(b => b.Id))
                .ToPagedResultAsync(pageNumber, pageSize, cancellationToken);
        }

        private static IQueryable<BrandResponse> Project(IQueryable<Brand> source) =>
            source.Select(b => new BrandResponse(
                b.Id,
                b.Name,
                b.Description,
                b.LogoUrl,
                b.CreatedAt));
    }
}
