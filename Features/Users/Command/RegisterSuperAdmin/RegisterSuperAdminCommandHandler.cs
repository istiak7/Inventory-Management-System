using MediatR;
using Microsoft.EntityFrameworkCore;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.CurrentUser;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Features.Users.Command.RegisterSuperAdmin
{
    public class RegisterSuperAdminCommandHandler(
        AppDbContext _db,
        ILogger<RegisterSuperAdminCommandHandler> _logger)
    : IRequestHandler<RegisterSuperAdminCommand, Result>
    {
        public async Task<Result> Handle(RegisterSuperAdminCommand request, CancellationToken cancellationToken)
        {
            // Find the SuperAdmin role (created by the seeder). Without it we can't make a superuser.
            var roleId = await _db.Roles
                .Where(r => r.Name == MenuActionAccess.SuperAdminRoleName)
                .Select(r => (int?)r.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (roleId is null)
            {
                return Fail(400, "SuperAdmin role does not exist. Run the app once so roles get seeded.");
            }

            // Emails are stored in lower case; usernames default to "superadmin".
            var email = request.Email.Trim().ToLowerInvariant();
            var username = string.IsNullOrWhiteSpace(request.Username) ? "superadmin" : request.Username.Trim();
            var lowerName = username.ToLowerInvariant();

            var taken = await _db.Users.AnyAsync(
                u => u.Email.ToLower() == email || u.Name.ToLower() == lowerName, cancellationToken);
            if (taken)
            {
                return Fail(400, "A user with this email or user name already exists");
            }

            try
            {
                var user = new User
                {
                    Name = username,
                    Email = email,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                    RoleId = roleId.Value,
                    BranchId = null, // all branches
                    IsActive = (int)EntityStatus.Active,
                    RefreshToken = Guid.NewGuid().ToString(),
                    RefreshTokenExpireTime = DateTime.UtcNow.AddDays(7)
                };

                await _db.Users.AddAsync(user, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 201,
                    Status = "Success",
                    Message = "Super admin created successfully",
                    Data = new { user.Id }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating super admin");
                return Fail(500, "An error occurred while creating the super admin.");
            }
        }

        private static Result Fail(int statusCode, string message) => new()
        {
            IsSuccess = false,
            StatusCode = statusCode,
            Status = "Error",
            Message = message
        };
    }
}
