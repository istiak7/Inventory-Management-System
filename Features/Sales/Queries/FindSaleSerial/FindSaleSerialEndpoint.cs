using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Sales.Queries.FindSaleSerial
{
    public class FindSaleSerialEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/find-sale-serial", async (
                IMediator mediator,
                string serialNumber,
                int branchId) =>
            {
                var result = await mediator.Send(new FindSaleSerialQuery(serialNumber, branchId));
                return Results.Ok(result);
            }).WithTags("Sales").RequirePermission(Permissions.SalesView);
        }
    }
}
