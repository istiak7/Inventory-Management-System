using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Entities.Common;
using Inventory_Management_System.Features.Customers.Shared;
using Inventory_Management_System.Features.Parties.Shared;
using Inventory_Management_System.Features.Sales.Shared;
using Inventory_Management_System.Features.Sales.Shared.Dtos;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Extensions.LedgerExtensions;
using Inventory_Management_System.Shared.Extensions.LockExtensions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory_Management_System.Features.Sales.Command.CreateSale
{
    public class CreateSaleHandler(
        AppDbContext _dbContext,
        ILogger<CreateSaleHandler> _logger
    ) : IRequestHandler<CreateSaleCommand, Result>
    {
        public async Task<Result> Handle(CreateSaleCommand request, CancellationToken cancellationToken)
        {
            #region Basic validation

            if (request.Items.Count == 0)
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 400,
                    Status = "Error",
                    Message = "At least one item is required to create a sale."
                };

            if (!SalePaymentTypes.TryParse(request.PaymentType, out var paymentType))
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 400,
                    Status = "Error",
                    Message = $"Payment type must be one of: {SalePaymentTypes.Allowed}."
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
                // Invoice numbers are unique across all branches, so check them all.
                var taken = await _dbContext.CustomerSales
                    .IgnoreQueryFilters()
                    .AnyAsync(s => s.InvoiceNumber == request.InvoiceNumber, cancellationToken);
                if (taken)
                    return new Result
                    {
                        IsSuccess = false,
                        StatusCode = 400,
                        Status = "Error",
                        Message = $"Invoice number '{request.InvoiceNumber}' already exists."
                    };
            }

            #endregion

            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                // The same checkout sent twice (double click, retry after a lost reply): requests
                // with one key take turns here, and the second one finds the first one's sale and
                // gets it back instead of selling again.
                var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();
                if (idempotencyKey != null)
                {
                    var lockName = "sale-key:" + idempotencyKey;
                    await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                        $"SELECT pg_advisory_xact_lock(hashtext({lockName}))", cancellationToken);

                    var savedSaleId = await _dbContext.CustomerSales.IgnoreQueryFilters()
                        .Where(s => s.IdempotencyKey == idempotencyKey)
                        .Select(s => (int?)s.Id)
                        .FirstOrDefaultAsync(cancellationToken);
                    if (savedSaleId is int savedId)
                        return new Result
                        {
                            IsSuccess = true,
                            StatusCode = 200,
                            Status = "Success",
                            Message = "This sale was already saved.",
                            Data = await LoadResponseAsync(savedId, cancellationToken)
                        };
                }

                // Converting a quotation: lock it first (document before stock, see RowLockExtensions)
                // so a repeated or double-clicked conversion waits here, then sees it is already
                // converted and stops before any stock or money moves.
                Quotation? quotation = null;
                if (request.QuotationId is int quotationId)
                {
                    await _dbContext.LockRowAsync<Quotation>(quotationId, cancellationToken);
                    quotation = await _dbContext.Quotations
                        .FirstOrDefaultAsync(q => q.Id == quotationId, cancellationToken);

                    var quotationError = await CheckQuotationAsync(quotation, request, cancellationToken);
                    if (quotationError != null)
                        return quotationError;
                }

                // Completing a held POS sale: lock it (document before stock) and remove it with the
                // sale, so two cashiers who both resumed it cannot both sell it.
                if (request.PosHeldSaleId is int heldSaleId)
                {
                    await _dbContext.LockRowAsync<PosHeldSale>(heldSaleId, cancellationToken);
                    var heldSale = await _dbContext.PosHeldSales
                        .FirstOrDefaultAsync(h => h.Id == heldSaleId && h.BranchId == request.BranchId, cancellationToken);
                    if (heldSale == null)
                        return new Result { IsSuccess = false, StatusCode = 409, Status = "Error", Message = "This held sale was already completed or discarded by someone else." };

                    _dbContext.PosHeldSales.Remove(heldSale);
                }

                // Two tills selling the same item now wait for each other here, so the
                // stock check below always sees the latest quantity and cannot oversell.
                await _dbContext.LockStocksAsync(
                    [request.BranchId],
                    request.Items.Select(i => i.ProductVariantId),
                    cancellationToken);

                var resolved = await ResolveCustomerAsync(request, cancellationToken);
                if (resolved.Error != null)
                    return resolved.Error;
                var customer = resolved.Customer!;

                // "Credit Customer / Supplier" ticked for a new customer: this party also sells to
                // us, so it gets a linked supplier row (same phone number) for cross-ledger settlement.
                if (request.Customer?.IsCreditParty == true && customer.SupplierId == null)
                {
                    var (_, linkError) = await new PartyLink(_dbContext).EnsureSupplierForCustomerAsync(customer, cancellationToken);
                    if (linkError != null)
                        return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = linkError };
                }

                var saleDate = request.SaleDate ?? DateTime.UtcNow;

                var invoiceNumber = string.IsNullOrWhiteSpace(request.InvoiceNumber)
                    ? await GenerateInvoiceNumberAsync(saleDate, request, cancellationToken)
                    : request.InvoiceNumber.Trim();

                var sale = new CustomerSale
                {
                    CustomerId = customer.Id,
                    BranchId = request.BranchId,
                    SaleDate = saleDate,
                    InvoiceNumber = invoiceNumber,
                    Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
                    Status = SaleStatus.Completed,
                    Source = request.Source,
                    IdempotencyKey = idempotencyKey,
                    Customer = customer,
                    Branch = branch,
                };

                var costResolver = new ProductCostResolver(_dbContext);
                var variantCache = new Dictionary<int, ProductVariant>();
                var stockCache = new Dictionary<int, Stock>();
                var itemResponses = new List<SaleItemResponse>();
                var claimedSerialIds = new HashSet<int>();

                decimal subTotal = 0;
                foreach (var item in request.Items)
                {
                    if (!variantCache.TryGetValue(item.ProductVariantId, out var variant))
                    {
                        var loaded = await _dbContext.ProductVariants
                            .Include(v => v.Product)
                            .FirstOrDefaultAsync(v => v.Id == item.ProductVariantId, cancellationToken);
                        if (loaded == null)
                            return new Result { IsSuccess = false, StatusCode = 404, Status = "Error", Message = $"Product variant with id {item.ProductVariantId} not found." };

                        variant = loaded;
                        variantCache[item.ProductVariantId] = variant;
                    }

                    if (!stockCache.TryGetValue(variant.Id, out var stock))
                    {
                        var loaded = await _dbContext.Stocks
                            .FirstOrDefaultAsync(s => s.BranchId == request.BranchId && s.ProductVariantId == variant.Id, cancellationToken);
                        if (loaded == null)
                            return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"Insufficient stock for '{variant.Product.ProductName}' (SKU {variant.SKU}): none on hand at this branch." };

                        stock = loaded;
                        stockCache[variant.Id] = stock;
                    }

                    if (stock.CurrentStock < item.Quantity)
                        return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"Insufficient stock for '{variant.Product.ProductName}' (SKU {variant.SKU}): {stock.CurrentStock} on hand, {item.Quantity} requested." };

                    ProductSerial? serial = null;
                    if (variant.IsSerialized)
                    {
                        if (item.Quantity != 1)
                            return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"'{variant.Product.ProductName}' is serialized: each line sells exactly 1 unit. Add another line for additional units." };

                        var serialNumber = item.SerialNumber?.Trim();
                        if (string.IsNullOrEmpty(serialNumber))
                        {
                            if (!request.AutoAssignSerials)
                                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"A serial number is required for '{variant.Product.ProductName}' (SKU {variant.SKU})." };

                            // No serial picked: sell the unit that has been in stock the longest.
                            // The stock lock above also protects this variant's serials.
                            serial = await _dbContext.ProductSerials
                                .Where(s => s.ProductVariantId == variant.Id
                                         && s.BranchId == request.BranchId
                                         && s.Status == SerialStatus.InStock
                                         && !claimedSerialIds.Contains(s.Id))
                                .OrderBy(s => s.ReceivedDate).ThenBy(s => s.Id)
                                .FirstOrDefaultAsync(cancellationToken);

                            if (serial == null)
                                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"No serial number is in stock for '{variant.Product.ProductName}' (SKU {variant.SKU}) at this branch." };

                            claimedSerialIds.Add(serial.Id);
                        }
                        else
                        {
                            serial = await _dbContext.ProductSerials.FirstOrDefaultAsync(s =>
                                s.SerialNumber == serialNumber &&
                                s.ProductVariantId == variant.Id &&
                                s.BranchId == request.BranchId &&
                                s.Status == SerialStatus.InStock, cancellationToken);

                            if (serial == null || !claimedSerialIds.Add(serial.Id))
                                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"Serial number '{serialNumber}' is not available in stock for '{variant.Product.ProductName}' at this branch." };
                        }
                    }

                    var unitPrice = decimal.Round(item.UnitPrice ?? variant.SellingPrice, 2, MidpointRounding.AwayFromZero);

                    var warrantyDays = serial?.WarrantyDays ?? item.WarrantyDays;

                    // Discounts are taken once, on the invoice (DiscountAmount), never per line.
                    var lineTotal = unitPrice * item.Quantity;
                    subTotal += lineTotal;

                    // Snapshot what this unit cost us, so gross profit for this sale is fixed
                    // now and is not rewritten by later purchases at a different price.
                    var unitCost = serial != null
                        ? await costResolver.GetSerialCostAsync(serial.SupplierPurchaseDetailsId, cancellationToken)
                        : await costResolver.GetAverageCostAsync(variant.Id, cancellationToken);

                    var newBalance = stock.CurrentStock - item.Quantity;
                    stock.CurrentStock = newBalance;

                    await _dbContext.InventoryTransactions.AddAsync(new InventoryTransaction
                    {
                        BranchId = request.BranchId,
                        ProductVariantId = variant.Id,
                        SupplierPurchaseDetailsId = serial?.SupplierPurchaseDetailsId,
                        TransactionType = InventoryTxnType.SaleOut,
                        QuantityIn = 0,
                        QuantityOut = item.Quantity,
                        BalanceAfter = newBalance,
                        TransactionDate = saleDate,
                        Branch = branch,
                        ProductVariant = variant,
                    }, cancellationToken);

                    if (serial != null)
                    {
                        serial.Status = SerialStatus.Sold;
                        serial.SoldDate = saleDate;
                    }

                    sale.SaleDetails.Add(new SaleDetails
                    {
                        ProductVariantId = variant.Id,
                        Quantity = item.Quantity,
                        UnitPrice = unitPrice,
                        UnitCost = unitCost,
                        TotalAmount = lineTotal,
                        WarrantyDays = warrantyDays,
                        ProductSerialId = serial?.Id,
                        Status = SaleLineStatus.Completed,
                        CustomerSale = sale,
                        ProductVariant = variant,
                        ProductSerial = serial,
                    });

                    itemResponses.Add(new SaleItemResponse(
                        variant.Id, variant.Product.ProductName, item.Quantity, unitPrice, lineTotal, warrantyDays, serial?.SerialNumber));
                }

                if (request.DiscountAmount > subTotal)
                    return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"DiscountAmount {request.DiscountAmount} exceeds the subtotal {subTotal}." };

                var totalAmount = subTotal - request.DiscountAmount + request.TaxAmount;

                // Cash clears the whole sale at the counter. Debit collects only the partial
                // payment the seller took, if any, and leaves the rest on the customer account
                // to be collected later through create-customer-payment.
                decimal paidAmount;
                if (paymentType == SaleType.Cash)
                {
                    if (request.Payment?.Amount.HasValue == true)
                        return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = "A Cash sale is settled in full, so a payment amount cannot be sent with it." };

                    paidAmount = totalAmount;
                }
                else
                {
                    paidAmount = request.Payment?.Amount ?? 0m;

                    if (paidAmount > totalAmount)
                        return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"Partial payment {paidAmount} exceeds the sale total {totalAmount}." };
                }

                sale.SubTotal = subTotal;
                sale.DiscountAmount = request.DiscountAmount;
                sale.TaxAmount = request.TaxAmount;
                sale.TotalAmount = totalAmount;
                sale.PaidAmount = 0;
                sale.DueAmount = totalAmount;
                sale.SaleType = paymentType;

                await _dbContext.CustomerSales.AddAsync(sale, cancellationToken);

                // Lock the customer so a payment saved at the same moment cannot read the
                // same running balance and write a wrong BalanceAfter.
                await _dbContext.LockRowAsync<Customer>(customer.Id, cancellationToken);
                var runningBalance = await _dbContext.CustomerTransactions
                    .Where(t => t.CustomerId == sale.CustomerId)
                    .GetLatestBalanceAsync(cancellationToken);
                runningBalance += totalAmount;

                var customerTransaction = CustomerTransaction.ForSale(sale, customer, runningBalance);
                await _dbContext.CustomerTransactions.AddAsync(customerTransaction, cancellationToken);

                CustomerPayment? payment = null;
                if (paidAmount > 0)
                {
                    sale.ApplyPayment(paidAmount);

                    payment = new CustomerPayment
                    {
                        CustomerId = sale.CustomerId,
                        BranchId = sale.BranchId,
                        Amount = paidAmount,
                        // Money taken at the counter is dated with the sale, so a backdated sale's
                        // cash does not show up as today's receipt.
                        PaymentDate = request.Payment?.PaymentDate ?? saleDate,
                        // Cash unless the caller said how the money was paid (bKash, Bank...).
                        PaymentMethod = string.IsNullOrWhiteSpace(request.Payment?.PaymentMethod)
                            ? PaymentMethods.Cash
                            : request.Payment.PaymentMethod.Trim(),
                        Customer = customer,
                        Branch = branch,
                    };
                    await _dbContext.CustomerPayments.AddAsync(payment, cancellationToken);

                    await _dbContext.SaleCustomerPayments.AddAsync(new SaleCustomerPayment
                    {
                        Amount = paidAmount,
                        AllocationDate = payment.PaymentDate,
                        CustomerSale = sale,
                        CustomerPayment = payment,
                    }, cancellationToken);

                    runningBalance -= paidAmount;
                    customerTransaction = CustomerTransaction.ForPayment(payment, customer, runningBalance, sale);
                    await _dbContext.CustomerTransactions.AddAsync(customerTransaction, cancellationToken);
                }

                // A credit sale to a party that is also our supplier: what we owe them pays
                // this sale first (FIFO against our open bills to them).
                var settlement = await new CrossLedgerSettlement(_dbContext).SettleSaleAsync(sale, customer, cancellationToken);

                if (quotation != null)
                {
                    // Linked through the navigation, so EF fills ConvertedSaleId with the new sale's id.
                    quotation.ConvertedSale = sale;
                    quotation.ConvertedAt = DateTime.UtcNow;
                    quotation.Status = QuotationStatus.Converted;
                }

                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                var response = new SaleResponse(
                    sale.Id, sale.CustomerId, sale.BranchId, sale.SaleDate, sale.InvoiceNumber,
                    sale.Remarks, sale.Status.ToString(), sale.SaleType.ToString(),
                    sale.SubTotal, sale.DiscountAmount, sale.TaxAmount, sale.TotalAmount,
                    sale.PaidAmount, sale.DueAmount,
                    itemResponses,
                    payment == null ? null : new SalePaymentResponse(payment.Id, payment.Amount, payment.PaymentDate, payment.PaymentMethod)
                );

                return new Result { IsSuccess = true, StatusCode = 201, Status = "Success", Message = settlement == null
                    ? "Sale created successfully"
                    : $"Sale created. {settlement.Amount:0.00} was settled against what we owe this party as a supplier.", Data = response };
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                await transaction.RollbackAsync(cancellationToken);
                var constraint = (ex.InnerException as PostgresException)?.ConstraintName;
                _logger.LogWarning(ex, "Sale creation lost a uniqueness race on {Constraint}", constraint);

                return constraint switch
                {
                    "IX_SaleDetails_ProductSerialId" => new Result { IsSuccess = false, StatusCode = 409, Status = "Error", Message = "One of those serial numbers was sold on another sale a moment ago. Re-scan the unit and try again." },
                    "IX_CustomerSales_InvoiceNumber" => new Result { IsSuccess = false, StatusCode = 409, Status = "Error", Message = "That invoice number was taken by another sale a moment ago. Leave it blank to have one generated." },
                    "IX_CustomerSales_IdempotencyKey" => new Result { IsSuccess = false, StatusCode = 409, Status = "Error", Message = "This sale is already being saved. Please wait a moment and check the sales list." },
                    "IX_Quotations_ConvertedSaleId" => new Result { IsSuccess = false, StatusCode = 409, Status = "Error", Message = "This quotation has already been converted into an invoice." },
                    _ => new Result { IsSuccess = false, StatusCode = 409, Status = "Error", Message = "This sale clashed with another one saved at the same moment. Nothing was recorded — please try again." },
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(cancellationToken);
                _logger.LogError(ex, "Error creating sale for customer {CustomerId} / phone {PhoneNumber}",
                    request.CustomerId, request.Customer?.PhoneNumber);
                return new Result { IsSuccess = false, StatusCode = 500, Status = "Error", Message = "An error occurred while creating the sale." };
            }
        }

        private async Task<(Customer? Customer, Result? Error)> ResolveCustomerAsync(
            CreateSaleCommand request,
            CancellationToken cancellationToken
        )
        {
            if (request.CustomerId is > 0)
            {
                var existing = await _dbContext.Customers
                    .FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);

                return existing == null
                    ? (null, new Result { IsSuccess = false, StatusCode = 404, Status = "Error", Message = "Customer not found." })
                    : (existing, null);
            }

            if (request.Customer == null)
                return (null, new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = "Either CustomerId or Customer details are required." });

            var phoneNumber = CustomerPhoneNumber.Normalize(request.Customer.PhoneNumber);
            if (phoneNumber.Length < CustomerPhoneNumber.MinimumDigits)
                return (null, new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"Customer phone number must contain at least {CustomerPhoneNumber.MinimumDigits} digits." });

            var byPhone = await _dbContext.Customers
                .FirstOrDefaultAsync(c => c.PhoneNumber == phoneNumber, cancellationToken);
            if (byPhone != null)
                return (byPhone, null);

            var customer = new Customer
            {
                Group = request.Customer.Group,
                Name = request.Customer.Name.Trim(),
                Description = request.Customer.Description,
                PhoneNumber = phoneNumber,
                Email = request.Customer.Email,
                Address = request.Customer.Address,
                NID = request.Customer.NID,
                OpeningBalance = 0,
                CreatedAt = DateTime.UtcNow,
            };

            await _dbContext.Customers.AddAsync(customer, cancellationToken);

            var transaction = _dbContext.Database.CurrentTransaction;
            const string savepoint = "before_customer_insert";
            if (transaction != null)
                await transaction.CreateSavepointAsync(savepoint, cancellationToken);

            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
                return (customer, null);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                if (transaction != null)
                    await transaction.RollbackToSavepointAsync(savepoint, cancellationToken);

                _dbContext.Entry(customer).State = EntityState.Detached;

                var winner = await _dbContext.Customers
                    .FirstOrDefaultAsync(c => c.PhoneNumber == phoneNumber, cancellationToken);

                return winner != null
                    ? (winner, null)
                    : (null, new Result { IsSuccess = false, StatusCode = 500, Status = "Error", Message = "Could not register the customer for this sale." });
            }
        }

        // A quotation can become a sale once, only when Accepted, and only for its own customer.
        private async Task<Result?> CheckQuotationAsync(
            Quotation? quotation,
            CreateSaleCommand request,
            CancellationToken cancellationToken)
        {
            if (quotation == null)
                return new Result { IsSuccess = false, StatusCode = 404, Status = "Error", Message = "Quotation not found." };

            if (quotation.ConvertedSaleId is int saleId)
            {
                var invoice = await _dbContext.CustomerSales.IgnoreQueryFilters()
                    .Where(s => s.Id == saleId)
                    .Select(s => s.InvoiceNumber)
                    .FirstOrDefaultAsync(cancellationToken);
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 409,
                    Status = "Error",
                    Message = $"Quotation {quotation.QuotationNumber} was already converted into invoice {invoice}.",
                    Data = new { SaleId = saleId, InvoiceNumber = invoice }
                };
            }

            if (quotation.Status != QuotationStatus.Accepted)
                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"Only an Accepted quotation can be converted. Quotation {quotation.QuotationNumber} is {quotation.Status}." };

            if (request.CustomerId != quotation.CustomerId)
                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = "The invoice must be for the quotation's customer." };

            return null;
        }

        private static bool IsUniqueViolation(DbUpdateException ex) =>
            ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

        private Task<string> GenerateInvoiceNumberAsync(DateTime saleDate, CreateSaleCommand request, CancellationToken cancellationToken) =>
            DocumentNumbers.NextAsync(
                _dbContext,
                _dbContext.CustomerSales.IgnoreQueryFilters().Select(s => s.InvoiceNumber),
                string.IsNullOrWhiteSpace(request.InvoicePrefix)
                    ? $"INV-{BusinessClock.ToLocal(saleDate).Year}-"
                    : request.InvoicePrefix,
                cancellationToken,
                request.InvoiceNumberDigits);

        // The saved sale in the shape create-sale answers with (used when a checkout key repeats).
        private async Task<SaleResponse?> LoadResponseAsync(int saleId, CancellationToken cancellationToken)
        {
            var saved = await _dbContext.CustomerSales.IgnoreQueryFilters().AsNoTracking()
                .Where(s => s.Id == saleId)
                .Select(s => new
                {
                    Sale = s,
                    Items = s.SaleDetails
                        .Where(d => d.Status == SaleLineStatus.Completed)
                        .OrderBy(d => d.Id)
                        .Select(d => new SaleItemResponse(
                            d.ProductVariantId, d.ProductVariant.Product.ProductName, d.Quantity, d.UnitPrice,
                            d.TotalAmount, d.WarrantyDays, d.ProductSerial == null ? null : d.ProductSerial.SerialNumber))
                        .ToList(),
                    Payment = s.SaleCustomerPayments
                        .Where(a => a.Amount > 0 && a.CustomerPayment.PaymentMethod != PartySettlement.PaymentMethod)
                        .OrderBy(a => a.Id)
                        .Select(a => new SalePaymentResponse(
                            a.CustomerPaymentId, a.CustomerPayment.Amount, a.CustomerPayment.PaymentDate, a.CustomerPayment.PaymentMethod))
                        .FirstOrDefault(),
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (saved == null) return null;

            var sale = saved.Sale;
            return new SaleResponse(
                sale.Id, sale.CustomerId, sale.BranchId, sale.SaleDate, sale.InvoiceNumber, sale.Remarks,
                sale.Status.ToString(), sale.SaleType.ToString(), sale.SubTotal, sale.DiscountAmount,
                sale.TaxAmount, sale.TotalAmount, sale.PaidAmount, sale.DueAmount, saved.Items, saved.Payment);
        }
    }
}
