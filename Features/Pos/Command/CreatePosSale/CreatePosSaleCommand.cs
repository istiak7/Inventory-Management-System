using FluentValidation;
using Inventory_Management_System.Features.Customers.Shared;
using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Pos.Command.CreatePosSale
{
    // Completes a sale from the POS screen. The sale itself is made by the normal sale workflow
    // (CreateSaleHandler): this command only adds the POS rules in front of it.
    public class CreatePosSaleCommand : IRequest<Result>, IBranchScopedRequest
    {
        public bool IsAllowedForBranch(int userBranchId) => BranchId == userBranchId;

        // Made once by the POS screen for each checkout. Sending the same key again returns the
        // sale that was already saved instead of selling twice.
        public string IdempotencyKey { get; set; } = string.Empty;

        public int BranchId { get; set; }

        // An existing customer, or a new one to register with the sale. Neither = the default
        // (walk-in) customer from POS Settings.
        public int? CustomerId { get; set; }
        public PosCustomerRequest? Customer { get; set; }

        public List<PosSaleItemRequest> Items { get; set; } = [];

        // Discount on the whole invoice, as an amount.
        public decimal DiscountAmount { get; set; }

        public string PaymentMethod { get; set; } = PaymentMethods.Cash;
        // What the customer handed over. Equal to or more than the total = paid in full (the
        // rest is change); less = a credit sale with this much paid now.
        public decimal AmountReceived { get; set; }

        // The total the cashier saw. If the server works out a different total (a price or the
        // tax changed meanwhile), nothing is sold and the cashier is told the new total.
        public decimal? ExpectedTotal { get; set; }

        public string? Remarks { get; set; }

        // Set when the cart was resumed from a held sale; the held sale is removed with the sale.
        public int? HeldSaleId { get; set; }
    }

    public class PosCustomerRequest
    {
        public string Name { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        // "Credit customer / supplier": also gets a linked supplier, as on the Sales page.
        public bool IsCreditParty { get; set; }
    }

    public class PosSaleItemRequest
    {
        public int ProductVariantId { get; set; }
        public int Quantity { get; set; }
        // Only when the cashier changed the price; empty = the product's selling price.
        public decimal? UnitPrice { get; set; }
        // For serialized products: the units being sold (one per quantity).
        public List<string> SerialNumbers { get; set; } = [];
    }

    public class CreatePosSaleValidator : AbstractValidator<CreatePosSaleCommand>
    {
        public const int MaxLines = 200;

        public CreatePosSaleValidator()
        {
            RuleFor(x => x.IdempotencyKey)
                .NotEmpty().WithMessage("A checkout key is required.")
                .Matches("^[A-Za-z0-9_-]{8,64}$").WithMessage("The checkout key is not valid.");

            RuleFor(x => x.BranchId).GreaterThan(0).WithMessage("Select a warehouse.");

            RuleFor(x => x)
                .Must(x => !(x.CustomerId is > 0 && x.Customer != null))
                .WithMessage("Send either a customer id or new customer details, not both.");

            When(x => x.Customer != null, () =>
            {
                RuleFor(x => x.Customer!.Name)
                    .NotEmpty().WithMessage("Customer name is required.")
                    .MaximumLength(200).WithMessage("Customer name must be 200 characters or fewer.");
                RuleFor(x => x.Customer!.PhoneNumber)
                    .NotEmpty().WithMessage("Customer phone number is required.")
                    .Must(CustomerPhoneNumber.IsValid)
                    .WithMessage($"Customer phone number must contain at least {CustomerPhoneNumber.MinimumDigits} digits.");
            });

            RuleFor(x => x.Items)
                .NotEmpty().WithMessage("The cart is empty.")
                .Must(items => items.Count <= MaxLines).WithMessage($"A sale can have at most {MaxLines} lines.");

            RuleForEach(x => x.Items).ChildRules(item =>
            {
                item.RuleFor(i => i.ProductVariantId).GreaterThan(0).WithMessage("A product is required on every line.");
                item.RuleFor(i => i.Quantity).InclusiveBetween(1, 100_000).WithMessage("Quantity must be 1 or more.");
                item.RuleFor(i => i.UnitPrice).GreaterThanOrEqualTo(0).When(i => i.UnitPrice.HasValue)
                    .WithMessage("Price must be 0 or greater.");
                item.RuleFor(i => i.UnitPrice).Money();
                item.RuleForEach(i => i.SerialNumbers)
                    .NotEmpty().WithMessage("A serial number cannot be empty.")
                    .MaximumLength(100).WithMessage("A serial number must be 100 characters or fewer.");
            });

            RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0).WithMessage("Discount must be 0 or greater.").Money();
            RuleFor(x => x.AmountReceived).GreaterThanOrEqualTo(0).WithMessage("Amount received must be 0 or greater.").Money();
            RuleFor(x => x.ExpectedTotal).Money();

            RuleFor(x => x.PaymentMethod)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithMessage("Payment method is required.")
                .KnownPaymentMethod();

            RuleFor(x => x.Remarks).MaximumLength(500).WithMessage("Remarks must be 500 characters or fewer.");
        }
    }

    public class CreatePosSaleEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPost("/create-pos-sale", async (CreatePosSaleCommand command, IMediator mediator) =>
            {
                var result = await mediator.Send(command);
                return Results.Ok(result);
            }).WithTags("POS").RequirePermission(Permissions.SalesManage);
        }
    }
}
