using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Barcodes.Shared;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Barcodes.Queries
{
    // The barcode settings as the Print Barcode page and the settings page read them. Before an
    // admin has saved anything, the built-in defaults are returned (IsSaved = false).
    public sealed record GetBarcodeSettingsQuery : IRequest<Result>;

    public static class BarcodeSettingsReader
    {
        public static async Task<BarcodeSettingsResponse> ToResponseAsync(
            AppDbContext db, BarcodeSetting s, CancellationToken cancellationToken)
        {
            // No default chosen (or it was deleted): the first template is used.
            var defaultTemplateId = s.DefaultLabelTemplateId
                ?? await db.LabelTemplates.AsNoTracking().OrderBy(t => t.Id)
                    .Select(t => (int?)t.Id).FirstOrDefaultAsync(cancellationToken);

            var withoutBarcode = await db.ProductVariants.AsNoTracking()
                .CountAsync(v => v.Barcode == "", cancellationToken);

            return new BarcodeSettingsResponse(
                s.DefaultFormat, s.AutoGenerate, s.Prefix, defaultTemplateId,
                BarcodeFormats.All, withoutBarcode,
                // Id 0 = these are the defaults, nothing has been saved yet.
                IsSaved: s.Id != 0);
        }
    }

    public class GetBarcodeSettingsQueryHandler(AppDbContext _db) : IRequestHandler<GetBarcodeSettingsQuery, Result>
    {
        public async Task<Result> Handle(GetBarcodeSettingsQuery request, CancellationToken cancellationToken)
        {
            var settings = await BarcodeStore.LoadSettingsAsync(_db, cancellationToken);

            return new Result
            {
                IsSuccess = true,
                StatusCode = 200,
                Status = "Success",
                Message = "Barcode settings retrieved successfully",
                Data = await BarcodeSettingsReader.ToResponseAsync(_db, settings, cancellationToken)
            };
        }
    }

    public class GetBarcodeSettingsEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/get-barcode-settings", async (IMediator mediator) =>
            {
                var result = await mediator.Send(new GetBarcodeSettingsQuery());
                return Results.Ok(result);
            }).WithTags("Barcodes").RequirePermission(Permissions.ProductsView);
        }
    }
}
