using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Tenants.Query.GetAllTenants
{
    public sealed record GetAllTenantsQuery(int PageNumber = 1, int PageSize = 10) : IRequest<Result>;
}
