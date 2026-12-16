using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Users.Shared.Dtos;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Features.Users.Queries.GetUserById
{
    public class GetUserByIdQueryHandler(
        AppDbContext _db,
        ICurrentUser _currentUser,
        ILogger<GetUserByIdQueryHandler> _logger
    ) : IRequestHandler<GetUserByIdQuery, Result>
    {
        public async Task<Result> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
        {
            try
            {
                // A Super Admin account can only be opened by a Super Admin (for anyone else it
                // is "not found"). /me still works: it is the caller's own record.
                var seesSuperAdmins = _currentUser.IsSuperAdmin;

                // The caller's OWN record (/me) is read without the tenant filter. A Super Admin belongs
                // to the platform, not to the tenant they are acting as, so under "X-Acting-Tenant" the
                // filter would hide their own account and the app could not load. Safe: the id is the
                // caller's own, taken from their token; any other id keeps the tenant filter on.
                var isOwnRecord = _currentUser.UserId == request.Id;
                var users = isOwnRecord ? _db.Users.IgnoreQueryFilters() : _db.Users;

                var user = await users
                    .AsNoTracking()
                    .Where(u => u.Id == request.Id && u.IsActive != (int)EntityStatus.Deleted)
                    .Where(u => seesSuperAdmins || u.Role.Name != MenuActionAccess.SuperAdminRoleName)
                    .Select(u => new
                    {
                        u.Id,
                        u.Name,
                        u.Email,
                        u.RoleId,
                        RoleName = u.Role != null ? u.Role.Name : string.Empty,
                        u.BranchId,
                        BranchName = u.Branch != null ? u.Branch.Name : null,
                        u.IsActive,
                        u.CreatedAt,
                        u.TenantId,
                        TenantName = u.Tenant != null ? u.Tenant.Name : null,
                        DirectPermissionIds = u.UserPermissions.Select(up => up.PermissionId).ToList()
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (user is null)
                {
                    return new Result
                    {
                        IsSuccess = false,
                        StatusCode = 404,
                        Status = "Error",
                        Message = "User not found"
                    };
                }

                // Effective access = permissions the role grants + permissions given directly to the user.
                var rolePermissions = isOwnRecord ? _db.RolePermissions.IgnoreQueryFilters() : _db.RolePermissions;
                var rolePermissionIds = await rolePermissions
                    .Where(rp => rp.RoleId == user.RoleId)
                    .Select(rp => rp.PermissionId)
                    .ToListAsync(cancellationToken);

                var allPermissionIds = rolePermissionIds
                    .Union(user.DirectPermissionIds)
                    .ToList();

                var permissions = await _db.Permissions
                    .Where(p => allPermissionIds.Contains(p.Id))
                    .OrderBy(p => p.Name)
                    .Select(p => new PermissionResponse(p.Id, p.Name, p.Description))
                    .ToListAsync(cancellationToken);

                var response = new UserDetailResponse(
                    user.Id,
                    user.Name,
                    user.Email,
                    user.RoleId,
                    user.RoleName,
                    user.BranchId,
                    user.BranchName,
                    user.IsActive,
                    user.CreatedAt,
                    permissions,
                    user.DirectPermissionIds,
                    user.TenantId,
                    user.TenantName);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = "User retrieved successfully",
                    Data = response
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user {UserId}", request.Id);
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Status = "Error",
                    Message = "An error occurred while retrieving the user."
                };
            }
        }
    }
}
