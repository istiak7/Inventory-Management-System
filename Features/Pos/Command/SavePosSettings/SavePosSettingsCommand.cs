using FluentValidation;
using Inventory_Management_System.Features.Pos.Shared;
using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Pos.Command.SavePosSettings
{
    // Creates the POS settings row the first time, updates it after that.
    public class SavePosSettingsCommand : IRequest<Result>
    {
        public bool IsEnabled { get; set; } = true;
        public int? DefaultBranchId { get; set; }
        public int? DefaultCustomerId { get; set; }
        public bool AllowDiscount { get; set; } = true;
        public decimal MaxDiscountPercent { get; set; } = 100;
        public decimal DefaultTaxPercent { get; set; }
        public bool EnableBarcodeScan { get; set; } = true;
        public bool EnableSerialSelection { get; set; } = true;
        public bool AllowCreditSale { get; set; } = true;
        public bool AllowHold { get; set; } = true;
        public string DefaultPaymentMethod { get; set; } = Inventory_Management_System.Shared.PaymentMethods.Cash;
        public List<string> PaymentMethods { get; set; } = [];
        public string InvoicePrefix { get; set; } = "POS";
        public bool InvoiceIncludeYear { get; set; } = true;
        public int InvoiceNumberDigits { get; set; } = 4;
        public int ReceiptPaperWidth { get; set; } = 80;
        public string? ReceiptHeader { get; set; }
        public string? ReceiptFooter { get; set; }
        public bool ReceiptShowLogo { get; set; } = true;
        public bool AutoPrintReceipt { get; set; }
        public string DefaultPrintFormat { get; set; } = PosPrintFormats.Receipt;
    }

    public class SavePosSettingsValidator : AbstractValidator<SavePosSettingsCommand>
    {
        public SavePosSettingsValidator()
        {
            RuleFor(x => x.DefaultBranchId).GreaterThan(0).When(x => x.DefaultBranchId.HasValue)
                .WithMessage("A valid default warehouse is required.");
            RuleFor(x => x.DefaultCustomerId).GreaterThan(0).When(x => x.DefaultCustomerId.HasValue)
                .WithMessage("A valid default customer is required.");

            RuleFor(x => x.MaxDiscountPercent).InclusiveBetween(0, 100)
                .WithMessage("Maximum discount must be between 0 and 100 percent.")
                .PrecisionScale(5, 2, true).WithMessage("Maximum discount can have at most 2 decimals.");
            RuleFor(x => x.DefaultTaxPercent).InclusiveBetween(0, 100)
                .WithMessage("Tax must be between 0 and 100 percent.")
                .PrecisionScale(5, 2, true).WithMessage("Tax can have at most 2 decimals.");

            RuleFor(x => x.PaymentMethods)
                .NotEmpty().WithMessage("Choose at least one payment method.")
                .Must(methods => methods.All(Inventory_Management_System.Shared.PaymentMethods.IsKnown))
                .WithMessage($"Payment methods must be from: {string.Join(", ", Inventory_Management_System.Shared.PaymentMethods.All)}.");
            RuleFor(x => x.DefaultPaymentMethod)
                .Must((command, method) => command.PaymentMethods.Contains(method))
                .WithMessage("The default payment method must be one of the chosen payment methods.");

            RuleFor(x => x.InvoicePrefix)
                .NotEmpty().WithMessage("Invoice prefix is required.")
                .Matches("^[A-Za-z0-9]{1,10}$").WithMessage("Invoice prefix must be 1 to 10 letters or digits.");
            RuleFor(x => x.InvoiceNumberDigits).InclusiveBetween(3, 8)
                .WithMessage("Invoice number digits must be between 3 and 8.");

            RuleFor(x => x.ReceiptPaperWidth).Must(w => w is 58 or 80)
                .WithMessage("Receipt paper width must be 58 or 80 mm.");
            RuleFor(x => x.ReceiptHeader).MaximumLength(300).WithMessage("Receipt header must be 300 characters or fewer.");
            RuleFor(x => x.ReceiptFooter).MaximumLength(300).WithMessage("Receipt footer must be 300 characters or fewer.");
            RuleFor(x => x.DefaultPrintFormat).Must(f => PosPrintFormats.All.Contains(f))
                .WithMessage($"Print format must be one of: {string.Join(", ", PosPrintFormats.All)}.");
        }
    }

    public class SavePosSettingsEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPut("/save-pos-settings", async (SavePosSettingsCommand command, IMediator mediator) =>
            {
                var result = await mediator.Send(command);
                return Results.Ok(result);
            })
            .WithTags("POS")
            // Admins only, unless an admin grants the POS Settings "Update" action to a role.
            .RequireAuthorization("AdminOnly");
        }
    }
}
