namespace Inventory_Management_System.Features.Tenants.Query.GetAllTenants
{
    public sealed record GetAllTenantsResponse(
        Guid Id,
        string Name,
        string Code,
        int Status,
        DateTime CreatedAt);
}
