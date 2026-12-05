using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Entities.Common;
using Inventory_Management_System.Features.Customers.Shared;
using Inventory_Management_System.Features.Reports.Shared;
using Inventory_Management_System.Features.Reports.Shared.Dtos;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Features.Reports.Queries.GetDueListReport
{
    /// <summary>
    /// Outstanding customer dues, by invoice or by customer.
    ///
    /// Nothing is recalculated here. An invoice's PaidAmount, ReturnedAmount and DueAmount are
    /// moved by the sale, payment, discount, return, settlement, edit and void handlers
    /// themselves (Total = Paid + Due + Returned), and the customer ledger is written by the same
    /// handlers — so reading DueAmount is what keeps this list equal to the Customer Sales report
    /// and to the customer's ledger balance. A voided (cancelled) invoice and a fully paid one
    /// have nothing outstanding and are left out.
    /// </summary>
    public class GetDueListReportQueryHandler(
        AppDbContext _dbContext,
        ILogger<GetDueListReportQueryHandler> _logger
    ) : IRequestHandler<GetDueListReportQuery, Result>
    {
        public async Task<Result> Handle(GetDueListReportQuery request, CancellationToken cancellationToken)
        {
            if (!DuePaymentStatuses.IsValid(request.PaymentStatus))
                return Invalid($"PaymentStatus must be one of: {DuePaymentStatuses.Unpaid}, {DuePaymentStatuses.Partial}.");

            if (!DueListViews.IsValid(request.View))
                return Invalid($"View must be one of: {DueListViews.Invoice}, {DueListViews.Customer}.");

            try
            {
                var (pageNumber, pageSize) = ReportPaging.Normalize(request.PageNumber, request.PageSize, request.IsExport);
                var query = BuildQuery(request);

                var invoiceCount = await query.LongCountAsync(cancellationToken);
                var customerCount = await query.Select(s => s.CustomerId).Distinct().LongCountAsync(cancellationToken);
                var totalDue = await query.SumAsync(s => (decimal?)s.DueAmount, cancellationToken) ?? 0m;
                var totalAmount = await query.SumAsync(s => (decimal?)s.TotalAmount, cancellationToken) ?? 0m;
                var totalPaid = await query.SumAsync(s => (decimal?)s.PaidAmount, cancellationToken) ?? 0m;
                var totalReturned = await query.SumAsync(s => (decimal?)s.ReturnedAmount, cancellationToken) ?? 0m;

                var summary = new DueListSummary(totalDue, customerCount, invoiceCount, totalAmount, totalPaid, totalReturned);
                var today = BusinessClock.Today;

                var response = DueListViews.IsCustomer(request.View)
                    ? new DueListReportResponse(summary, DueListViews.Customer, null,
                        await CustomerPage(query, request, customerCount, pageNumber, pageSize, today, cancellationToken))
                    : new DueListReportResponse(summary, DueListViews.Invoice,
                        await InvoicePage(query, request, invoiceCount, pageNumber, pageSize, today, cancellationToken), null);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = "Due list report retrieved successfully",
                    Data = response
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving the due list report");
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Status = "Error",
                    Message = "An error occurred while retrieving the due list report."
                };
            }
        }

        private static Result Invalid(string message) => new()
        {
            IsSuccess = false,
            StatusCode = 400,
            Status = "Error",
            Message = message
        };

        private static int DaysSince(DateTime utc, DateTime today) =>
            Math.Max(0, (today - BusinessClock.ToLocal(utc).Date).Days);

        private static async Task<PagedResult<DueInvoiceRow>> InvoicePage(
            IQueryable<CustomerSale> query, GetDueListReportQuery request, long totalCount,
            int pageNumber, int pageSize, DateTime today, CancellationToken cancellationToken)
        {
            var raw = await SortInvoices(query, request)
                .Skip(ReportPaging.SkipCount(pageNumber, pageSize))
                .Take(pageSize)
                .Select(s => new
                {
                    s.Id,
                    s.InvoiceNumber,
                    s.SaleDate,
                    s.CustomerId,
                    CustomerName = s.Customer.Name,
                    s.Customer.PhoneNumber,
                    s.BranchId,
                    BranchName = s.Branch.Name,
                    s.SaleType,
                    s.TotalAmount,
                    s.PaidAmount,
                    s.ReturnedAmount,
                    s.DueAmount,
                    Payments = s.SaleCustomerPayments
                        .OrderBy(sp => sp.Id)
                        .Select(sp => new
                        {
                            sp.CustomerPaymentId,
                            sp.Amount,
                            sp.CustomerPayment.PaymentDate,
                            sp.CustomerPayment.PaymentMethod
                        })
                        .ToList()
                })
                .ToListAsync(cancellationToken);

            var rows = raw
                .Select(s => new DueInvoiceRow(
                    s.Id,
                    s.InvoiceNumber,
                    s.SaleDate,
                    s.CustomerId,
                    s.CustomerName,
                    s.PhoneNumber,
                    s.BranchId,
                    s.BranchName,
                    s.SaleType.ToString(),
                    s.TotalAmount,
                    s.PaidAmount,
                    s.ReturnedAmount,
                    s.DueAmount,
                    DuePaymentStatuses.For(s.PaidAmount),
                    DaysSince(s.SaleDate, today),
                    s.Payments
                        .Select(p => new ReportPaymentAllocation(
                            p.CustomerPaymentId, p.Amount, p.PaymentDate, p.PaymentMethod))
                        .ToList()))
                .ToList();

            return ReportPaging.Page(rows, totalCount, pageNumber, pageSize);
        }

        private static async Task<PagedResult<DueCustomerRow>> CustomerPage(
            IQueryable<CustomerSale> query, GetDueListReportQuery request, long totalCount,
            int pageNumber, int pageSize, DateTime today, CancellationToken cancellationToken)
        {
            var grouped = query
                .GroupBy(s => new { s.CustomerId, s.Customer.Name, s.Customer.PhoneNumber })
                .Select(g => new CustomerDue
                {
                    CustomerId = g.Key.CustomerId,
                    Name = g.Key.Name,
                    PhoneNumber = g.Key.PhoneNumber,
                    InvoiceCount = g.Count(),
                    TotalAmount = g.Sum(s => s.TotalAmount),
                    PaidAmount = g.Sum(s => s.PaidAmount),
                    ReturnedAmount = g.Sum(s => s.ReturnedAmount),
                    DueAmount = g.Sum(s => s.DueAmount),
                    Oldest = g.Min(s => s.SaleDate),
                    Latest = g.Max(s => s.SaleDate),
                });

            var raw = await SortCustomers(grouped, request)
                .Skip(ReportPaging.SkipCount(pageNumber, pageSize))
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            var rows = raw
                .Select(c => new DueCustomerRow(
                    c.CustomerId, c.Name, c.PhoneNumber, c.InvoiceCount, c.TotalAmount, c.PaidAmount,
                    c.ReturnedAmount, c.DueAmount, c.Oldest, c.Latest, DaysSince(c.Oldest, today)))
                .ToList();

            return ReportPaging.Page(rows, totalCount, pageNumber, pageSize);
        }

        private sealed class CustomerDue
        {
            public int CustomerId { get; init; }
            public string Name { get; init; } = string.Empty;
            public string PhoneNumber { get; init; } = string.Empty;
            public int InvoiceCount { get; init; }
            public decimal TotalAmount { get; init; }
            public decimal PaidAmount { get; init; }
            public decimal ReturnedAmount { get; init; }
            public decimal DueAmount { get; init; }
            public DateTime Oldest { get; init; }
            public DateTime Latest { get; init; }
        }

        private IQueryable<CustomerSale> BuildQuery(GetDueListReportQuery request)
        {
            var query = _dbContext.CustomerSales
                .AsNoTracking()
                .Where(s => s.IsActive != (int)EntityStatus.Deleted
                         && s.Status != SaleStatus.Voided
                         && s.DueAmount > 0m);

            var range = ReportDateRange.From(request.StartDate, request.EndDate);

            if (range.Start is DateTime start)
                query = query.Where(s => s.SaleDate >= start);

            if (range.EndExclusive is DateTime end)
                query = query.Where(s => s.SaleDate < end);

            if (request.CustomerId is int customerId)
                query = query.Where(s => s.CustomerId == customerId);

            if (request.BranchId is int branchId)
                query = query.Where(s => s.BranchId == branchId);

            if (!string.IsNullOrWhiteSpace(request.PaymentStatus))
            {
                query = string.Equals(request.PaymentStatus.Trim(), DuePaymentStatuses.Partial, StringComparison.OrdinalIgnoreCase)
                    ? query.Where(s => s.PaidAmount > 0m)
                    : query.Where(s => s.PaidAmount <= 0m);
            }

            if (!string.IsNullOrWhiteSpace(request.InvoiceNumber))
            {
                var invoiceTerm = $"%{request.InvoiceNumber.Trim()}%";
                query = query.Where(s => EF.Functions.ILike(s.InvoiceNumber, invoiceTerm));
            }

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var term = $"%{request.Search.Trim()}%";
                var phone = CustomerPhoneNumber.Normalize(request.Search);
                var phoneTerm = phone.Length > 0 ? $"%{phone}%" : null;

                query = query.Where(s =>
                    EF.Functions.ILike(s.InvoiceNumber, term) ||
                    EF.Functions.ILike(s.Customer.Name, term) ||
                    (phoneTerm != null && EF.Functions.ILike(s.Customer.PhoneNumber, phoneTerm)));
            }

            return query;
        }

        private static IQueryable<CustomerSale> SortInvoices(IQueryable<CustomerSale> query, GetDueListReportQuery request)
        {
            var descending = request.SortDescending;

            IOrderedQueryable<CustomerSale> ordered = request.SortBy?.Trim().ToLowerInvariant() switch
            {
                "invoice" => descending
                    ? query.OrderByDescending(s => s.InvoiceNumber)
                    : query.OrderBy(s => s.InvoiceNumber),

                "party" => descending
                    ? query.OrderByDescending(s => s.Customer.Name)
                    : query.OrderBy(s => s.Customer.Name),

                "total" => descending
                    ? query.OrderByDescending(s => s.TotalAmount)
                    : query.OrderBy(s => s.TotalAmount),

                "paid" => descending
                    ? query.OrderByDescending(s => s.PaidAmount)
                    : query.OrderBy(s => s.PaidAmount),

                "due" => descending
                    ? query.OrderByDescending(s => s.DueAmount)
                    : query.OrderBy(s => s.DueAmount),

                // The older the invoice the more days it has been outstanding.
                "days" => descending
                    ? query.OrderBy(s => s.SaleDate)
                    : query.OrderByDescending(s => s.SaleDate),

                _ => descending
                    ? query.OrderByDescending(s => s.SaleDate)
                    : query.OrderBy(s => s.SaleDate),
            };

            return descending ? ordered.ThenByDescending(s => s.Id) : ordered.ThenBy(s => s.Id);
        }

        private static IQueryable<CustomerDue> SortCustomers(IQueryable<CustomerDue> query, GetDueListReportQuery request)
        {
            var descending = request.SortDescending;

            IOrderedQueryable<CustomerDue> ordered = request.SortBy?.Trim().ToLowerInvariant() switch
            {
                "party" => descending
                    ? query.OrderByDescending(c => c.Name)
                    : query.OrderBy(c => c.Name),

                "invoices" => descending
                    ? query.OrderByDescending(c => c.InvoiceCount)
                    : query.OrderBy(c => c.InvoiceCount),

                "total" => descending
                    ? query.OrderByDescending(c => c.TotalAmount)
                    : query.OrderBy(c => c.TotalAmount),

                "paid" => descending
                    ? query.OrderByDescending(c => c.PaidAmount)
                    : query.OrderBy(c => c.PaidAmount),

                "date" => descending
                    ? query.OrderByDescending(c => c.Latest)
                    : query.OrderBy(c => c.Latest),

                "days" => descending
                    ? query.OrderBy(c => c.Oldest)
                    : query.OrderByDescending(c => c.Oldest),

                // Who owes the most comes first unless another column is asked for.
                _ => descending
                    ? query.OrderByDescending(c => c.DueAmount)
                    : query.OrderBy(c => c.DueAmount),
            };

            return descending ? ordered.ThenByDescending(c => c.CustomerId) : ordered.ThenBy(c => c.CustomerId);
        }
    }
}
