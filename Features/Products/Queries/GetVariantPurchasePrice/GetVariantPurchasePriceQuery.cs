using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Products.Queries.GetVariantPurchasePrice
{
    public sealed record GetVariantPurchasePriceQuery(int VariantId) : IRequest<Result>;
}
