using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Products.Queries.GetVariantPurchasePrice
{
    public class GetVariantPurchasePriceEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            // Used by the New Sale screen to reveal a product's cost on demand. Guarded by the
            // sales permission so any seller who can make a sale can see it, but customers cannot.
            app.MapGet("/get-variant-purchase-price/{id:int}", async (int id, IMediator mediator) =>
            {
                var result = await mediator.Send(new GetVariantPurchasePriceQuery(id));
                return Results.Ok(result);
            }).WithTags("Product").RequirePermission(Permissions.SalesManage);
        }
    }
}
