using Inventory_Management_System.Database;
using Microsoft.EntityFrameworkCore;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Shared.CurrentUser
{
    // System Setup -> Menu -> "Visible To: Super Admin only".
    //
    // Such a menu belongs to the maintenance team: only the Super Admin role sees it, opens it
    // or calls its API routes. Unlike the other "Visible To" values it is not a fallback: it
    // wins over menu actions and over the Admin role's full access. A folder marked this way
    // takes everything below it along. Like the Super Admin role itself, these menus do not
    // exist for anyone else (System Setup lists leave them out and answer 404).
    public static class MenuVisibility
    {
        // The value stored in AppMenu.Permission.
        public const string SuperAdminOnly = "superadmin";

        public static bool IsSuperAdminOnly(string? permission) =>
            string.Equals(permission?.Trim(), SuperAdminOnly, StringComparison.OrdinalIgnoreCase);

        // Ids of the menus that are Super Admin only: marked so themselves, or inside a folder
        // that is.
        public static HashSet<int> SuperAdminOnlyIds(
            IEnumerable<(int Id, int? ParentId, string? Permission)> menus)
        {
            var byId = menus.ToDictionary(m => m.Id);
            var result = new HashSet<int>();

            foreach (var menu in byId.Values)
            {
                var seen = new HashSet<int>();
                (int Id, int? ParentId, string? Permission)? current = menu;
                while (current is { } c && seen.Add(c.Id))
                {
                    if (IsSuperAdminOnly(c.Permission) || result.Contains(c.Id))
                    {
                        result.Add(menu.Id);
                        break;
                    }
                    current = c.ParentId is int parentId && byId.TryGetValue(parentId, out var parent)
                        ? parent
                        : null;
                }
            }

            return result;
        }

        public static async Task<HashSet<int>> SuperAdminOnlyIdsAsync(
            AppDbContext db, CancellationToken cancellationToken = default)
        {
            var menus = await db.AppMenus.AsNoTracking()
                .Where(m => m.IsActive != (int)EntityStatus.Deleted)
                .Select(m => new { m.Id, m.ParentId, m.Permission })
                .ToListAsync(cancellationToken);

            // Nothing is marked on most installations: skip walking the tree.
            if (!menus.Any(m => IsSuperAdminOnly(m.Permission))) return [];
            return SuperAdminOnlyIds(menus.Select(m => (m.Id, m.ParentId, (string?)m.Permission)));
        }

        // The ids to keep away from this user: none for a Super Admin.
        public static async Task<HashSet<int>> HiddenIdsAsync(
            AppDbContext db, ICurrentUser currentUser, CancellationToken cancellationToken = default) =>
            currentUser.IsSuperAdmin ? [] : await SuperAdminOnlyIdsAsync(db, cancellationToken);
    }
}
