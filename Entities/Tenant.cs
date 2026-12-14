using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Entities
{
    // An organization that rents the system (one company = one tenant).
    //
    // It does NOT inherit BaseEntity on purpose: BaseEntity.Id is int, but a tenant
    // needs a Guid id so it stays unique across databases/schemas when (in a future
    // phase) a tenant can get its own schema. So Tenant keeps its own Guid Id + audit.
    //
    // A tenant is the top "umbrella" above Branch: TenantId says WHICH organization,
    // BranchId says which branch inside it. SuperAdmin (platform owner) has no tenant.
    public class Tenant
    {
        public Guid Id { get; set; }

        // Organization name, given by SuperAdmin when the tenant is created.
        public string Name { get; set; } = string.Empty;

        // Human-readable unique code (e.g. "ACME-7X2K"). The Guid is not readable, so
        // this is used for support tickets, admin panel, invoice headers. Not used for login.
        public string Code { get; set; } = string.Empty;

        // Reuses EntityStatus: 0 = Active, 1 = InActive/Suspended, 2 = Deleted.
        // A suspended tenant cannot log in (checked at login).
        public int Status { get; set; } = (int)EntityStatus.Active;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; }

        // FUTURE (not now): StorageMode, SchemaName, SubscriptionPlanId — added in a later phase.
    }
}
