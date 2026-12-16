using Inventory_Management_System.Middleware;
using Inventory_Management_System.Shared.CurrentUser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Inventory_Management_System.Features.Realtime
{
    // One real-time hub for the whole app. It carries no business logic and never touches the
    // database. Its only job is to put each connection into the right groups so that server-side
    // code can push "something changed" signals to the right users. All writes still go through
    // the normal REST endpoints; the client reacts to a signal by refetching from the API.
    [Authorize]
    public sealed class InventoryHub : Hub
    {
        public override async Task OnConnectedAsync()
        {
            // Groups are chosen only from the signed JWT (and, for the Super Admin, the acting tenant
            // that ActingTenantMiddleware validated), never from anything else the client sends, so a
            // user can never subscribe to another tenant's or branch's stream.
            var user = Context.User;
            var isSuperAdmin = user?.IsInRole(MenuActionAccess.SuperAdminRoleName) == true;

            Guid? tenantId;
            if (isSuperAdmin)
            {
                // Super Admin: only the validated acting tenant. Platform view (none) = no groups.
                tenantId = Context.GetHttpContext()?.Items[ActingTenantMiddleware.ActingTenantItemKey] as Guid?;
            }
            else
            {
                tenantId = Guid.TryParse(user?.FindFirst("tenantId")?.Value, out var t) ? t : null;
            }

            if (tenantId is null)
            {
                await base.OnConnectedAsync();
                return;
            }

            var tenant = tenantId.Value;
            var branchId = user?.FindFirst("branchId")?.Value;

            // Everyone in the tenant receives that tenant's catalog changes.
            await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Catalog(tenant));

            if (string.IsNullOrEmpty(branchId))
            {
                // Empty branch claim = Admin (or Super Admin acting as the tenant): sees every branch.
                await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Admins(tenant));
            }
            else
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Branch(tenant, branchId));
            }

            await base.OnConnectedAsync();
        }
    }
}
