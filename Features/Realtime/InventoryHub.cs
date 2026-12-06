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
            // Groups are chosen only from the signed JWT, never from anything the client sends,
            // so a user can never subscribe to another branch's stream.
            var branchId = Context.User?.FindFirst("branchId")?.Value;

            // Everyone receives global catalog changes (products/categories/brands have no branch).
            await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Catalog);

            if (string.IsNullOrEmpty(branchId))
            {
                // Empty branch claim = Admin / Super Admin: they see every branch.
                await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Admins);
            }
            else
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Branch(branchId));
            }

            await base.OnConnectedAsync();
        }
    }
}
