using FluentValidation;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Pos.Shared;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Pos.Command.HoldPosSale
{
    // Puts the current cart on hold. No stock is reserved and nothing reaches the ledgers.
    public class HoldPosSaleCommand : IRequest<Result>, IBranchScopedRequest
    {
        public bool IsAllowedForBranch(int userBranchId) => BranchId == userBranchId;

        // Set when a resumed sale is put on hold again: that held sale is updated in place.
        public int? Id { get; set; }
        public int BranchId { get; set; }
        public string? Note { get; set; }
        // The total the cashier saw, shown in the held list (not used for anything else).
        public decimal TotalAmount { get; set; }
        public PosCart Cart { get; set; } = new();
    }

    public class HoldPosSaleValidator : AbstractValidator<HoldPosSaleCommand>
    {
        public HoldPosSaleValidator()
        {
            RuleFor(x => x.BranchId).GreaterThan(0).WithMessage("Select a warehouse.");
            RuleFor(x => x.Note).MaximumLength(200).WithMessage("Note must be 200 characters or fewer.");
            RuleFor(x => x.TotalAmount).GreaterThanOrEqualTo(0).Money();

            RuleFor(x => x.Cart.Items)
                .NotEmpty().WithMessage("The cart is empty.")
                .Must(items => items.Count <= 200).WithMessage("A sale can have at most 200 lines.");

            RuleForEach(x => x.Cart.Items).ChildRules(item =>
            {
                item.RuleFor(i => i.ProductVariantId).GreaterThan(0).WithMessage("A product is required on every line.");
                item.RuleFor(i => i.Quantity).InclusiveBetween(1, 100_000).WithMessage("Quantity must be 1 or more.");
                item.RuleFor(i => i.ProductName).MaximumLength(250);
                item.RuleFor(i => i.Sku).MaximumLength(100);
                item.RuleFor(i => i.SerialNumbers).Must(s => s.Count <= 1000).WithMessage("Too many serial numbers on one line.");
            });

            RuleFor(x => x.Cart.DiscountType).Must(t => t is "amount" or "percent")
                .WithMessage("Discount type must be amount or percent.");
            RuleFor(x => x.Cart.DiscountValue).GreaterThanOrEqualTo(0);
            RuleFor(x => x.Cart.Remarks).MaximumLength(500);
            RuleFor(x => x.Cart.Customer!.Name).MaximumLength(200).When(x => x.Cart.Customer != null);
            RuleFor(x => x.Cart.Customer!.PhoneNumber).MaximumLength(30).When(x => x.Cart.Customer != null);
        }
    }

    public class HoldPosSaleHandler(
        AppDbContext _db,
        ILogger<HoldPosSaleHandler> _logger
    ) : IRequestHandler<HoldPosSaleCommand, Result>
    {
        public async Task<Result> Handle(HoldPosSaleCommand request, CancellationToken cancellationToken)
        {
            try
            {
                var settings = await PosSettingsReader.LoadAsync(_db, cancellationToken);
                if (!settings.IsEnabled)
                    return Error(403, "POS is turned off. An administrator can turn it on in POS Settings.");
                if (!settings.AllowHold)
                    return Error(403, "Holding sales is turned off in POS Settings.");

                var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken);
                if (branch == null)
                    return Error(404, "Warehouse not found.");

                // Only an existing customer is linked; a new one is kept inside the cart.
                int? customerId = null;
                if (request.Cart.Customer?.Id is int id)
                {
                    if (!await _db.Customers.AnyAsync(c => c.Id == id, cancellationToken))
                        return Error(404, "Customer not found.");
                    customerId = id;
                }

                var held = request.Id is int heldId
                    ? await _db.PosHeldSales.FirstOrDefaultAsync(h => h.Id == heldId && h.BranchId == request.BranchId, cancellationToken)
                    : null;
                var isNew = held == null;
                held ??= new PosHeldSale { Branch = branch, BranchId = branch.Id };

                held.CustomerId = customerId;
                held.CustomerName = request.Cart.Customer?.Name.Trim() ?? string.Empty;
                held.Note = request.Note?.Trim() ?? string.Empty;
                held.ItemCount = request.Cart.Items.Sum(i => i.Quantity);
                held.TotalAmount = request.TotalAmount;
                held.CartJson = PosCartJson.Serialize(request.Cart);

                if (isNew)
                    _db.PosHeldSales.Add(held);

                await _db.SaveChangesAsync(cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = isNew ? 201 : 200,
                    Status = "Success",
                    Message = "Sale put on hold",
                    Data = held.Id
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error holding POS sale at branch {BranchId}", request.BranchId);
                return Error(500, "An error occurred while holding the sale.");
            }
        }

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }

    public class HoldPosSaleEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPost("/hold-pos-sale", async (HoldPosSaleCommand command, IMediator mediator) =>
            {
                var result = await mediator.Send(command);
                return Results.Ok(result);
            }).WithTags("POS").RequirePermission(Permissions.SalesManage);
        }
    }
}
