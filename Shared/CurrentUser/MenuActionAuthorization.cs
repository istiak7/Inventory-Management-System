using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Inventory_Management_System.Shared.CurrentUser
{
    // The one authorization check every protected endpoint goes through.
    //
    //   0. Super Admin           -> allowed. A route that is only on actions of "Super Admin
    //                               only" pages (System Setup -> Menu) -> nobody else, the
    //                               Admin role included.
    //   1. Admin                 -> allowed (built-in full access).
    //   2. Route is on a menu action (System Setup -> Menu Action)
    //                            -> allowed only if the user's role has one of those actions.
    //   3. Route is on no action -> the endpoint's own fixed rule decides, as before:
    //                               AdminOnly = admins only, RequirePermission(x) = permission
    //                               claim x, plain RequireAuthorization() = any logged-in user.
    public sealed class MenuActionRequirement(string? fallbackPermission, bool adminOnly) : IAuthorizationRequirement
    {
        public string? FallbackPermission { get; } = fallbackPermission;
        public bool AdminOnly { get; } = adminOnly;

        public static AuthorizationPolicy Policy(string? fallbackPermission = null, bool adminOnly = false) =>
            new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new MenuActionRequirement(fallbackPermission, adminOnly))
                .Build();
    }

    public sealed class MenuActionAuthorizationHandler(MenuActionAccess _access)
        : AuthorizationHandler<MenuActionRequirement>
    {
        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            MenuActionRequirement requirement)
        {
            var user = context.User;
            if (user.Identity?.IsAuthenticated != true) return; // answered with 401

            if (user.IsSuperAdmin())
            {
                context.Succeed(requirement);
                return;
            }

            var httpContext = context.Resource as HttpContext;
            var routes = MenuActionAccess.RouteKeys(httpContext?.GetEndpoint()).ToList();

            if (routes.Any(MenuActionAccess.AlwaysAllowedRoutes.Contains))
            {
                context.Succeed(requirement);
                return;
            }

            var snapshot = await _access.GetAsync(httpContext?.RequestAborted ?? default);
            var managedBy = routes
                .Where(snapshot.ActionsByRoute.ContainsKey)
                .SelectMany(r => snapshot.ActionsByRoute[r])
                .ToHashSet();

            // Actions of Super Admin only pages give nobody else anything. A route that only
            // such pages use is therefore closed to every other role, the Admin role too; a
            // route another page also uses stays open through that page.
            if (managedBy.Count > 0)
            {
                managedBy.ExceptWith(snapshot.SuperAdminOnlyActions);
                if (managedBy.Count == 0) return;
            }

            if (user.IsAdmin())
            {
                context.Succeed(requirement);
                return;
            }

            if (managedBy.Count > 0)
            {
                var roleId = int.TryParse(user.FindFirst("roleId")?.Value, out var id) ? id : (int?)null;
                if (snapshot.ActionsOf(roleId).Overlaps(managedBy))
                    context.Succeed(requirement);
                return;
            }

            // Not on any menu action: the endpoint's own fixed rule (backward compatible).
            if (requirement.AdminOnly) return;
            if (requirement.FallbackPermission is null
                || user.Claims.Any(c => c.Type == "permission" && c.Value == requirement.FallbackPermission))
            {
                context.Succeed(requirement);
            }
        }
    }

    // Answers a refused request with the usual Result envelope instead of an empty body, so the
    // frontend can show the message. 401 = not logged in (or token expired), 403 = no permission.
    public sealed class ResultAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
    {
        private readonly AuthorizationMiddlewareResultHandler _default = new();

        public async Task HandleAsync(
            RequestDelegate next,
            HttpContext context,
            AuthorizationPolicy policy,
            PolicyAuthorizationResult authorizeResult)
        {
            if (authorizeResult.Forbidden)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new Result
                {
                    IsSuccess = false,
                    StatusCode = StatusCodes.Status403Forbidden,
                    Status = "Forbidden",
                    Message = "You do not have permission to perform this action."
                });
                return;
            }

            await _default.HandleAsync(next, context, policy, authorizeResult);
        }
    }

    public static class MenuActionAuthorizationSetup
    {
        // Registers the check and the policies the endpoints already use.
        public static void AddMenuActionAuthorization(this IServiceCollection services)
        {
            services.AddSingleton<MenuActionAccess>();
            services.AddSingleton<IAuthorizationHandler, MenuActionAuthorizationHandler>();
            services.AddSingleton<IAuthorizationMiddlewareResultHandler, ResultAuthorizationResultHandler>();

            services.AddAuthorization(options =>
            {
                // RequireAuthorization() with no policy name.
                options.DefaultPolicy = MenuActionRequirement.Policy();
                // Management endpoints: admins only unless a menu action grants the route.
                options.AddPolicy("AdminOnly", MenuActionRequirement.Policy(adminOnly: true));
                // Maintenance-team endpoints: the Super Admin role and nobody else. This is a
                // fixed rule on purpose: no menu action can hand these routes to another role.
                options.AddPolicy(SuperAdminOnlyPolicy, new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .RequireRole(MenuActionAccess.SuperAdminRoleName)
                    .Build());
            });
        }

        public const string SuperAdminOnlyPolicy = "SuperAdminOnly";

        // Built-in full access: the Admin role and the Super Admin role.
        public static bool IsAdmin(this ClaimsPrincipal user) =>
            user.IsInRole(MenuActionAccess.AdminRoleName) || user.IsSuperAdmin();

        public static bool IsSuperAdmin(this ClaimsPrincipal user) =>
            user.IsInRole(MenuActionAccess.SuperAdminRoleName);
    }
}
