using FluentValidation;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Barcodes.Queries;
using Inventory_Management_System.Features.Barcodes.Shared;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Barcodes.Command
{
    // Creates the barcode settings row the first time, updates it after that.
    public class SaveBarcodeSettingsCommand : IRequest<Result>
    {
        public string DefaultFormat { get; set; } = BarcodeFormats.Code128;
        public bool AutoGenerate { get; set; } = true;
        public string? Prefix { get; set; }
        public int? DefaultLabelTemplateId { get; set; }
    }

    public class SaveBarcodeSettingsValidator : AbstractValidator<SaveBarcodeSettingsCommand>
    {
        public SaveBarcodeSettingsValidator()
        {
            RuleFor(x => x.DefaultFormat).Must(BarcodeFormats.IsKnown)
                .WithMessage($"Barcode format must be one of: {string.Join(", ", BarcodeFormats.All)}.");
            RuleFor(x => x.Prefix).Matches("^[A-Za-z0-9-]{0,10}$")
                .WithMessage("Prefix can have up to 10 letters, digits or dashes.");
            RuleFor(x => x.DefaultLabelTemplateId).GreaterThan(0).When(x => x.DefaultLabelTemplateId.HasValue)
                .WithMessage("A valid default label template is required.");
        }
    }

    public class SaveBarcodeSettingsCommandHandler(
        AppDbContext _db,
        ILogger<SaveBarcodeSettingsCommandHandler> _logger
    ) : IRequestHandler<SaveBarcodeSettingsCommand, Result>
    {
        public async Task<Result> Handle(SaveBarcodeSettingsCommand request, CancellationToken cancellationToken)
        {
            try
            {
                if (request.DefaultLabelTemplateId is int templateId &&
                    !await _db.LabelTemplates.AnyAsync(t => t.Id == templateId, cancellationToken))
                    return Error(404, "The selected default label template was not found.");

                // One row for the whole shop: update it, or create it the first time.
                var settings = await _db.BarcodeSettings.OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken);
                var isNew = settings is null;
                settings ??= new BarcodeSetting();

                settings.DefaultFormat = request.DefaultFormat;
                settings.AutoGenerate = request.AutoGenerate;
                settings.Prefix = request.Prefix?.Trim().ToUpperInvariant() ?? string.Empty;
                settings.DefaultLabelTemplateId = request.DefaultLabelTemplateId;

                if (isNew)
                    _db.BarcodeSettings.Add(settings);

                await _db.SaveChangesAsync(cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = isNew ? 201 : 200,
                    Status = "Success",
                    Message = "Barcode settings saved successfully",
                    Data = await BarcodeSettingsReader.ToResponseAsync(_db, settings, cancellationToken)
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error saving barcode settings");
                return Error(500, "An error occurred while saving the barcode settings.");
            }
        }

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }

    public class SaveBarcodeSettingsEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPut("/save-barcode-settings", async (SaveBarcodeSettingsCommand command, IMediator mediator) =>
            {
                var result = await mediator.Send(command);
                return Results.Ok(result);
            })
            .WithTags("Barcodes")
            // Admins only, unless an admin grants the settings page's "Update" action to a role.
            .RequireAuthorization("AdminOnly");
        }
    }
}
