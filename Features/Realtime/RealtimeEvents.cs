using MediatR;

namespace Inventory_Management_System.Features.Realtime
{
    // Thin "something changed" events. They carry identifiers only, never full records.
    // A write handler publishes one of these AFTER its database transaction commits; a matching
    // notification handler (RealtimeNotificationHandlers.cs) pushes it to the right SignalR group.
    // The client treats the event only as a hint to refetch from the REST API.

    // Products / categories / brands are global (no branch) -> sent to everyone.
    public sealed record CatalogChanged(int? ProductId, int? ProductVariantId, string Action) : INotification;

    // A purchase order was created, received (approved), rejected or cancelled.
    public sealed record PurchaseChanged(int BranchId, int PurchaseId, string Status) : INotification;

    // Stock changed in a branch (purchase, sale, transfer or return). ProductVariantId is optional:
    // null means "one or more variants changed" (e.g. a multi-line sale) and the client simply
    // refreshes its stock views for that branch.
    public sealed record StockChanged(int BranchId, int? ProductVariantId) : INotification;

    // A variant dropped to or below its low-stock threshold in a branch.
    public sealed record LowStockAlert(int BranchId, int ProductVariantId, int CurrentStock) : INotification;

    // A stock transfer changed state. Affects both the source and destination branches.
    public sealed record TransferChanged(int TransferId, int SourceBranchId, int DestinationBranchId, string Status) : INotification;

    // A sale (standard or POS) was created, edited or voided.
    public sealed record SaleChanged(int BranchId, int SaleId, string Status) : INotification;

    // A quotation changed status or was converted to a sale.
    public sealed record QuotationChanged(int BranchId, int QuotationId, string Status) : INotification;

    // A warranty claim moved through its workflow.
    public sealed record WarrantyChanged(int BranchId, int ClaimId, string Status) : INotification;

    // A payment was posted for a party in a branch (ledger changed) -> sent to that branch + admins.
    public sealed record PartyChanged(int BranchId, int PartyId, string PartyType) : INotification;

    // A customer/supplier master record was created or updated. These have no branch (they are
    // shared across all branches, like products), so this goes to everyone. On the client it still
    // arrives as a "PartyChanged" signal.
    public sealed record PartyMasterChanged(int PartyId, string PartyType) : INotification;
}
