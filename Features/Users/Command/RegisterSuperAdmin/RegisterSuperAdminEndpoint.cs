using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Users.Command.RegisterSuperAdmin
{
    public class RegisterSuperAdminEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            // Open endpoint so a superuser can be created in a local/fresh database.
            app.MapPost("/register-super-admin", async (RegisterSuperAdminCommand command, IMediator mediator) =>
            {
                var result = await mediator.Send(command);
                return Results.Ok(result);
            })
            .WithTags("Users")
            .AllowAnonymous();
        }
    }
}
