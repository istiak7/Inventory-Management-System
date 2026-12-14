using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.CurrentUser;
using MediatR;

namespace Inventory_Management_System.Features.Tenants.Command.CreateTenant
{
    // Platform-only: only the SuperAdmin may create tenants. A tenant Admin cannot reach this.
    public class CreateTenantEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPost("/create-tenant", async (CreateTenantCommand command, IMediator mediator) =>
            {
                var result = await mediator.Send(command);
                return Results.Ok(result);
            })
            .WithTags("Tenants")
            .RequireAuthorization(MenuActionAuthorizationSetup.SuperAdminOnlyPolicy);
        }
    }
}
