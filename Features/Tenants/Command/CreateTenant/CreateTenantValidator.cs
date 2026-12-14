using FluentValidation;

namespace Inventory_Management_System.Features.Tenants.Command.CreateTenant
{
    public class CreateTenantValidator : AbstractValidator<CreateTenantCommand>
    {
        public CreateTenantValidator()
        {
            RuleFor(x => x.OrganizationName)
                .NotEmpty().WithMessage("Organization name is required")
                .MaximumLength(150);

            RuleFor(x => x.AdminName)
                .NotEmpty().WithMessage("Admin name is required")
                .MaximumLength(50);

            RuleFor(x => x.AdminEmail)
                .NotEmpty().WithMessage("Admin email is required")
                .EmailAddress().WithMessage("Admin email is not valid")
                .MaximumLength(100);

            RuleFor(x => x.TempPassword)
                .NotEmpty().WithMessage("Temporary password is required")
                .MinimumLength(8).WithMessage("Temporary password must be at least 8 characters");
        }
    }
}
