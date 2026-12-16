using Inventory_Management_System.Entities;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities.Common;
using Inventory_Management_System.Features.Pos.Shared;
using Inventory_Management_System.Features.Realtime;
using Inventory_Management_System.Features.Sales.Command.CreateSale;
using Inventory_Management_System.Features.Sales.Shared.Dtos;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Pos.Command.CreatePosSale
{
    // POS checkout.
    //
    // This handler checks the POS rules (POS Settings and the cashier's permissions), works out
    // the prices, discount, tax and how the sale is settled, and then hands the sale to the normal
    // sale workflow (CreateSaleCommand). That one handler does everything that touches stock and
    // money, in one database transaction: it locks the stock rows, checks the quantities, writes
    // the invoice and its lines, the stock movements, the payment, the customer ledger and the
    // cross-ledger settlement. If any step fails, nothing is saved. So a POS sale and a sale made
    // on the Sales page are the same thing in the database, and there is one place to change.
    public class CreatePosSaleHandler(
        AppDbContext _db,
        IMediator _mediator,
        ICurrentUser _currentUser,
        MenuActionAccess _access,
        ILogger<CreatePosSaleHandler> _logger
    ) : IRequestHandler<CreatePosSaleCommand, Result>
    {
        public async Task<Result> Handle(CreatePosSaleCommand request, CancellationToken cancellationToken)
        {
            try
            {
                var idempotencyKey = request.IdempotencyKey.Trim();

                // A repeat of a checkout that already went through: answer with that sale.
                // (Two requests arriving together are sorted out inside CreateSaleHandler.)
                var savedSaleId = await _db.AllBranches<CustomerSale>().AsNoTracking()
                    .Where(s => s.IdempotencyKey == idempotencyKey)
                    .Select(s => (int?)s.Id)
                    .FirstOrDefaultAsync(cancellationToken);
                if (savedSaleId is int savedId)
                    return await ReceiptResultAsync(savedId, request.AmountReceived, isDuplicate: true, null, cancellationToken);

                var settings = await PosSettingsReader.LoadAsync(_db, cancellationToken);

                if (!settings.IsEnabled)
                    return Error(403, "POS is turned off. An administrator can turn it on in POS Settings.");

                if (!settings.PaymentMethods.Contains(request.PaymentMethod))
                    return Error(400, $"Payment method '{request.PaymentMethod}' is not allowed in POS. Allowed: {string.Join(", ", settings.PaymentMethods)}.");

                #region Customer

                var useDefaultCustomer = request.CustomerId is not > 0 && request.Customer == null;
                var customerId = useDefaultCustomer ? settings.DefaultCustomerId : request.CustomerId;
                if (useDefaultCustomer && customerId == null)
                    return Error(400, "Select a customer. No default (walk-in) customer is set in POS Settings.");

                #endregion

                #region Lines, prices and discount

                var variantIds = request.Items.Select(i => i.ProductVariantId).Distinct().ToList();
                var variants = await _db.ProductVariants.AsNoTracking().Sellable()
                    .Where(v => variantIds.Contains(v.Id))
                    .Select(v => new { v.Id, v.SKU, v.SellingPrice, v.IsSerialized, v.Product.ProductName })
                    .ToDictionaryAsync(v => v.Id, cancellationToken);

                var saleItems = new List<SaleItemRequest>();
                var usedSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                decimal listTotal = 0, subTotal = 0, lineDiscount = 0;
                var priceChanged = false;

                foreach (var item in request.Items)
                {
                    if (!variants.TryGetValue(item.ProductVariantId, out var variant))
                        return Error(404, "A product in the cart is no longer available. Remove it and try again.");

                    var listPrice = Money(variant.SellingPrice);
                    var unitPrice = Money(item.UnitPrice ?? listPrice);
                    if (unitPrice != listPrice) priceChanged = true;

                    listTotal += listPrice * item.Quantity;
                    subTotal += unitPrice * item.Quantity;
                    lineDiscount += Math.Max(0m, listPrice - unitPrice) * item.Quantity;

                    if (!variant.IsSerialized)
                    {
                        saleItems.Add(new SaleItemRequest
                        {
                            ProductVariantId = variant.Id,
                            Quantity = item.Quantity,
                            UnitPrice = unitPrice,
                        });
                        continue;
                    }

                    // A serialized product is sold one unit per line, each with its own serial.
                    var serials = item.SerialNumbers.Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                    if (serials.Count > item.Quantity)
                        return Error(400, $"'{variant.ProductName}' has more serial numbers than its quantity.");
                    if (serials.Any(s => !usedSerials.Add(s)))
                        return Error(400, $"A serial number is on the cart twice for '{variant.ProductName}'.");
                    if (settings.EnableSerialSelection && serials.Count != item.Quantity)
                        return Error(400, $"Scan or pick {item.Quantity} serial number(s) for '{variant.ProductName}' (SKU {variant.SKU}).");

                    for (var unit = 0; unit < item.Quantity; unit++)
                    {
                        saleItems.Add(new SaleItemRequest
                        {
                            ProductVariantId = variant.Id,
                            Quantity = 1,
                            UnitPrice = unitPrice,
                            // Missing ones are picked by the sale workflow (oldest in stock first),
                            // which is only allowed while serial selection is turned off.
                            SerialNumber = unit < serials.Count ? serials[unit] : null,
                        });
                    }
                }

                if (request.DiscountAmount > subTotal)
                    return Error(400, $"Discount {request.DiscountAmount:0.00} is more than the subtotal {subTotal:0.00}.");

                // A changed price and an invoice discount are both "giving a discount": the setting
                // must allow it, the cashier's role must have the Discount action, and the total
                // given away must stay inside the limit.
                if (priceChanged || request.DiscountAmount > 0)
                {
                    if (!settings.AllowDiscount)
                        return Error(403, "Discounts and price changes are turned off in POS Settings.");

                    var mayDiscount = _currentUser.IsAdmin || await _access.RoleHasActionAsync(
                        _currentUser.RoleId, PosPage.Route, PosPage.DiscountAction, cancellationToken);
                    if (!mayDiscount)
                        return Error(403, "You do not have permission to give a discount or change a price.");

                    var givenDiscount = lineDiscount + request.DiscountAmount;
                    var maxDiscount = Money(listTotal * settings.MaxDiscountPercent / 100m);
                    if (givenDiscount > maxDiscount)
                        return Error(400, $"Total discount {givenDiscount:0.00} is more than the allowed {settings.MaxDiscountPercent:0.##}% ({maxDiscount:0.00}).");
                }

                #endregion

                #region Tax, total and settlement

                var taxAmount = Money((subTotal - request.DiscountAmount) * settings.DefaultTaxPercent / 100m);
                var totalAmount = subTotal - request.DiscountAmount + taxAmount;

                if (request.ExpectedTotal is decimal expected && expected != totalAmount)
                    return new Result
                    {
                        IsSuccess = false,
                        StatusCode = 409,
                        Status = "Error",
                        Message = $"A price or the tax has changed. The total is now {totalAmount:0.00}. Check the cart and try again.",
                        Data = new { TotalAmount = totalAmount }
                    };

                // Only cash can be handed over in excess (and given back as change).
                if (request.PaymentMethod != PaymentMethods.Cash && request.AmountReceived > totalAmount)
                    return Error(400, $"The amount for {request.PaymentMethod} cannot be more than the total {totalAmount:0.00}.");

                // Paid in full = a Cash sale. Anything less = a credit (Debit) sale with the money
                // taken now as its first payment, the same rule the Sales page follows.
                var paidInFull = request.AmountReceived >= totalAmount;
                if (!paidInFull)
                {
                    if (!settings.AllowCreditSale)
                        return Error(400, $"This sale must be paid in full ({totalAmount:0.00}). Credit sales are turned off in POS Settings.");
                    if (useDefaultCustomer || customerId == settings.DefaultCustomerId)
                        return Error(400, "A sale to the walk-in customer must be paid in full. Pick the customer's own account for a credit sale.");
                }

                #endregion

                var saleDate = DateTime.UtcNow;
                var command = new CreateSaleCommand
                {
                    CustomerId = request.Customer == null ? customerId : null,
                    Customer = request.Customer == null ? null : new SaleCustomerRequest
                    {
                        Name = request.Customer.Name.Trim(),
                        PhoneNumber = request.Customer.PhoneNumber,
                        IsCreditParty = request.Customer.IsCreditParty,
                    },
                    BranchId = request.BranchId,
                    SaleDate = saleDate,
                    Remarks = request.Remarks,
                    Items = saleItems,
                    DiscountAmount = request.DiscountAmount,
                    TaxAmount = taxAmount,
                    PaymentType = (paidInFull ? SaleType.Cash : SaleType.Debit).ToString(),
                    Payment = new SalePaymentRequest
                    {
                        // A Cash sale is settled in full by the workflow itself.
                        Amount = paidInFull || request.AmountReceived <= 0 ? null : request.AmountReceived,
                        PaymentMethod = request.PaymentMethod,
                    },
                    Source = SaleSource.Pos,
                    IdempotencyKey = idempotencyKey,
                    InvoicePrefix = PosSettingsReader.InvoicePrefixFor(settings, saleDate),
                    InvoiceNumberDigits = settings.InvoiceNumberDigits,
                    AutoAssignSerials = !settings.EnableSerialSelection,
                    PosHeldSaleId = request.HeldSaleId,
                };

                var saleResult = await _mediator.Send(command, cancellationToken);
                if (!saleResult.IsSuccess || saleResult.Data is not SaleResponse saved)
                    return saleResult;

                await _mediator.Publish(new SaleChanged(saved.BranchId, saved.Id, saved.Status), cancellationToken);
                await _mediator.Publish(new StockChanged(saved.BranchId, null), cancellationToken);

                // 200 from the workflow = the key had already been used by a request that arrived
                // at the same moment; 201 = this request made the sale.
                return await ReceiptResultAsync(
                    saved.Id, request.AmountReceived, isDuplicate: saleResult.StatusCode == 200, saleResult.Message, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException and not FluentValidation.ValidationException)
            {
                _logger.LogError(ex, "Error completing POS sale at branch {BranchId}", request.BranchId);
                return Error(500, "An error occurred while completing the sale. Nothing was saved.");
            }
        }

        private async Task<Result> ReceiptResultAsync(
            int saleId, decimal amountReceived, bool isDuplicate, string? message, CancellationToken cancellationToken)
        {
            var receipt = await PosReceipts.BuildAsync(_db, saleId, amountReceived, isDuplicate, cancellationToken);
            if (receipt == null)
                return Error(409, "This sale was already saved, but it cannot be shown here. Check the Sales page.");

            return new Result
            {
                IsSuccess = true,
                StatusCode = isDuplicate ? 200 : 201,
                Status = "Success",
                Message = isDuplicate ? "This sale was already saved." : message ?? "Sale completed",
                Data = receipt
            };
        }

        private static decimal Money(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }
}
