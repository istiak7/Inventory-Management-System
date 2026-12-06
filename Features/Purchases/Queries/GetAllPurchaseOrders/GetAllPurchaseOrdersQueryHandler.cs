using Inventory_Management_System.Database;
using Inventory_Management_System.Entities.Common;
using Inventory_Management_System.Features.Customers.Shared;
using Inventory_Management_System.Features.Purchases.Shared.Dtos;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using Inventory_Management_System.Shared.Extensions.QueryableFilterExtensions;
using static Inventory_Management_System.Entities.Common.EntityConstant;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Purchases.Queries.GetAllPurchaseOrders
{
    public class GetAllPurchaseOrdersQueryHandler(
        AppDbContext _dbContext,
        ILogger<GetAllPurchaseOrdersQueryHandler> _logger
    ) : IRequestHandler<GetAllPurchaseOrdersQuery, Result>
    {
        public async Task<Result> Handle(GetAllPurchaseOrdersQuery request, CancellationToken cancellationToken)
        {
            try
            {
                var query = _dbContext.SupplierPurchases
                    .AsNoTracking()
                    // A cancelled bill stays on record and in the supplier ledger for audit, but is not
                    // an active purchase, so it never appears in the list (rows, counts or pages).
                    .Where(p => p.IsActive != (int)EntityStatus.Deleted && p.Status != PurchaseStatus.Cancelled);

                // One status, or several separated by commas ("Pending,PartiallyReceived" = the
                // orders still waiting for approval). Each name is parsed on its own: Enum.TryParse
                // would read the whole list as one combined (meaningless) value.
                if (!string.IsNullOrWhiteSpace(request.Status))
                {
                    var statuses = request.Status
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Where(name => !int.TryParse(name, out _))
                        .Select(name => Enum.TryParse<PurchaseStatus>(name, true, out var parsed) ? parsed : (PurchaseStatus?)null)
                        .Where(parsed => parsed.HasValue)
                        .Select(parsed => parsed!.Value)
                        .Distinct()
                        .ToList();
                    if (statuses.Count > 0)
                        query = query.Where(p => statuses.Contains(p.Status));
                }

                if (request.SupplierId is int supplierId)
                    query = query.Where(p => p.SupplierId == supplierId);

                if (request.BranchId is int branchId)
                    query = query.Where(p => p.BranchId == branchId);

                if (!string.IsNullOrWhiteSpace(request.PurchaseType) &&
                    Enum.TryParse<PurchaseType>(request.PurchaseType, true, out var purchaseTypeFilter))
                    query = query.Where(p => p.PurchaseType == purchaseTypeFilter);

                if (!string.IsNullOrWhiteSpace(request.Search))
                {
                    var term = $"%{request.Search.Trim()}%";
                    var phone = CustomerPhoneNumber.Normalize(request.Search);
                    var phoneTerm = phone.Length > 0 ? $"%{phone}%" : null;

                    query = query.Where(p =>
                        EF.Functions.ILike(p.InvoiceNumber, term) ||
                        EF.Functions.ILike(p.Supplier.Name, term) ||
                        (phoneTerm != null && EF.Functions.ILike(p.Supplier.PhoneNumber, phoneTerm)));
                }

                query = query.WhereDateRange(t => t.PurchaseDate, request.StartDate, request.EndDate);

                var paged = await query
                    .OrderByDescending(p => p.Id)
                    .Select(p => new
                    {
                        p.Id,
                        p.SupplierId,
                        SupplierName = p.Supplier.Name,
                        p.BranchId,
                        BranchName = p.Branch.Name,
                        p.InvoiceNumber,
                        p.Remarks,
                        p.PurchaseDate,
                        p.Status,
                        p.PurchaseType,
                        p.TotalAmount,
                        p.PaidAmount,
                        p.DueAmount,
                        p.DiscountAmount,
                        p.ReturnedAmount,
                        ItemsCount = p.SupplierPurchaseDetails.Count,
                        Lines = p.SupplierPurchaseDetails.Select(d => new
                        {
                            d.Id,
                            d.ProductVariantId,
                            Sku = d.ProductVariant.SKU,
                            ProductName = d.ProductVariant.Product.ProductName,
                            d.ProductVariant.IsSerialized,
                            d.OrderedQuantity,
                            d.ReceivedQuantity,
                            d.UnitPrice,
                            d.TotalAmount,
                            d.WarrantyDays,
                            d.Status,
                            PendingSerialNumbers = d.ProductSerials
                                .Where(s => s.Status == SerialStatus.Ordered)
                                .OrderBy(s => s.Id)
                                .Select(s => s.SerialNumber)
                                .ToList()
                        }).ToList()
                    })
                    .ToPagedResultAsync(request.PageNumber, request.PageSize, cancellationToken);

                var items = paged.Items.Select(p => new PurchaseOrderListResponse(
                    p.Id, p.SupplierId, p.SupplierName, p.BranchId, p.BranchName,
                    p.InvoiceNumber, p.Remarks, p.PurchaseDate, p.Status.ToString(), p.PurchaseType?.ToString(),
                    p.TotalAmount, p.PaidAmount, p.DueAmount, p.DiscountAmount, p.ItemsCount,
                    p.Lines.Select(l => new PurchaseOrderLineResponse(
                        l.Id, l.ProductVariantId, l.Sku, l.ProductName, l.IsSerialized, l.OrderedQuantity, l.ReceivedQuantity,
                        l.UnitPrice, l.TotalAmount, l.WarrantyDays, l.Status.ToString(), l.PendingSerialNumbers)).ToList(),
                    p.ReturnedAmount))
                    .ToList();

                var pagedResult = new PagedResult<PurchaseOrderListResponse>
                {
                    Items = items,
                    PageNumber = paged.PageNumber,
                    PageSize = paged.PageSize,
                    TotalCount = paged.TotalCount
                };

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = "Purchase orders retrieved successfully",
                    Data = pagedResult
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving purchase orders");
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Status = "Error",
                    Message = "An error occurred while retrieving purchase orders."
                };
            }
        }
    }
}
