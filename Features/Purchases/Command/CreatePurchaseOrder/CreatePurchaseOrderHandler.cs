using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Entities.Common;
using Inventory_Management_System.Features.Purchases.Shared;
using Inventory_Management_System.Features.Purchases.Shared.Dtos;
using Inventory_Management_System.Features.Realtime;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory_Management_System.Features.Purchases.Command.CreatePurchaseOrder
{
    public class CreatePurchaseOrderHandler(
        AppDbContext _dbContext,
        IMediator _mediator,
        ILogger<CreatePurchaseOrderHandler> _logger
    ) : IRequestHandler<CreatePurchaseOrderCommand, Result>
    {
        public async Task<Result> Handle(CreatePurchaseOrderCommand request, CancellationToken cancellationToken)
        {
            if (request.Items.Count == 0)
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 400,
                    Status = "Error",
                    Message = "At least one purchase item is required."
                };

            var supplier = await _dbContext.Suppliers.FirstOrDefaultAsync(s => s.Id == request.SupplierId, cancellationToken);
            if (supplier == null)
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 404,
                    Status = "Error",
                    Message = "Supplier not found."
                };

            var branch = await _dbContext.Branches.FirstOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken);
            if (branch == null)
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 404,
                    Status = "Error",
                    Message = "Branch not found."
                };

            if (!string.IsNullOrWhiteSpace(request.InvoiceNumber))
            {
                // Numbers are unique across all branches (and deleted orders keep theirs).
                var taken = await _dbContext.SupplierPurchases
                    .IgnoreQueryFilters()
                    .AnyAsync(p => p.InvoiceNumber == request.InvoiceNumber, cancellationToken);
                if (taken)
                    return new Result
                    {
                        IsSuccess = false,
                        StatusCode = 400,
                        Status = "Error",
                        Message = $"Invoice number '{request.InvoiceNumber}' already exists."
                    };
            }

            var variantIds = request.Items.Select(i => i.ProductVariantId).Distinct().ToList();
            var variants = await _dbContext.ProductVariants
                .Include(v => v.Product)
                .Where(v => variantIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, cancellationToken);

            var serialError = await PurchaseSerials.ValidateAsync(_dbContext, request.Items, variants, null, cancellationToken);
            if (serialError != null)
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 400,
                    Status = "Error",
                    Message = serialError
                };

            // A transaction so the number lock in DocumentNumbers holds until the order is saved.
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var purchaseDate = request.PurchaseDate ?? DateTime.UtcNow;

                var invoiceNumber = string.IsNullOrWhiteSpace(request.InvoiceNumber)
                    ? await GenerateInvoiceNumberAsync(purchaseDate, cancellationToken)
                    : request.InvoiceNumber.Trim();

                var purchase = new SupplierPurchase
                {
                    SupplierId = request.SupplierId,
                    BranchId = request.BranchId,
                    PurchaseDate = purchaseDate,
                    InvoiceNumber = invoiceNumber,
                    Status = PurchaseStatus.Pending,
                    Remarks = request.Remarks,
                    Supplier = supplier,
                    Branch = branch,
                };

                decimal totalAmount = 0;
                var serialsByLine = new List<(SupplierPurchaseDetails Detail, List<string> Serials)>();
                foreach (var item in request.Items)
                {
                    var variant = variants.GetValueOrDefault(item.ProductVariantId);
                    if (variant == null)
                        return new Result
                        {
                            IsSuccess = false,
                            StatusCode = 404,
                            Status = "Error",
                            Message = $"Product variant with id {item.ProductVariantId} not found."
                        };

                    var lineTotal = item.Quantity * item.UnitPrice;
                    totalAmount += lineTotal;

                    var detail = new SupplierPurchaseDetails
                    {
                        ProductVariantId = item.ProductVariantId,
                        OrderedQuantity = item.Quantity,
                        ReceivedQuantity = null,
                        UnitPrice = item.UnitPrice,
                        TotalAmount = lineTotal,
                        WarrantyDays = item.WarrantyDays,
                        Status = LineStatus.Pending,
                        SupplierPurchase = purchase,
                        ProductVariant = variant,
                    };
                    purchase.SupplierPurchaseDetails.Add(detail);
                    if (variant.IsSerialized)
                        serialsByLine.Add((detail, PurchaseSerials.Clean(item.SerialNumbers)));
                }

                if (request.DiscountAmount > totalAmount)
                    return new Result
                    {
                        IsSuccess = false,
                        StatusCode = 400,
                        Status = "Error",
                        Message = $"DiscountAmount {request.DiscountAmount} exceeds the subtotal {totalAmount}."
                    };

                // TotalAmount is the net payable, so the supplier ledger, dues and reports all
                // see the discounted figure.
                var netAmount = totalAmount - request.DiscountAmount;
                purchase.DiscountAmount = request.DiscountAmount;
                purchase.TotalAmount = netAmount;
                purchase.PaidAmount = 0;
                purchase.DueAmount = netAmount;

                await _dbContext.SupplierPurchases.AddAsync(purchase, cancellationToken);
                foreach (var (detail, serials) in serialsByLine)
                    await PurchaseSerials.ReserveAsync(_dbContext, purchase, detail, serials, cancellationToken);
                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                await _mediator.Publish(new PurchaseChanged(purchase.BranchId, purchase.Id, purchase.Status.ToString()), cancellationToken);

                var response = new PurchaseOrderResponse(
                    purchase.Id,
                    purchase.SupplierId,
                    purchase.BranchId,
                    purchase.PurchaseDate,
                    purchase.InvoiceNumber,
                    purchase.Remarks,
                    purchase.Status.ToString(),
                    purchase.PurchaseType?.ToString(),
                    purchase.TotalAmount,
                    purchase.DueAmount);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 201,
                    Status = "Success",
                    Message = "Purchase order created successfully",
                    Data = response
                };
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                var constraint = (ex.InnerException as PostgresException)?.ConstraintName;
                _logger.LogWarning(ex, "Purchase order creation lost a uniqueness race on {Constraint}", constraint);

                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 409,
                    Status = "Error",
                    Message = constraint != null && constraint.Contains("SerialNumber")
                        ? "One of these serial numbers was saved by another user a moment ago. Check the serial numbers and try again."
                        : "That invoice number was taken by another purchase order a moment ago. Leave it blank to have one generated."
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating purchase order");
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Status = "Error",
                    Message = "An error occurred while creating the purchase order."
                };
            }
        }

        private static bool IsUniqueViolation(DbUpdateException ex) =>
            ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

        private Task<string> GenerateInvoiceNumberAsync(DateTime purchaseDate, CancellationToken cancellationToken) =>
            DocumentNumbers.NextAsync(
                _dbContext,
                _dbContext.SupplierPurchases.IgnoreQueryFilters().Select(p => p.InvoiceNumber),
                $"PO-{BusinessClock.ToLocal(purchaseDate).Year}-",
                cancellationToken);
    }
}
