using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Entities.Common;
using Inventory_Management_System.Features.Realtime;
using Inventory_Management_System.Features.Warranty.Shared;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Extensions.LockExtensions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Warranty.Command.ResolveWarrantyClaim
{
    public class ResolveWarrantyClaimHandler(
        AppDbContext _dbContext,
        IMediator _mediator,
        ILogger<ResolveWarrantyClaimHandler> _logger
    ) : IRequestHandler<ResolveWarrantyClaimCommand, Result>
    {
        public async Task<Result> Handle(
            ResolveWarrantyClaimCommand request,
            CancellationToken cancellationToken)
        {
            var resolution = Enum.Parse<WarrantyResolutionType>(request.Resolution, true);

            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                // Lock the claim: a double click cannot resolve it twice, and it cannot be
                // rejected or delivered while it is being resolved.
                await _dbContext.LockRowAsync<WarrantyClaim>(request.WarrantyClaimId, cancellationToken);

                var claim = await _dbContext.WarrantyClaims
                    .Include(c => c.ProductSerial)
                    .FirstOrDefaultAsync(
                    c => c.Id == request.WarrantyClaimId,
                    cancellationToken);

                if (claim == null)
                    return new Result
                    {
                        IsSuccess = false,
                        StatusCode = 404,
                        Status = "Error",
                        Message = "Warranty claim not found."
                    };

                if (!claim.IsOpen)
                    return new Result
                    {
                        IsSuccess = false,
                        StatusCode = 400,
                        Status = "Error",
                        Message = $"Claim {claim.ClaimNumber} is already {claim.Status} and cannot be resolved again."
                    };

                var now = DateTime.UtcNow;
                ProductSerial? replacement = null;

                if (resolution == WarrantyResolutionType.Replaced)
                {
                    var replacementSerialNumber = request.ReplacementSerialNumber!.Trim();
                    var original = claim.ProductSerial;

                    // Lock the stock row first, so the replacement unit cannot be sold at the
                    // counter (or given to another claim) while this claim takes it.
                    await _dbContext.LockStocksAsync(
                        [claim.BranchId], [original.ProductVariantId], cancellationToken);

                    replacement = await _dbContext.ProductSerials
                        .Include(s => s.ProductVariant).ThenInclude(v => v.Product)
                        .FirstOrDefaultAsync(s =>
                            s.SerialNumber == replacementSerialNumber &&
                            s.ProductVariantId == original.ProductVariantId &&
                            s.BranchId == claim.BranchId &&
                            s.Status == SerialStatus.InStock, cancellationToken);

                    if (replacement == null)
                        return new Result
                        {
                            IsSuccess = false,
                            StatusCode = 409,
                            Status = "Error",
                            Message = $"Serial '{replacementSerialNumber}' is not an available in-stock unit of the same product at this branch. Pick another unit."
                        };

                    var branch = await _dbContext.Branches.FirstAsync(
                        b => b.Id == claim.BranchId,
                        cancellationToken);

                    var stock = await _dbContext.Stocks
                        .FirstOrDefaultAsync(
                        s => s.BranchId == claim.BranchId && s.ProductVariantId == original.ProductVariantId,
                        cancellationToken);

                    if (stock == null || stock.CurrentStock < 1)
                        return new Result
                        {
                            IsSuccess = false,
                            StatusCode = 409,
                            Status = "Error",
                            Message = $"No stock on hand for '{replacement.ProductVariant.Product.ProductName}' at this branch, so no unit can be issued as a replacement."
                        };

                    var newBalance = stock.CurrentStock - 1;
                    stock.CurrentStock = newBalance;

                    await _dbContext.InventoryTransactions.AddAsync(new InventoryTransaction
                    {
                        BranchId = claim.BranchId,
                        ProductVariantId = original.ProductVariantId,
                        SupplierPurchaseDetailsId = replacement.SupplierPurchaseDetailsId,
                        TransactionType = InventoryTxnType.ReturnOut,
                        QuantityIn = 0,
                        QuantityOut = 1,
                        BalanceAfter = newBalance,
                        TransactionDate = now,
                        Branch = branch,
                        ProductVariant = replacement.ProductVariant,
                    }, cancellationToken);

                    replacement.Status = SerialStatus.Sold;
                    replacement.SoldDate = original.SoldDate ?? now;

                    original.Status = SerialStatus.RmaReturned;

                    claim.ReplacementSerialId = replacement.Id;
                }

                claim.Status = WarrantyClaimStatus.Resolved;
                claim.Resolution = resolution;
                claim.ResolvedAt = now;
                if (!string.IsNullOrWhiteSpace(request.Notes))
                    claim.ResolutionNotes = request.Notes.Trim();

                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                await _mediator.Publish(new WarrantyChanged(claim.BranchId, claim.Id, claim.Status.ToString()), cancellationToken);

                var row = await _dbContext.WarrantyClaims
                    .AsNoTracking()
                    .Where(c => c.Id == claim.Id)
                    .ProjectToRow()
                    .FirstAsync(cancellationToken);

                var message = resolution == WarrantyResolutionType.Replaced
                    ? $"Claim {claim.ClaimNumber} resolved — unit replaced with serial {replacement!.SerialNumber}."
                    : $"Claim {claim.ClaimNumber} resolved — unit repaired.";

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = message,
                    Data = row.ToResponse()
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(cancellationToken);
                _logger.LogError(
                    ex,
                    "Error resolving warranty claim {ClaimId} as {Resolution}",
                    request.WarrantyClaimId,
                    request.Resolution);

                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Status = "Error",
                    Message = "An error occurred while resolving the warranty claim."
                };
            }
        }
    }
}
