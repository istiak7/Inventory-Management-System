using FluentValidation;
using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Barcodes.Shared;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Barcodes.Command
{
    // Gives barcodes to the chosen product variants in one go.
    //   Source "Auto": a new unique barcode in the given format (or the default format).
    //   Source "Sku" : the variant's own SKU is used as its barcode.
    // Variants that already have a barcode are left alone unless Overwrite is set.
    public class GenerateBarcodesCommand : IRequest<Result>
    {
        public const string Auto = "Auto";
        public const string Sku = "Sku";
        public const int MaxVariants = 500;

        public List<int> VariantIds { get; set; } = [];
        public string Source { get; set; } = Auto;
        public string? Format { get; set; }
        public bool Overwrite { get; set; }
    }

    public class GenerateBarcodesValidator : AbstractValidator<GenerateBarcodesCommand>
    {
        public GenerateBarcodesValidator()
        {
            RuleFor(x => x.VariantIds)
                .NotEmpty().WithMessage("Choose at least one product.")
                .Must(ids => ids.Count <= GenerateBarcodesCommand.MaxVariants)
                .WithMessage($"At most {GenerateBarcodesCommand.MaxVariants} products can be done at once.");
            RuleFor(x => x.Source)
                .Must(s => s is GenerateBarcodesCommand.Auto or GenerateBarcodesCommand.Sku)
                .WithMessage("Source must be Auto or Sku.");
            RuleFor(x => x.Format).Must(BarcodeFormats.IsKnown).When(x => !string.IsNullOrEmpty(x.Format))
                .WithMessage($"Barcode format must be one of: {string.Join(", ", BarcodeFormats.All)}.");
        }
    }

    public class GenerateBarcodesCommandHandler(
        AppDbContext _db,
        ILogger<GenerateBarcodesCommandHandler> _logger
    ) : IRequestHandler<GenerateBarcodesCommand, Result>
    {
        public async Task<Result> Handle(GenerateBarcodesCommand request, CancellationToken cancellationToken)
        {
            try
            {
                var ids = request.VariantIds.Distinct().ToList();
                var variants = await _db.ProductVariants
                    .Include(v => v.Product)
                    .Where(v => ids.Contains(v.Id))
                    .OrderBy(v => v.Id)
                    .ToListAsync(cancellationToken);

                if (variants.Count == 0)
                    return Error(404, "None of the chosen products were found.");

                var settings = await BarcodeStore.LoadSettingsAsync(_db, cancellationToken);
                var format = string.IsNullOrEmpty(request.Format) ? settings.DefaultFormat : request.Format;

                var done = new List<GeneratedBarcode>();
                var skipped = new List<SkippedBarcode>();
                // Barcodes given out in this request are not in the database yet.
                var reserved = new HashSet<string>();

                foreach (var variant in variants)
                {
                    if (variant.Barcode.Length > 0 && !request.Overwrite)
                    {
                        skipped.Add(new(variant.Id, variant.SKU, "Already has a barcode."));
                        continue;
                    }

                    string? barcode;
                    if (request.Source == GenerateBarcodesCommand.Sku)
                    {
                        barcode = variant.SKU.Trim();
                        var problem = BarcodeRules.Validate(barcode)
                                      ?? (reserved.Contains(barcode.ToLower()) ? "Another chosen product has the same code." : null)
                                      ?? await BarcodeStore.FindClashAsync(_db, barcode, variant.Id, cancellationToken);
                        if (problem is not null)
                        {
                            skipped.Add(new(variant.Id, variant.SKU, problem));
                            continue;
                        }
                        reserved.Add(barcode.ToLower());
                    }
                    else
                    {
                        barcode = await BarcodeStore.GenerateAsync(_db, format, settings.Prefix, variant.Id, reserved, cancellationToken);
                        if (barcode is null)
                        {
                            skipped.Add(new(variant.Id, variant.SKU, "No free barcode could be made. Enter one by hand."));
                            continue;
                        }
                    }

                    variant.Barcode = barcode;
                    done.Add(new(variant.Id, barcode));
                }

                // One save: either every barcode above is stored, or none.
                if (done.Count > 0)
                    await _db.SaveChangesAsync(cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = done.Count == 0
                        ? "No barcode was changed."
                        : $"{done.Count} barcode(s) saved" + (skipped.Count > 0 ? $", {skipped.Count} skipped." : "."),
                    Data = new GenerateBarcodesResponse(done.Count, done, skipped)
                };
            }
            catch (DbUpdateException ex)
            {
                // Someone else took one of the barcodes between the check and the save.
                _logger.LogWarning(ex, "Barcode generation hit a duplicate");
                return Error(409, "A barcode was taken by someone else just now. Please try again.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error generating barcodes");
                return Error(500, "An error occurred while generating barcodes.");
            }
        }

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }

    public class GenerateBarcodesEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPost("/generate-barcodes", async (GenerateBarcodesCommand command, IMediator mediator) =>
            {
                var result = await mediator.Send(command);
                return Results.Ok(result);
            }).WithTags("Barcodes").RequirePermission(Permissions.ProductsManage);
        }
    }

    // Sets one variant's barcode by hand (typed or scanned from the maker's box).
    // An empty barcode removes it.
    public class AssignBarcodeCommand : IRequest<Result>
    {
        public int VariantId { get; set; }
        public string? Barcode { get; set; }
    }

    public class AssignBarcodeCommandHandler(
        AppDbContext _db,
        ILogger<AssignBarcodeCommandHandler> _logger
    ) : IRequestHandler<AssignBarcodeCommand, Result>
    {
        public async Task<Result> Handle(AssignBarcodeCommand request, CancellationToken cancellationToken)
        {
            try
            {
                var variant = await _db.ProductVariants
                    .Include(v => v.Product)
                    .FirstOrDefaultAsync(v => v.Id == request.VariantId, cancellationToken);
                if (variant is null) return Error(404, "Product variant not found.");

                var (barcode, error) = await BarcodeStore.CheckManualAsync(_db, request.Barcode, variant.Id, cancellationToken);
                if (error is not null) return Error(400, error);

                variant.Barcode = barcode;
                await _db.SaveChangesAsync(cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Status = "Success",
                    Message = barcode.Length == 0 ? "Barcode removed" : "Barcode saved",
                    Data = new GeneratedBarcode(variant.Id, barcode)
                };
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(ex, "Barcode for variant {VariantId} hit a duplicate", request.VariantId);
                return Error(409, "That barcode was taken by another product just now.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error saving the barcode of variant {VariantId}", request.VariantId);
                return Error(500, "An error occurred while saving the barcode.");
            }
        }

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }

    public class AssignBarcodeEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPut("/assign-barcode/{id:int}", async (int id, AssignBarcodeCommand command, IMediator mediator) =>
            {
                command.VariantId = id;
                var result = await mediator.Send(command);
                return Results.Ok(result);
            }).WithTags("Barcodes").RequirePermission(Permissions.ProductsManage);
        }
    }
}
