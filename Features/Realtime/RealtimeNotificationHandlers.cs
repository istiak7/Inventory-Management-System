using Inventory_Management_System.Shared.CurrentUser;
using MediatR;
using Microsoft.AspNetCore.SignalR;

namespace Inventory_Management_System.Features.Realtime
{
    // Each handler pushes one thin event to the right SignalR group(s). All pushes are wrapped so a
    // SignalR failure can never fail the business request: the database has already committed, and
    // the client recovers on its next refetch / on reconnect. Payloads carry ids only (no PII).

    public sealed class CatalogChangedHandler(IHubContext<InventoryHub> hub, ITenantContext tenant, ILogger<CatalogChangedHandler> log)
        : INotificationHandler<CatalogChanged>
    {
        public Task Handle(CatalogChanged n, CancellationToken ct) =>
            RealtimePush.Send(tenant, t => hub.Clients.Group(RealtimeGroups.Catalog(t)), "CatalogChanged", n, log, ct);
    }

    public sealed class PurchaseChangedHandler(IHubContext<InventoryHub> hub, ITenantContext tenant, ILogger<PurchaseChangedHandler> log)
        : INotificationHandler<PurchaseChanged>
    {
        public Task Handle(PurchaseChanged n, CancellationToken ct) =>
            RealtimePush.Send(tenant, t => hub.Clients.Groups(RealtimeGroups.Branch(t, n.BranchId), RealtimeGroups.Admins(t)),
                "PurchaseChanged", n, log, ct);
    }

    public sealed class StockChangedHandler(IHubContext<InventoryHub> hub, ITenantContext tenant, ILogger<StockChangedHandler> log)
        : INotificationHandler<StockChanged>
    {
        public Task Handle(StockChanged n, CancellationToken ct) =>
            RealtimePush.Send(tenant, t => hub.Clients.Groups(RealtimeGroups.Branch(t, n.BranchId), RealtimeGroups.Admins(t)),
                "StockChanged", n, log, ct);
    }

    public sealed class LowStockAlertHandler(IHubContext<InventoryHub> hub, ITenantContext tenant, ILogger<LowStockAlertHandler> log)
        : INotificationHandler<LowStockAlert>
    {
        public Task Handle(LowStockAlert n, CancellationToken ct) =>
            RealtimePush.Send(tenant, t => hub.Clients.Groups(RealtimeGroups.Branch(t, n.BranchId), RealtimeGroups.Admins(t)),
                "LowStockAlert", n, log, ct);
    }

    public sealed class TransferChangedHandler(IHubContext<InventoryHub> hub, ITenantContext tenant, ILogger<TransferChangedHandler> log)
        : INotificationHandler<TransferChanged>
    {
        public Task Handle(TransferChanged n, CancellationToken ct) =>
            RealtimePush.Send(
                tenant,
                t => hub.Clients.Groups(
                    RealtimeGroups.Branch(t, n.SourceBranchId),
                    RealtimeGroups.Branch(t, n.DestinationBranchId),
                    RealtimeGroups.Admins(t)),
                "TransferChanged", n, log, ct);
    }

    public sealed class SaleChangedHandler(IHubContext<InventoryHub> hub, ITenantContext tenant, ILogger<SaleChangedHandler> log)
        : INotificationHandler<SaleChanged>
    {
        public Task Handle(SaleChanged n, CancellationToken ct) =>
            RealtimePush.Send(tenant, t => hub.Clients.Groups(RealtimeGroups.Branch(t, n.BranchId), RealtimeGroups.Admins(t)),
                "SaleChanged", n, log, ct);
    }

    public sealed class QuotationChangedHandler(IHubContext<InventoryHub> hub, ITenantContext tenant, ILogger<QuotationChangedHandler> log)
        : INotificationHandler<QuotationChanged>
    {
        public Task Handle(QuotationChanged n, CancellationToken ct) =>
            RealtimePush.Send(tenant, t => hub.Clients.Groups(RealtimeGroups.Branch(t, n.BranchId), RealtimeGroups.Admins(t)),
                "QuotationChanged", n, log, ct);
    }

    public sealed class WarrantyChangedHandler(IHubContext<InventoryHub> hub, ITenantContext tenant, ILogger<WarrantyChangedHandler> log)
        : INotificationHandler<WarrantyChanged>
    {
        public Task Handle(WarrantyChanged n, CancellationToken ct) =>
            RealtimePush.Send(tenant, t => hub.Clients.Groups(RealtimeGroups.Branch(t, n.BranchId), RealtimeGroups.Admins(t)),
                "WarrantyChanged", n, log, ct);
    }

    public sealed class PartyChangedHandler(IHubContext<InventoryHub> hub, ITenantContext tenant, ILogger<PartyChangedHandler> log)
        : INotificationHandler<PartyChanged>
    {
        public Task Handle(PartyChanged n, CancellationToken ct) =>
            RealtimePush.Send(tenant, t => hub.Clients.Groups(RealtimeGroups.Branch(t, n.BranchId), RealtimeGroups.Admins(t)),
                "PartyChanged", n, log, ct);
    }

    // Customer/supplier master records have no branch (shared across all branches), so this goes to
    // everyone. It is sent under the same "PartyChanged" client event name so the client needs only
    // one handler.
    public sealed class PartyMasterChangedHandler(IHubContext<InventoryHub> hub, ITenantContext tenant, ILogger<PartyMasterChangedHandler> log)
        : INotificationHandler<PartyMasterChanged>
    {
        public Task Handle(PartyMasterChanged n, CancellationToken ct) =>
            RealtimePush.Send(tenant, t => hub.Clients.Group(RealtimeGroups.Catalog(t)), "PartyChanged", n, log, ct);
    }

    // Shared push helper: send and swallow+log any error (the DB is already committed).
    internal static class RealtimePush
    {
        // Events go only to the groups of the tenant that made the change (P-05). The notification
        // is published inside the request that changed the data, so EffectiveTenantId is that tenant.
        // With no tenant (platform view cannot write, so this should not happen) nothing is sent.
        public static async Task Send(ITenantContext tenant, Func<Guid, IClientProxy> clientsFor, string method, object payload, ILogger log, CancellationToken ct)
        {
            if (tenant.EffectiveTenantId is not { } tenantId) return;
            try
            {
                await clientsFor(tenantId).SendAsync(method, payload, ct);
            }
            catch (Exception ex)
            {
                // Non-fatal: a dropped real-time signal self-heals on the client's next refetch.
                log.LogWarning(ex, "SignalR push failed for {Method}", method);
            }
        }
    }
}
