using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.CurrentUser;
using MediatR;

namespace Inventory_Management_System.Features.Tenants.Query.GetAllTenants
{
    public class GetAllTenantsEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/tenants", async (int? pageNumber, int? pageSize, IMediator mediator) =>
            {
                var result = await mediator.Send(new GetAllTenantsQuery(pageNumber ?? 1, pageSize ?? 10));
                return Results.Ok(result);
            })
            .WithTags("Tenants")
            .RequireAuthorization(MenuActionAuthorizationSetup.SuperAdminOnlyPolicy);
        }
    }
}
