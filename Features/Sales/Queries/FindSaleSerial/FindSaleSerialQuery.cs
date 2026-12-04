using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Sales.Queries.FindSaleSerial
{
    // Scan-first selling: a serial number typed or scanned on the sale screen, before any product
    // is picked. Answers which product it is, if that unit can be sold from this branch right now
    // (the same rule CreateSale applies: this branch + InStock).
    public sealed record FindSaleSerialQuery(string SerialNumber, int BranchId) : IRequest<Result>;
}
