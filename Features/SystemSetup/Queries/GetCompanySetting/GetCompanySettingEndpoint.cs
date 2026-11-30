using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.SystemSetup.Queries.GetCompanySetting
{
    public class GetCompanySettingEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            // Every logged-in user prints invoices, so every logged-in user may read the letterhead.
            // Optional ?branchId=5 returns that branch's company info, or the default if it has none.
            app.MapGet("/get-company-setting", async (IMediator mediator, int? branchId) =>
            {
                var result = await mediator.Send(new GetCompanySettingQuery(branchId));
                return Results.Ok(result);
            }).WithTags("SystemSetup").RequireAuthorization();
        }
    }
}
