using FluentValidation;

namespace Inventory_Management_System.Features.Users.Command.RegisterSuperAdmin
{
    public class RegisterSuperAdminValidator : AbstractValidator<RegisterSuperAdminCommand>
    {
        public RegisterSuperAdminValidator()
        {
            RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required")
                .EmailAddress().WithMessage("Invalid email format")
                .MaximumLength(100).WithMessage("Email must be at most 100 characters");
            RuleFor(x => x.Password).NotEmpty().WithMessage("Password is required")
                .MinimumLength(12).WithMessage("Password must be at least 12 characters long");
            RuleFor(x => x.Username).MaximumLength(50)
                .WithMessage("User name must be at most 50 characters");
        }
    }
}
