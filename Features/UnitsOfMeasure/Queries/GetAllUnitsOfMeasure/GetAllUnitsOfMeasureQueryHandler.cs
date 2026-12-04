using Inventory_Management_System.Entities;
using Inventory_Management_System.Shared.Search;
using Inventory_Management_System.Database;
using Inventory_Management_System.Features.UnitsOfMeasure.Shared.Dtos;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Features.UnitsOfMeasure.Queries.GetAllUnitsOfMeasure
{
    public class GetAllUnitsOfMeasureQueryHandler(
        AppDbContext _db,
        ILogger<GetAllUnitsOfMeasureQueryHandler> _logger
    ) : IRequestHandler<GetAllUnitsOfMeasureQuery, Result>
    {
        public async Task<Result> Handle(GetAllUnitsOfMeasureQuery request, CancellationToken cancellationToken)
        {
            try
            {
                const int active = (int)EntityStatus.Active;
                const int inactive = (int)EntityStatus.InActive;

                var query = _db.UnitOfMeasures.AsNoTracking()
                    .Where(u => u.IsActive == active || u.IsActive == inactive);

                switch (request.Status?.Trim().ToLowerInvariant())
                {
                    case "active": query = query.Where(u => u.IsActive == active); break;
                    case "inactive": query = query.Where(u => u.IsActive == inactive); break;
                }

                IQueryable<UnitOfMeasureResponse> Project(IQueryable<UnitOfMeasure> source) =>
                    source.Select(u => new UnitOfMeasureResponse(
                        u.Id, u.Name, u.ShortName, u.Description,
                        u.IsActive == active,
                        u.Products.Count(),
                        u.CreatedAt));

                PagedResult<UnitOfMeasureResponse>? paged = null;
                var term = FullTextSearch.Normalize(request.Search);

                if (term is null)
                {
                    paged = await Project(query.OrderBy(u => u.Name))
                        .ToPagedResultAsync(request.PageNumber, request.PageSize, cancellationToken);
                }
                else if (FullTextSearch.PrefixQuery(term) is string tsQuery)
                {
                    // Full-text search on the GIN-indexed vector (name, short name, description),
                    // best match first.
                    paged = await Project(query
                            .Where(u => u.SearchVector.Matches(EF.Functions.ToTsQuery(FullTextSearch.LookupConfig, tsQuery)))
                            .OrderByDescending(u => u.SearchVector.Rank(EF.Functions.ToTsQuery(FullTextSearch.LookupConfig, tsQuery)))
                            .ThenBy(u => u.Name))
                        .ToPagedResultAsync(request.PageNumber, request.PageSize, cancellationToken);
                }

                if (term is not null && (paged is null || paged.TotalCount == 0))
                {
                    // No word starts with what was typed: fall back to "appears anywhere in the name".
                    var like = FullTextSearch.LikeContains(term);
                    paged = await Project(query
                            .Where(u => EF.Functions.ILike(u.Name, like, FullTextSearch.LikeEscape)
                                     || EF.Functions.ILike(u.ShortName, like, FullTextSearch.LikeEscape))
                            .OrderBy(u => u.Name))
                        .ToPagedResultAsync(request.PageNumber, request.PageSize, cancellationToken);
                }

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = "Units of measurement retrieved successfully",
                    Data = paged,
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving units of measurement");
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Status = "Error",
                    Message = "An error occurred while retrieving units of measurement.",
                };
            }
        }
    }
}
