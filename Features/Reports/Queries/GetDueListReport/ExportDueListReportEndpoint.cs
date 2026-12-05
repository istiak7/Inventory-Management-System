using Inventory_Management_System.Features.Reports.Shared;
using Inventory_Management_System.Features.Reports.Shared.Dtos;
using Inventory_Management_System.Features.Reports.Shared.Export;
using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Reports.Queries.GetDueListReport
{
    public class ExportDueListReportEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/export-due-list-report", async (
                IMediator mediator,
                DateTime? startDate = null,
                DateTime? endDate = null,
                int? customerId = null,
                int? branchId = null,
                string? invoiceNumber = null,
                string? search = null,
                string? paymentStatus = null,
                string? view = null,
                string? sortBy = null,
                bool sortDescending = true,
                string? columns = null) =>
            {
                var result = await mediator.Send(new GetDueListReportQuery(
                    1, ReportPaging.MaxExportPageSize, startDate, endDate, customerId, branchId,
                    invoiceNumber, search, paymentStatus, view, sortBy, sortDescending)
                { IsExport = true });

                if (!result.IsSuccess || result.Data is not DueListReportResponse report)
                    return Results.Ok(result);

                var summary = report.Summary;
                var byCustomer = report.Customers is not null;

                var filters = new[]
                {
                    ("Date range", ReportWorkbook.DateRangeLabel(startDate, endDate)),
                    ("View", byCustomer ? "Customer-wise" : "Invoice-wise"),
                    ("Payment status", ReportWorkbook.Or(string.IsNullOrWhiteSpace(paymentStatus) ? null : DuePaymentStatuses.Label(paymentStatus))),
                    ("Invoice", ReportWorkbook.Or(invoiceNumber, "-")),
                    ("Search", ReportWorkbook.Or(search, "-")),
                    ("Rows", (byCustomer ? report.Customers!.Items.Count : report.Rows!.Items.Count).ToString()),
                };

                var totals = new ReportTotal[]
                {
                    new("Total outstanding due", summary.TotalDue, ReportWorkbook.MoneyFormat),
                    new("Customers with dues", summary.CustomerCount, ReportWorkbook.WholeNumberFormat),
                    new("Due invoices", summary.InvoiceCount, ReportWorkbook.WholeNumberFormat),
                    new("Total invoice amount", summary.TotalInvoiceAmount, ReportWorkbook.MoneyFormat),
                    new("Total paid", summary.TotalPaid, ReportWorkbook.MoneyFormat),
                    new("Total returned", summary.TotalReturned, ReportWorkbook.MoneyFormat),
                };

                var bytes = byCustomer
                    ? ReportWorkbook.Build(
                        "Due List",
                        "Due List - Customer-wise",
                        filters,
                        new ReportColumn<DueCustomerRow>[]
                        {
                            new("Customer", r => r.CustomerName),
                            new("Phone", r => r.PhoneNumber),
                            new("Invoices", r => r.InvoiceCount, ReportWorkbook.WholeNumberFormat),
                            new("Oldest invoice", r => r.OldestInvoiceDate, ReportWorkbook.DateFormat),
                            new("Latest invoice", r => r.LatestInvoiceDate, ReportWorkbook.DateFormat),
                            new("Days", r => r.DaysOutstanding, ReportWorkbook.WholeNumberFormat),
                            new("Total", r => r.TotalAmount, ReportWorkbook.MoneyFormat),
                            new("Paid", r => r.PaidAmount, ReportWorkbook.MoneyFormat),
                            new("Returned", r => r.ReturnedAmount, ReportWorkbook.MoneyFormat),
                            new("Due", r => r.DueAmount, ReportWorkbook.MoneyFormat),
                        },
                        report.Customers!.Items,
                        totals,
                        columns)
                    : ReportWorkbook.Build(
                        "Due List",
                        "Due List - Invoice-wise",
                        filters,
                        new ReportColumn<DueInvoiceRow>[]
                        {
                            new("Date", r => r.SaleDate, ReportWorkbook.DateTimeFormat),
                            new("Invoice", r => r.InvoiceNumber),
                            new("Customer", r => r.CustomerName),
                            new("Phone", r => r.PhoneNumber),
                            new("Warehouse", r => r.BranchName),
                            new("Sale type", r => ReportPaymentTerms.Label(r.SaleType)),
                            new("Status", r => DuePaymentStatuses.Label(r.PaymentStatus)),
                            new("Days", r => r.DaysOutstanding, ReportWorkbook.WholeNumberFormat),
                            new("Total", r => r.TotalAmount, ReportWorkbook.MoneyFormat),
                            new("Paid", r => r.PaidAmount, ReportWorkbook.MoneyFormat),
                            new("Returned", r => r.ReturnedAmount, ReportWorkbook.MoneyFormat),
                            new("Due", r => r.DueAmount, ReportWorkbook.MoneyFormat),
                            new("Payments", r => FormatPayments(r.Payments)),
                        },
                        report.Rows!.Items,
                        totals,
                        columns);

                return Results.File(bytes, ReportWorkbook.ContentType,
                    ReportWorkbook.FileName("Due_List", startDate, endDate));
            }).WithTags("Reports").RequirePermission(Permissions.ReportsView);
        }

        private static string FormatPayments(IReadOnlyList<ReportPaymentAllocation> payments) =>
            payments.Count == 0
                ? string.Empty
                : string.Join("; ", payments.Select(p =>
                    $"{p.PaymentDate:yyyy-MM-dd} {p.PaymentMethod} {p.Amount:0.00}"));
    }
}
