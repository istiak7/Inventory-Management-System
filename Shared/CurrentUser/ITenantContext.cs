namespace Inventory_Management_System.Shared.CurrentUser
{
    // "Which tenant is THIS request about?" — the one place the rest of the system asks.
    //
    //  - A normal user (tenant admin / employee): always their OWN tenant, from the JWT.
    //    A tenant id sent by the client is ignored for them (never trust client TenantId).
    //  - The platform SuperAdmin: has no tenant of their own, so they may SELECT a tenant to
    //    manage (header "X-Acting-Tenant"). The ActingTenantMiddleware validates that selection
    //    and sets it here. With no selection, EffectiveTenantId is null = platform view (all tenants).
    public interface ITenantContext
    {
        // The tenant whose data this request may see and write. Null = platform view (no tenant).
        Guid? EffectiveTenantId { get; }

        // Set by the ActingTenantMiddleware for a SuperAdmin who selected a valid tenant.
        void SetActingTenant(Guid? tenantId);
    }

    public class TenantContext(ICurrentUser currentUser) : ITenantContext
    {
        private Guid? _actingTenant;
        private bool _actingSet;

        // For a normal user this is simply their own tenant. For SuperAdmin it is the tenant they
        // selected (once the middleware has validated and set it), otherwise null (platform view).
        public Guid? EffectiveTenantId => _actingSet ? _actingTenant : currentUser.TenantId;

        public void SetActingTenant(Guid? tenantId)
        {
            _actingTenant = tenantId;
            _actingSet = true;
        }
    }
}
