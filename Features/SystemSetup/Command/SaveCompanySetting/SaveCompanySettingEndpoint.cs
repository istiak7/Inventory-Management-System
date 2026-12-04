using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.CurrentUser;
using MediatR;

namespace Inventory_Management_System.Features.SystemSetup.Command.SaveCompanySetting
{
    public class SaveCompanySettingEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPut("/save-company-setting", async (SaveCompanySettingCommand command, IMediator mediator) =>
            {
                var result = await mediator.Send(command);
                return Results.Ok(result);
            })
            .WithTags("SystemSetup")
            // Company/branch identity is installation-wide: only a Super Admin may change it.
            // A regular Admin can still read it (GetCompanySetting) and print invoices.
            .RequireAuthorization(MenuActionAuthorizationSetup.SuperAdminOnlyPolicy);
        }
    }
}
