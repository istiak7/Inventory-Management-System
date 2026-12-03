using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Pos.Shared;
using Inventory_Management_System.Features.Sales.Queries.FindSaleSerial;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Pos.Queries.FindPosItem
{
    // A code scanned or typed at the till. It is looked up as a barcode first, then as a SKU,
    // then as a serial number, and answers with the one product it means.
    public sealed record FindPosItemQuery(string Code, int BranchId) : IRequest<Result>;

    // SerialNumber is set when the code was a unit's serial number (that unit goes on the sale).
    public sealed record FindPosItemResponse(PosProductResponse Product, string? SerialNumber, int? WarrantyDays);

    public class FindPosItemQueryHandler(
        AppDbContext _db,
        IMediator _mediator,
        ILogger<FindPosItemQueryHandler> _logger
    ) : IRequestHandler<FindPosItemQuery, Result>
    {
        public async Task<Result> Handle(FindPosItemQuery request, CancellationToken cancellationToken)
        {
            var code = request.Code?.Trim() ?? string.Empty;
            if (code.Length == 0)
                return Error(400, "Scan or type a barcode, SKU or serial number.");
            if (code.Length > 100)
                return Error(400, "That code is too long.");
            if (request.BranchId <= 0)
                return Error(400, "Select a warehouse first.");

            try
            {
                var settings = await PosSettingsReader.LoadAsync(_db, cancellationToken);
                if (!settings.EnableBarcodeScan)
                    return Error(400, "Barcode scanning is turned off in POS Settings.");

                // Scanners and typists differ in letter case.
                var lowered = code.ToLower();
                var matches = await _db.ProductVariants.AsNoTracking().Sellable()
                    .Where(v => v.Barcode.ToLower() == lowered || v.SKU.ToLower() == lowered)
                    .Select(v => new { v.Id, IsBarcode = v.Barcode.ToLower() == lowered })
                    .Take(5)
                    .ToListAsync(cancellationToken);

                // A barcode match wins over a SKU match that happens to share the same text.
                var barcodeMatches = matches.Where(m => m.IsBarcode).ToList();
                var candidates = barcodeMatches.Count > 0 ? barcodeMatches : matches;

                if (candidates.Count > 1)
                    return Error(409, $"'{code}' matches more than one product. Search by name and pick the right one.");

                if (candidates.Count == 1)
                    return Found(await LoadProductAsync(candidates[0].Id, request.BranchId, cancellationToken), null, null);

                // Not a barcode or SKU: try it as a serial number, with the sale screen's own rule
                // (in stock at this warehouse), so the message explains why a unit cannot be sold.
                var serialResult = await _mediator.Send(new FindSaleSerialQuery(code, request.BranchId), cancellationToken);
                if (serialResult.IsSuccess && serialResult.Data is FindSaleSerialResponse serial)
                    return Found(
                        await LoadProductAsync(serial.Variant.VariantId, request.BranchId, cancellationToken),
                        serial.SerialNumber, serial.WarrantyDays);

                return serialResult.StatusCode == 404
                    ? Error(404, $"No product, SKU or serial number matches '{code}'.")
                    : Error(serialResult.StatusCode, serialResult.Message);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error looking up POS code {Code} at branch {BranchId}", code, request.BranchId);
                return Error(500, "An error occurred while looking up that code.");
            }
        }

        private Task<PosProductResponse?> LoadProductAsync(int variantId, int branchId, CancellationToken cancellationToken) =>
            _db.ProductVariants.AsNoTracking()
                .Where(v => v.Id == variantId)
                .ToPosProducts(branchId)
                .FirstOrDefaultAsync(cancellationToken);

        private static Result Found(PosProductResponse? product, string? serialNumber, int? warrantyDays) =>
            product == null
                ? Error(404, "That product is no longer available.")
                : new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = "Item found",
                    Data = new FindPosItemResponse(product, serialNumber, warrantyDays)
                };

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }

    public class FindPosItemEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/find-pos-item", async (IMediator mediator, string code, int branchId) =>
            {
                var result = await mediator.Send(new FindPosItemQuery(code, branchId));
                return Results.Ok(result);
            }).WithTags("POS").RequirePermission(Permissions.SalesView);
        }
    }
}
