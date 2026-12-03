using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Pos.Shared;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Pos.Command.SavePosSettings
{
    public class SavePosSettingsCommandHandler(
        AppDbContext _db,
        ILogger<SavePosSettingsCommandHandler> _logger
    ) : IRequestHandler<SavePosSettingsCommand, Result>
    {
        public async Task<Result> Handle(SavePosSettingsCommand request, CancellationToken cancellationToken)
        {
            try
            {
                if (request.DefaultBranchId is int branchId &&
                    !await _db.Branches.AnyAsync(b => b.Id == branchId, cancellationToken))
                    return Error(404, "The selected default warehouse was not found.");

                if (request.DefaultCustomerId is int customerId &&
                    !await _db.Customers.AnyAsync(c => c.Id == customerId, cancellationToken))
                    return Error(404, "The selected default customer was not found.");

                // One row for the whole shop: update it, or create it the first time.
                var settings = await _db.PosSettings.OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken);
                var isNew = settings is null;
                settings ??= new PosSetting();

                settings.IsEnabled = request.IsEnabled;
                settings.DefaultBranchId = request.DefaultBranchId;
                settings.DefaultCustomerId = request.DefaultCustomerId;
                settings.AllowDiscount = request.AllowDiscount;
                settings.MaxDiscountPercent = request.MaxDiscountPercent;
                settings.DefaultTaxPercent = request.DefaultTaxPercent;
                settings.EnableBarcodeScan = request.EnableBarcodeScan;
                settings.EnableSerialSelection = request.EnableSerialSelection;
                settings.AllowCreditSale = request.AllowCreditSale;
                settings.AllowHold = request.AllowHold;
                settings.DefaultPaymentMethod = request.DefaultPaymentMethod;
                // Kept in the shop's own order (Cash first), without repeats.
                settings.PaymentMethods = [.. PaymentMethods.All.Where(request.PaymentMethods.Contains)];
                settings.InvoicePrefix = request.InvoicePrefix.Trim().ToUpperInvariant();
                settings.InvoiceIncludeYear = request.InvoiceIncludeYear;
                settings.InvoiceNumberDigits = request.InvoiceNumberDigits;
                settings.ReceiptPaperWidth = request.ReceiptPaperWidth;
                settings.ReceiptHeader = request.ReceiptHeader?.Trim() ?? string.Empty;
                settings.ReceiptFooter = request.ReceiptFooter?.Trim() ?? string.Empty;
                settings.ReceiptShowLogo = request.ReceiptShowLogo;
                settings.AutoPrintReceipt = request.AutoPrintReceipt;
                settings.DefaultPrintFormat = request.DefaultPrintFormat;

                if (isNew)
                    _db.PosSettings.Add(settings);

                await _db.SaveChangesAsync(cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = isNew ? 201 : 200,
                    Status = "Success",
                    Message = "POS settings saved successfully",
                    Data = await PosSettingsReader.ToResponseAsync(_db, settings, cancellationToken)
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error saving POS settings");
                return Error(500, "An error occurred while saving the POS settings.");
            }
        }

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }
}
