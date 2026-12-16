namespace Inventory_Management_System.Features.Realtime
{
    // Central place for SignalR group names so the hub and the notification handlers agree.
    // Every group name carries the tenant id, so one tenant's events can never reach another
    // tenant's connections (P-05). Group model mirrors the branch query filters in AppDbContext:
    //   - "t:{tenant}:catalog": every logged-in connection of that tenant (global product data).
    //   - "t:{tenant}:branch-{id}": staff of one branch of that tenant.
    //   - "t:{tenant}:admins": Admin users of that tenant (they see all branches).
    // Branch-scoped events are sent to both the branch group and the admins group.
    // A Super Admin in Platform view (no tenant selected) joins no group and receives nothing.
    public static class RealtimeGroups
    {
        public static string Catalog(Guid tenantId) => $"t:{tenantId:N}:catalog";
        public static string Admins(Guid tenantId) => $"t:{tenantId:N}:admins";

        public static string Branch(Guid tenantId, int branchId) => $"t:{tenantId:N}:branch-{branchId}";
        public static string Branch(Guid tenantId, string branchId) => $"t:{tenantId:N}:branch-{branchId}";
    }
}
