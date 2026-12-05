using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Reports.Queries.GetDueListReport
{
    public sealed record GetDueListReportQuery(
        int PageNumber = 1,
        int PageSize = 20,
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        int? CustomerId = null,
        int? BranchId = null,
        string? InvoiceNumber = null,
        string? Search = null,
        string? PaymentStatus = null,
        string? View = null,
        string? SortBy = null,
        bool SortDescending = true
    ) : IRequest<Result>
    {
        /// <summary>
        /// Set by the export endpoint only. Lifts the page cap so one page holds the entire
        /// filtered result set; the filters themselves are untouched.
        /// </summary>
        public bool IsExport { get; init; }
    }
}
