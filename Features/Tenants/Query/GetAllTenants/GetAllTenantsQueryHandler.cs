using Inventory_Management_System.Database;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Tenants.Query.GetAllTenants
{
    // SuperAdmin only (see endpoint). Tenants are a platform catalog, not tenant-scoped, so there
    // is no tenant filter on this table — the SuperAdmin sees every organization.
    public class GetAllTenantsQueryHandler(
        AppDbContext _dbContext,
        ILogger<GetAllTenantsQueryHandler> _logger
    ) : IRequestHandler<GetAllTenantsQuery, Result>
    {
        public async Task<Result> Handle(GetAllTenantsQuery request, CancellationToken cancellationToken)
        {
            try
            {
                var pagedResult = await _dbContext.Tenants
                    .AsNoTracking()
                    .OrderByDescending(t => t.CreatedAt)
                    .Select(t => new GetAllTenantsResponse(
                        t.Id,
                        t.Name,
                        t.Code,
                        t.Status,
                        t.CreatedAt))
                    .ToPagedResultAsync(request.PageNumber, request.PageSize, cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = "Tenants retrieved successfully",
                    Data = pagedResult
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving tenants");
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Status = "Error",
                    Message = "An error occurred while retrieving tenants."
                };
            }
        }
    }
}
