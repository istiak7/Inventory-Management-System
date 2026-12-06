namespace Inventory_Management_System.Features.Realtime
{
    // Central place for SignalR group names so the hub and the notification handlers agree.
    // Group model mirrors the branch query filters in AppDbContext:
    //   - "catalog": every logged-in connection (global product data).
    //   - "branch-{id}": staff of one branch.
    //   - "admins": Admin / Super Admin users (they see all branches).
    // Branch-scoped events are sent to both "branch-{id}" and "admins".
    public static class RealtimeGroups
    {
        public const string Catalog = "catalog";
        public const string Admins = "admins";

        public static string Branch(int branchId) => $"branch-{branchId}";
        public static string Branch(string branchId) => $"branch-{branchId}";
    }
}
