using Inventory_Management_System.Database;
using Microsoft.EntityFrameworkCore;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Shared.CurrentUser
{
    // Who may call which API route, read from System Setup -> Menu Action and the roles' grants.
    //
    // A route that is listed on a menu action is "managed": only roles that have one of the
    // actions listing it may call it. A route that no action lists is not managed, and the
    // endpoint's own fixed rule (RequirePermission / AdminOnly / logged in) still decides.
    //
    // The tables are small and read on every request, so they are kept in memory and reloaded
    // only after something changes (Invalidate is called by the commands that change them).
    public sealed class MenuActionAccess(IServiceScopeFactory _scopeFactory)
    {
        // The built-in administrative role: it always has every menu and action.
        public const string AdminRoleName = "Admin";

        // The maintenance team's own built-in role. It has everything Admin has, plus the
        // Super Admin-only APIs, and its accounts cannot be seen or changed by anyone else
        // (so the client's admins cannot lock the maintenance team out, and the other way
        // round the client's Admin account is never touched by it).
        public const string SuperAdminRoleName = "SuperAdmin";

        public static bool IsSuperAdminRoleName(string? roleName) =>
            string.Equals(roleName, SuperAdminRoleName, StringComparison.OrdinalIgnoreCase);

        // Admin or Super Admin: the roles with built-in full access.
        public static bool IsFullAccessRoleName(string? roleName) =>
            string.Equals(roleName, AdminRoleName, StringComparison.OrdinalIgnoreCase)
            || IsSuperAdminRoleName(roleName);

        // Routes that are part of simply being logged in. They are never managed by menu
        // actions, so a mistake in System Setup cannot lock everyone out of logging in or out,
        // seeing their own account or loading the menu.
        public static readonly IReadOnlySet<string> AlwaysAllowedRoutes =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "POST /login",
                "POST /logout",
                "POST /refresh-token",
                "GET /me",
                "POST /change-password",
                "GET /get-navigation",
                "GET /health",
                // The setup warning and the page gates read it on every screen.
                "GET /get-system-setup-status",
            };

        private volatile Snapshot? _snapshot;
        private readonly SemaphoreSlim _loadLock = new(1, 1);

        // Each signed-in user's current role, branch and status, read once and kept until the
        // user is changed (InvalidateUser). Null = the user no longer exists.
        private readonly System.Collections.Concurrent.ConcurrentDictionary<int, UserState?> _users = new();

        public sealed record UserState(int RoleId, int? BranchId, Guid? TenantId, bool IsActive);

        // Call after changing menu actions, menus or a role's grants.
        public void Invalidate()
        {
            _snapshot = null;
            _users.Clear();
        }

        // Call after creating, changing or deleting a user.
        public void InvalidateUser(int userId) => _users.TryRemove(userId, out _);

        // True while the access token still describes the user as they are now: active, with the
        // same role and branch. A token from before a role change, a branch move, deactivation or
        // deletion is refused (401), so the app renews it and gets the user's current access at
        // once instead of keeping the old one until the token expires.
        public async Task<bool> IsTokenCurrentAsync(
            System.Security.Claims.ClaimsPrincipal principal, CancellationToken cancellationToken = default)
        {
            if (!int.TryParse(principal.FindFirst("id")?.Value, out var userId)) return false;
            if (!int.TryParse(principal.FindFirst("roleId")?.Value, out var roleId)) return false;
            var branchClaim = principal.FindFirst("branchId")?.Value;
            int? branchId = int.TryParse(branchClaim, out var b) ? b : null;
            var tenantClaim = principal.FindFirst("tenantId")?.Value;
            Guid? tenantId = Guid.TryParse(tenantClaim, out var t) ? t : null;

            if (!_users.TryGetValue(userId, out var state))
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                // IgnoreQueryFilters: look the user up by id regardless of tenant/branch filters,
                // then compare the token's claims to the real values below.
                state = await db.Users.AsNoTracking().IgnoreQueryFilters()
                    .Where(u => u.Id == userId)
                    .Select(u => new UserState(u.RoleId, u.BranchId, u.TenantId, u.IsActive == (int)EntityStatus.Active))
                    .FirstOrDefaultAsync(cancellationToken);
                _users[userId] = state;
            }

            // Reject the token if the user changed role, branch, tenant or was disabled — so moving
            // a user to another tenant (or suspending it) invalidates their old token immediately.
            return state is not null && state.IsActive
                && state.RoleId == roleId && state.BranchId == branchId && state.TenantId == tenantId;
        }

        // "METHOD /route", the same text the Menu Action page stores (see ApiRouteCatalog).
        public static IEnumerable<string> RouteKeys(Endpoint? endpoint)
        {
            if (endpoint is not RouteEndpoint routeEndpoint) yield break;
            var pattern = "/" + (routeEndpoint.RoutePattern.RawText ?? string.Empty).TrimStart('/');
            var methods = routeEndpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["ANY"];
            foreach (var method in methods) yield return $"{method} {pattern}";
        }

        public async Task<Snapshot> GetAsync(CancellationToken cancellationToken = default)
        {
            var current = _snapshot;
            if (current is not null) return current;

            await _loadLock.WaitAsync(cancellationToken);
            try
            {
                if (_snapshot is not null) return _snapshot;
                _snapshot = await LoadAsync(cancellationToken);
                return _snapshot;
            }
            finally
            {
                _loadLock.Release();
            }
        }

        private async Task<Snapshot> LoadAsync(CancellationToken cancellationToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            const int active = (int)EntityStatus.Active;

            // Only actions of menus that are still in use count.
            var actions = await db.AppMenuActions.AsNoTracking()
                .Where(a => a.IsActive == active && a.Menu.IsActive == active)
                .Select(a => new { a.Id, a.MenuId, a.ApiRoutes, a.ComponentCode, PageRoute = a.Menu.FrontendRoute })
                .ToListAsync(cancellationToken);

            // "page route|action code" -> the actions with that code on that page.
            var actionsByPageCode = actions
                .GroupBy(a => PageCodeKey(a.PageRoute, a.ComponentCode), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Select(a => a.Id).ToHashSet(), StringComparer.OrdinalIgnoreCase);

            var actionsByRoute = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
            foreach (var action in actions)
            {
                foreach (var route in action.ApiRoutes)
                {
                    var key = route.Trim();
                    if (key.Length == 0 || AlwaysAllowedRoutes.Contains(key)) continue;
                    if (!actionsByRoute.TryGetValue(key, out var ids))
                        actionsByRoute[key] = ids = [];
                    ids.Add(action.Id);
                }
            }

            var activeActionIds = actions.Select(a => a.Id).ToHashSet();
            var grants = await db.RoleMenuActions.AsNoTracking()
                .Where(g => g.IsActive == active && g.Role.IsActive == active)
                .Select(g => new { g.RoleId, g.MenuActionId })
                .ToListAsync(cancellationToken);

            var actionsByRole = grants
                .Where(g => activeActionIds.Contains(g.MenuActionId))
                .GroupBy(g => g.RoleId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.MenuActionId).ToHashSet());

            // Actions of the maintenance team's own pages (Visible To: Super Admin only).
            var superAdminOnlyMenus = await MenuVisibility.SuperAdminOnlyIdsAsync(db, cancellationToken);
            var superAdminOnlyActions = actions
                .Where(a => superAdminOnlyMenus.Contains(a.MenuId))
                .Select(a => a.Id)
                .ToHashSet();

            return new Snapshot(actionsByRoute, actionsByRole, actionsByPageCode, superAdminOnlyActions);
        }

        private static string PageCodeKey(string pageRoute, string actionCode) =>
            $"{pageRoute.Trim()}|{actionCode.Trim()}";

        // True when the role was given the action with this code on this page (e.g. "/pos",
        // "discount"). For rules that are not a single API route, such as "may give a discount".
        // Admins are not looked at here: check ICurrentUser.IsAdmin first.
        public async Task<bool> RoleHasActionAsync(
            int? roleId, string pageRoute, string actionCode, CancellationToken cancellationToken = default)
        {
            var snapshot = await GetAsync(cancellationToken);
            return snapshot.ActionsByPageCode.TryGetValue(PageCodeKey(pageRoute, actionCode), out var ids)
                && snapshot.ActionsOf(roleId).Overlaps(ids);
        }

        public sealed record Snapshot(
            IReadOnlyDictionary<string, HashSet<int>> ActionsByRoute,
            IReadOnlyDictionary<int, HashSet<int>> ActionsByRole,
            IReadOnlyDictionary<string, HashSet<int>> ActionsByPageCode,
            IReadOnlySet<int> SuperAdminOnlyActions)
        {
            public IReadOnlySet<int> ActionsOf(int? roleId) =>
                roleId is int id && ActionsByRole.TryGetValue(id, out var ids) ? ids : new HashSet<int>();
        }
    }
}
