using MediatR;
using Inventory_Management_System.Shared;

namespace Inventory_Management_System.Features.Users.Command.RegisterSuperAdmin
{
    public class RegisterSuperAdminCommand : IRequest<Result>
    {
        // Login name. Defaults to "superadmin" when left empty.
        public string? Username { get; set; }

        public required string Email { get; set; }

        // Plain text here so the validator can check its length. The handler hashes it.
        public required string Password { get; set; }
    }
}
