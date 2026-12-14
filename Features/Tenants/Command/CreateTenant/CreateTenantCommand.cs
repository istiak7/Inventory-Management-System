using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Tenants.Command.CreateTenant
{
    // SuperAdmin creates a new tenant (organization) together with its first Admin account.
    // The caller gives only the organization name and the first admin's details; the system
    // generates the tenant id (Guid) and a unique human-readable tenant code.
    public sealed record CreateTenantCommand(
        string OrganizationName,
        string AdminName,
        string AdminEmail,
        string TempPassword) : IRequest<Result>;
}
