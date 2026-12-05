using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Reports.Queries.GetDueListReport
{
    public class GetDueListReportEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/get-due-list-report", async (
                IMediator mediator,
                int pageNumber = 1,
                int pageSize = 20,
                DateTime? startDate = null,
                DateTime? endDate = null,
                int? customerId = null,
                int? branchId = null,
                string? invoiceNumber = null,
                string? search = null,
                string? paymentStatus = null,
                string? view = null,
                string? sortBy = null,
                bool sortDescending = true) =>
            {
                var result = await mediator.Send(new GetDueListReportQuery(
                    pageNumber, pageSize, startDate, endDate, customerId, branchId,
                    invoiceNumber, search, paymentStatus, view, sortBy, sortDescending));
                return Results.Ok(result);
            }).WithTags("Reports").RequirePermission(Permissions.ReportsView);
        }
    }
}
