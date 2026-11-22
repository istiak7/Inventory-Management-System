using FluentValidation;
using Inventory_Management_System.Shared;

namespace Inventory_Management_System.Features.Sales.Command.EditSale
{
    public class EditSaleValidator : AbstractValidator<EditSaleCommand>
    {
        public EditSaleValidator()
        {
            RuleFor(x => x.Id).GreaterThan(0).WithMessage("A valid sale id is required.");
            RuleFor(x => x.InvoiceNumber).MaximumLength(50)
                .When(x => x.InvoiceNumber != null)
                .WithMessage("Invoice number must be 50 characters or fewer.");
            RuleFor(x => x.CustomerId).GreaterThan(0).When(x => x.CustomerId.HasValue)
                .WithMessage("A valid customer is required.");
            RuleFor(x => x.PaymentType)
                .Must(t => string.Equals(t, "Cash", StringComparison.OrdinalIgnoreCase) || string.Equals(t, "Debit", StringComparison.OrdinalIgnoreCase))
                .When(x => !string.IsNullOrWhiteSpace(x.PaymentType))
                .WithMessage("PaymentType must be Cash or Debit.");
            RuleFor(x => x.Items).NotEmpty().WithMessage("At least one sale item is required.");
            RuleFor(x => x.Reason).NotEmpty().WithMessage("Say why the invoice is being edited.")
                .MaximumLength(500).WithMessage("Reason must be 500 characters or fewer.");
            RuleFor(x => x.Remarks).MaximumLength(500)
                .When(x => x.Remarks != null)
                .WithMessage("Remarks must be 500 characters or fewer.");
            RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0).WithMessage("DiscountAmount must be 0 or greater.").Money();
            RuleFor(x => x.TaxAmount).GreaterThanOrEqualTo(0).WithMessage("TaxAmount must be 0 or greater.").Money();
            RuleFor(x => x.AdditionalPayment).GreaterThanOrEqualTo(0).Money()
                .When(x => x.AdditionalPayment.HasValue)
                .WithMessage("Additional payment must be 0 or greater.");

            RuleForEach(x => x.Items).ChildRules(item =>
            {
                item.RuleFor(i => i.ProductVariantId).GreaterThan(0).WithMessage("ProductVariantId is required.");
                item.RuleFor(i => i.Quantity).GreaterThan(0).WithMessage("Quantity must be greater than 0.");
                // A typed price may be 0: a free gift is sold as a 0-price line. Negatives are not allowed.
                item.RuleFor(i => i.UnitPrice).GreaterThanOrEqualTo(0)
                    .When(i => i.UnitPrice.HasValue)
                    .WithMessage("UnitPrice must be 0 or greater.");
                item.RuleFor(i => i.UnitPrice).Money();
                item.RuleFor(i => i.WarrantyDays).GreaterThanOrEqualTo(0)
                    .When(i => i.WarrantyDays.HasValue)
                    .WithMessage("WarrantyDays must be 0 or greater.");
                item.RuleFor(i => i.SerialNumber).MaximumLength(100)
                    .When(i => i.SerialNumber != null)
                    .WithMessage("SerialNumber must be 100 characters or fewer.");
            });
        }
    }
}
