using Inventory_Management_System.Database;
using Inventory_Management_System.Shared.CurrentUser;
using Microsoft.EntityFrameworkCore;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Middleware
{
    // Lets the platform SuperAdmin pick a tenant to manage ("manage tenant" / "act as tenant").
    // The SuperAdmin sends the tenant's id in the "X-Acting-Tenant" header; we validate it here
    // and, if valid, set it as the request's acting tenant. After that, the SAME tenant-scoped
    // screens a tenant admin uses (roles, data, settings) work for the SuperAdmin on that tenant.
    //
    // Security: this is the ONLY place a client-supplied tenant id is honoured, and ONLY for the
    // SuperAdmin. For every other user the header is ignored — their tenant comes from their account.
    public class ActingTenantMiddleware(RequestDelegate next)
    {
        public const string HeaderName = "X-Acting-Tenant";

        public async Task InvokeAsync(
            HttpContext context,
            ICurrentUser currentUser,
            ITenantContext tenantContext,
            IServiceScopeFactory scopeFactory)
        {
            if (currentUser.IsSuperAdmin
                && Guid.TryParse(context.Request.Headers[HeaderName].FirstOrDefault(), out var tenantId))
            {
                // Validate in a separate scope so the request-scoped AppDbContext is not created
                // before we set the acting tenant (it must capture the tenant we select here).
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var valid = await db.Tenants
                    .AnyAsync(t => t.Id == tenantId && t.Status == (int)EntityStatus.Active);

                if (valid)
                    tenantContext.SetActingTenant(tenantId);
            }

            await next(context);
        }
    }
}
