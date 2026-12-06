using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace Inventory_Management_System.Features.Realtime
{
    // Each handler pushes one thin event to the right SignalR group(s). All pushes are wrapped so a
    // SignalR failure can never fail the business request: the database has already committed, and
    // the client recovers on its next refetch / on reconnect. Payloads carry ids only (no PII).

    public sealed class CatalogChangedHandler(IHubContext<InventoryHub> hub, ILogger<CatalogChangedHandler> log)
        : INotificationHandler<CatalogChanged>
    {
        public Task Handle(CatalogChanged n, CancellationToken ct) =>
            RealtimePush.Send(hub.Clients.Group(RealtimeGroups.Catalog), "CatalogChanged", n, log, ct);
    }

    public sealed class PurchaseChangedHandler(IHubContext<InventoryHub> hub, ILogger<PurchaseChangedHandler> log)
        : INotificationHandler<PurchaseChanged>
    {
        public Task Handle(PurchaseChanged n, CancellationToken ct) =>
            RealtimePush.Send(hub.Clients.Groups(RealtimeGroups.Branch(n.BranchId), RealtimeGroups.Admins),
                "PurchaseChanged", n, log, ct);
    }

    public sealed class StockChangedHandler(IHubContext<InventoryHub> hub, ILogger<StockChangedHandler> log)
        : INotificationHandler<StockChanged>
    {
        public Task Handle(StockChanged n, CancellationToken ct) =>
            RealtimePush.Send(hub.Clients.Groups(RealtimeGroups.Branch(n.BranchId), RealtimeGroups.Admins),
                "StockChanged", n, log, ct);
    }

    public sealed class LowStockAlertHandler(IHubContext<InventoryHub> hub, ILogger<LowStockAlertHandler> log)
        : INotificationHandler<LowStockAlert>
    {
        public Task Handle(LowStockAlert n, CancellationToken ct) =>
            RealtimePush.Send(hub.Clients.Groups(RealtimeGroups.Branch(n.BranchId), RealtimeGroups.Admins),
                "LowStockAlert", n, log, ct);
    }

    public sealed class TransferChangedHandler(IHubContext<InventoryHub> hub, ILogger<TransferChangedHandler> log)
        : INotificationHandler<TransferChanged>
    {
        public Task Handle(TransferChanged n, CancellationToken ct) =>
            RealtimePush.Send(
                hub.Clients.Groups(
                    RealtimeGroups.Branch(n.SourceBranchId),
                    RealtimeGroups.Branch(n.DestinationBranchId),
                    RealtimeGroups.Admins),
                "TransferChanged", n, log, ct);
    }

    public sealed class SaleChangedHandler(IHubContext<InventoryHub> hub, ILogger<SaleChangedHandler> log)
        : INotificationHandler<SaleChanged>
    {
        public Task Handle(SaleChanged n, CancellationToken ct) =>
            RealtimePush.Send(hub.Clients.Groups(RealtimeGroups.Branch(n.BranchId), RealtimeGroups.Admins),
                "SaleChanged", n, log, ct);
    }

    public sealed class QuotationChangedHandler(IHubContext<InventoryHub> hub, ILogger<QuotationChangedHandler> log)
        : INotificationHandler<QuotationChanged>
    {
        public Task Handle(QuotationChanged n, CancellationToken ct) =>
            RealtimePush.Send(hub.Clients.Groups(RealtimeGroups.Branch(n.BranchId), RealtimeGroups.Admins),
                "QuotationChanged", n, log, ct);
    }

    public sealed class WarrantyChangedHandler(IHubContext<InventoryHub> hub, ILogger<WarrantyChangedHandler> log)
        : INotificationHandler<WarrantyChanged>
    {
        public Task Handle(WarrantyChanged n, CancellationToken ct) =>
            RealtimePush.Send(hub.Clients.Groups(RealtimeGroups.Branch(n.BranchId), RealtimeGroups.Admins),
                "WarrantyChanged", n, log, ct);
    }

    public sealed class PartyChangedHandler(IHubContext<InventoryHub> hub, ILogger<PartyChangedHandler> log)
        : INotificationHandler<PartyChanged>
    {
        public Task Handle(PartyChanged n, CancellationToken ct) =>
            RealtimePush.Send(hub.Clients.Groups(RealtimeGroups.Branch(n.BranchId), RealtimeGroups.Admins),
                "PartyChanged", n, log, ct);
    }

    // Customer/supplier master records have no branch (shared across all branches), so this goes to
    // everyone. It is sent under the same "PartyChanged" client event name so the client needs only
    // one handler.
    public sealed class PartyMasterChangedHandler(IHubContext<InventoryHub> hub, ILogger<PartyMasterChangedHandler> log)
        : INotificationHandler<PartyMasterChanged>
    {
        public Task Handle(PartyMasterChanged n, CancellationToken ct) =>
            RealtimePush.Send(hub.Clients.Group(RealtimeGroups.Catalog), "PartyChanged", n, log, ct);
    }

    // Shared push helper: send and swallow+log any error (the DB is already committed).
    internal static class RealtimePush
    {
        public static async Task Send(IClientProxy clients, string method, object payload, ILogger log, CancellationToken ct)
        {
            try
            {
                await clients.SendAsync(method, payload, ct);
            }
            catch (Exception ex)
            {
                // Non-fatal: a dropped real-time signal self-heals on the client's next refetch.
                log.LogWarning(ex, "SignalR push failed for {Method}", method);
            }
        }
    }
}
