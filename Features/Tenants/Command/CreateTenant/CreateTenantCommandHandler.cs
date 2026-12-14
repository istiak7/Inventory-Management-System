using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.CurrentUser;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Features.Tenants.Command.CreateTenant
{
    // Runs as the platform SuperAdmin. Creates, in ONE transaction:
    //   1. the Tenant (Active) with a generated Guid id + unique code;
    //   2. the tenant's own "Admin" role carrying every permission (per-tenant roles);
    //   3. the first Tenant Admin user (TenantId = new tenant, BranchId = null = all branches).
    //
    // TenantId is set here by hand because the auto-stamp (AppDbContext.StampTenant) only runs
    // for a tenant-scoped request; this request is the platform SuperAdmin (no tenant of their own).
    public class CreateTenantCommandHandler(
        AppDbContext _db,
        ILogger<CreateTenantCommandHandler> _logger)
        : IRequestHandler<CreateTenantCommand, Result>
    {
        public async Task<Result> Handle(CreateTenantCommand request, CancellationToken cancellationToken)
        {
            var orgName = request.OrganizationName.Trim();
            var adminName = request.AdminName.Trim();
            var adminEmail = request.AdminEmail.Trim().ToLowerInvariant();

            // Email and username are global-unique, so a new tenant cannot reuse them (this is what
            // lets a user log in with email only, no tenant id — the email resolves the tenant).
            if (await _db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email.ToLower() == adminEmail, cancellationToken))
                return Fail(400, "A user with this email already exists");

            if (await _db.Users.IgnoreQueryFilters().AnyAsync(u => u.Name.ToLower() == adminName.ToLower(), cancellationToken))
                return Fail(400, "A user with this name already exists");

            var tenantId = Guid.NewGuid();
            var code = await GenerateUniqueCodeAsync(orgName, cancellationToken);

            var allPermissionIds = await _db.Permissions
                .Select(p => p.Id)
                .ToListAsync(cancellationToken);

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var tenant = new Tenant
                {
                    Id = tenantId,
                    Name = orgName,
                    Code = code,
                    Status = (int)EntityStatus.Active,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                };
                await _db.Tenants.AddAsync(tenant, cancellationToken);

                // The tenant's Admin role. Named "Admin" so it gets full access by name, like the
                // platform Admin role, but scoped to THIS tenant (TenantId set). Role.Name is unique
                // per tenant, so every tenant can have its own "Admin".
                var adminRole = new Role
                {
                    Name = MenuActionAccess.AdminRoleName,
                    Description = "Tenant administrator: full access inside this organization",
                    TenantId = tenantId,
                    RolePermissions = allPermissionIds
                        .Select(pid => new RolePermission { PermissionId = pid, TenantId = tenantId })
                        .ToList(),
                };
                await _db.Roles.AddAsync(adminRole, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken); // assigns adminRole.Id

                var admin = new User
                {
                    Name = adminName,
                    Email = adminEmail,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.TempPassword),
                    RoleId = adminRole.Id,
                    BranchId = null,              // tenant admin works across all of the tenant's branches
                    TenantId = tenantId,
                    IsActive = (int)EntityStatus.Active,
                    RefreshToken = Guid.NewGuid().ToString(),
                    RefreshTokenExpireTime = DateTime.UtcNow.AddDays(7),
                };
                await _db.Users.AddAsync(admin, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 201,
                    Status = "Success",
                    Message = "Tenant created successfully",
                    Data = new
                    {
                        tenant.Id,
                        tenant.Name,
                        tenant.Code,
                        AdminUserId = admin.Id,
                        AdminEmail = admin.Email,
                    }
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(cancellationToken);
                _logger.LogError(ex, "Error creating tenant {Org}", orgName);
                return Fail(500, "An error occurred while creating the tenant.");
            }
        }

        // Human-readable code like "ACME-7X2K": a few letters from the name + a short random tail.
        // Retries if the random code happens to collide (the DB unique index is the real guard).
        private async Task<string> GenerateUniqueCodeAsync(string orgName, CancellationToken cancellationToken)
        {
            var prefix = new string(orgName.ToUpperInvariant().Where(char.IsLetterOrDigit).Take(4).ToArray());
            if (prefix.Length == 0) prefix = "TEN";

            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no confusing 0/O/1/I
            for (var attempt = 0; attempt < 10; attempt++)
            {
                var tail = new string(Enumerable.Range(0, 5)
                    .Select(_ => alphabet[Random.Shared.Next(alphabet.Length)]).ToArray());
                var code = $"{prefix}-{tail}";

                var exists = await _db.Tenants.AnyAsync(t => t.Code == code, cancellationToken);
                if (!exists) return code;
            }

            // Extremely unlikely; fall back to a guid-based tail that is effectively never taken.
            return $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 1 + 10, 40)];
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
