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
        public const string ActingTenantItemKey = "ActingTenantId";

        public async Task InvokeAsync(
            HttpContext context,
            ICurrentUser currentUser,
            ITenantContext tenantContext,
            IServiceScopeFactory scopeFactory)
        {
            // A browser cannot set headers on the SignalR WebSocket handshake, so for the hub the
            // acting tenant arrives as the "acting_tenant" query string instead (same validation).
            var rawTenant = context.Request.Headers[HeaderName].FirstOrDefault();
            if (string.IsNullOrEmpty(rawTenant) && context.Request.Path.StartsWithSegments("/hubs"))
                rawTenant = context.Request.Query["acting_tenant"].FirstOrDefault();

            if (currentUser.IsSuperAdmin && Guid.TryParse(rawTenant, out var tenantId))
            {
                // Validate in a separate scope so the request-scoped AppDbContext is not created
                // before we set the acting tenant (it must capture the tenant we select here).
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var valid = await db.Tenants
                    .AnyAsync(t => t.Id == tenantId && t.Status == (int)EntityStatus.Active);

                if (valid)
                {
                    tenantContext.SetActingTenant(tenantId);
                    // Lets the SignalR hub (which runs in its own scope) read the validated tenant.
                    context.Items[ActingTenantItemKey] = tenantId;
                }
            }

            // Fail closed (P-01b): a signed-in user who is not the platform SuperAdmin MUST belong to a
            // tenant. A token without a tenant would otherwise turn every tenant filter off.
            if (currentUser.IsAuthenticated && !currentUser.IsSuperAdmin && currentUser.TenantId is null)
            {
                await WriteForbiddenAsync(context, "Your account is not linked to an organization. Please contact support.");
                return;
            }

            // Platform view is read-only (P-01a): the SuperAdmin must pick a tenant before changing
            // tenant data. Otherwise a write runs with every tenant filter off (cross-tenant edits/deletes,
            // and new rows saved with no tenant).
            if (currentUser.IsAuthenticated
                && currentUser.IsSuperAdmin
                && tenantContext.EffectiveTenantId is null
                && IsWrite(context.Request.Method)
                && !IsPlatformWritePath(context.Request.Path))
            {
                await WriteForbiddenAsync(context, "Select a tenant in the header before changing data. Platform view is read-only.");
                return;
            }

            await next(context);
        }

        private static bool IsWrite(string method) =>
            HttpMethods.IsPost(method) || HttpMethods.IsPut(method)
            || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);

        // Writes that are platform-level by nature and so are allowed without a selected tenant:
        // sign-in/out, tenant management, the global menu catalogue (tables with no TenantId),
        // the SuperAdmin's own password, and the realtime hub handshake.
        private static readonly string[] PlatformWritePrefixes =
        [
            "/login", "/refresh-token", "/logout", "/change-password", "/create-tenant", "/tenants",
            "/create-menu", "/update-menu", "/delete-menu",
            "/create-module", "/update-module", "/delete-module",
            "/create-submodule", "/update-submodule", "/delete-submodule",
            "/hubs",
        ];

        private static bool IsPlatformWritePath(PathString path) =>
            PlatformWritePrefixes.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase)
                                           || path.Value!.StartsWith(p, StringComparison.OrdinalIgnoreCase));

        private static async Task WriteForbiddenAsync(HttpContext context, string message)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                isSuccess = false,
                statusCode = 403,
                status = "Error",
                message,
                data = (object?)null,
            });
        }
    }
}
