using FluentValidation;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Barcodes.Shared;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Barcodes.Command
{
    public static class LabelPaperSizes
    {
        public const string A4 = "A4";
        public const string A5 = "A5";
        public const string Custom = "Custom";
        public static readonly string[] All = [A4, A5, Custom];

        // Width and height in mm of the fixed sizes (portrait); null for Custom.
        public static (decimal Width, decimal Height)? SizeOf(string paperSize) => paperSize switch
        {
            A4 => (210, 297),
            A5 => (148, 210),
            _ => null,
        };
    }

    // Creates a label template (Id = 0) or changes one. All sizes are in millimetres.
    public class SaveLabelTemplateCommand : IRequest<Result>
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string PaperSize { get; set; } = LabelPaperSizes.A4;
        // Only read for a Custom paper; A4 and A5 have fixed sizes.
        public decimal PaperWidthMm { get; set; }
        public decimal PaperHeightMm { get; set; }
        public decimal LabelWidthMm { get; set; }
        public decimal LabelHeightMm { get; set; }
        public int Columns { get; set; } = 1;
        public int Rows { get; set; } = 1;
        public decimal HorizontalGapMm { get; set; }
        public decimal VerticalGapMm { get; set; }
        public decimal MarginTopMm { get; set; }
        public decimal MarginLeftMm { get; set; }
        public decimal FontSizePt { get; set; } = 8;
        public decimal BarcodeHeightMm { get; set; } = 10;
        public int BarcodeWidthPercent { get; set; } = 90;
        public bool ShowCompanyName { get; set; } = true;
        public bool ShowProductName { get; set; } = true;
        public bool ShowSku { get; set; }
        public bool ShowBarcode { get; set; } = true;
        public bool ShowBarcodeText { get; set; } = true;
        public bool ShowPrice { get; set; } = true;
        public bool ShowVariant { get; set; } = true;
        public bool ShowSerial { get; set; } = true;
        // Also make this the template the Print Barcode page opens with.
        public bool SetAsDefault { get; set; }

        public (decimal Width, decimal Height) Paper() =>
            LabelPaperSizes.SizeOf(PaperSize) ?? (PaperWidthMm, PaperHeightMm);
    }

    public class SaveLabelTemplateValidator : AbstractValidator<SaveLabelTemplateCommand>
    {
        public SaveLabelTemplateValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Template name is required.")
                .MaximumLength(100).WithMessage("Template name must be 100 characters or fewer.");
            RuleFor(x => x.PaperSize).Must(p => LabelPaperSizes.All.Contains(p))
                .WithMessage($"Paper size must be one of: {string.Join(", ", LabelPaperSizes.All)}.");

            When(x => x.PaperSize == LabelPaperSizes.Custom, () =>
            {
                RuleFor(x => x.PaperWidthMm).InclusiveBetween(10, 1000).WithMessage("Paper width must be between 10 and 1000 mm.");
                RuleFor(x => x.PaperHeightMm).InclusiveBetween(10, 1000).WithMessage("Paper height must be between 10 and 1000 mm.");
            });

            RuleFor(x => x.LabelWidthMm).InclusiveBetween(10, 1000).WithMessage("Label width must be between 10 and 1000 mm.");
            RuleFor(x => x.LabelHeightMm).InclusiveBetween(8, 1000).WithMessage("Label height must be between 8 and 1000 mm.");
            RuleFor(x => x.Columns).InclusiveBetween(1, 20).WithMessage("Labels per row must be between 1 and 20.");
            RuleFor(x => x.Rows).InclusiveBetween(1, 50).WithMessage("Rows per page must be between 1 and 50.");
            RuleFor(x => x.HorizontalGapMm).InclusiveBetween(0, 100).WithMessage("Horizontal spacing must be between 0 and 100 mm.");
            RuleFor(x => x.VerticalGapMm).InclusiveBetween(0, 100).WithMessage("Vertical spacing must be between 0 and 100 mm.");
            RuleFor(x => x.MarginTopMm).InclusiveBetween(0, 200).WithMessage("Top margin must be between 0 and 200 mm.");
            RuleFor(x => x.MarginLeftMm).InclusiveBetween(0, 200).WithMessage("Left margin must be between 0 and 200 mm.");
            RuleFor(x => x.FontSizePt).InclusiveBetween(4, 30).WithMessage("Font size must be between 4 and 30 pt.");
            RuleFor(x => x.BarcodeHeightMm).InclusiveBetween(3, 100).WithMessage("Barcode height must be between 3 and 100 mm.");
            RuleFor(x => x.BarcodeWidthPercent).InclusiveBetween(30, 100).WithMessage("Barcode width must be between 30 and 100 percent.");

            // The whole grid must fit on the paper, or labels would be cut off at the edge.
            // 0.5 mm of slack: label sheets are often specified with rounded numbers.
            RuleFor(x => x).Must(x =>
                    x.MarginLeftMm + x.Columns * x.LabelWidthMm + (x.Columns - 1) * x.HorizontalGapMm <= x.Paper().Width + 0.5m)
                .WithName("Columns")
                .WithMessage("The labels do not fit across the paper. Use fewer labels per row, or smaller labels, spacing or margin.");
            RuleFor(x => x).Must(x =>
                    x.MarginTopMm + x.Rows * x.LabelHeightMm + (x.Rows - 1) * x.VerticalGapMm <= x.Paper().Height + 0.5m)
                .WithName("Rows")
                .WithMessage("The labels do not fit down the paper. Use fewer rows, or smaller labels, spacing or margin.");
        }
    }

    public class SaveLabelTemplateCommandHandler(
        AppDbContext _db,
        ILogger<SaveLabelTemplateCommandHandler> _logger
    ) : IRequestHandler<SaveLabelTemplateCommand, Result>
    {
        public async Task<Result> Handle(SaveLabelTemplateCommand request, CancellationToken cancellationToken)
        {
            try
            {
                var name = request.Name.Trim();
                var isNew = request.Id == 0;

                LabelTemplate? template;
                if (isNew)
                {
                    template = new LabelTemplate { Name = name };
                }
                else
                {
                    template = await _db.LabelTemplates.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
                    if (template is null) return Error(404, "Label template not found.");
                }

                var lowered = name.ToLower();
                if (await _db.LabelTemplates.AnyAsync(t => t.Id != request.Id && t.Name.ToLower() == lowered, cancellationToken))
                    return Error(400, $"A label template named '{name}' already exists.");

                var (paperWidth, paperHeight) = request.Paper();
                template.Name = name;
                template.PaperSize = request.PaperSize;
                template.PaperWidthMm = paperWidth;
                template.PaperHeightMm = paperHeight;
                template.LabelWidthMm = request.LabelWidthMm;
                template.LabelHeightMm = request.LabelHeightMm;
                template.Columns = request.Columns;
                template.Rows = request.Rows;
                template.HorizontalGapMm = request.HorizontalGapMm;
                template.VerticalGapMm = request.VerticalGapMm;
                template.MarginTopMm = request.MarginTopMm;
                template.MarginLeftMm = request.MarginLeftMm;
                template.FontSizePt = request.FontSizePt;
                template.BarcodeHeightMm = request.BarcodeHeightMm;
                template.BarcodeWidthPercent = request.BarcodeWidthPercent;
                template.ShowCompanyName = request.ShowCompanyName;
                template.ShowProductName = request.ShowProductName;
                template.ShowSku = request.ShowSku;
                template.ShowBarcode = request.ShowBarcode;
                template.ShowBarcodeText = request.ShowBarcodeText;
                template.ShowPrice = request.ShowPrice;
                template.ShowVariant = request.ShowVariant;
                template.ShowSerial = request.ShowSerial;

                // The template and "this is now the default" are saved together or not at all.
                await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

                if (isNew) _db.LabelTemplates.Add(template);
                await _db.SaveChangesAsync(cancellationToken);

                var settings = await _db.BarcodeSettings.OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken);
                if (request.SetAsDefault)
                {
                    if (settings is null)
                    {
                        settings = new BarcodeSetting();
                        _db.BarcodeSettings.Add(settings);
                    }
                    settings.DefaultLabelTemplateId = template.Id;
                    await _db.SaveChangesAsync(cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);

                var defaultId = settings?.DefaultLabelTemplateId
                    ?? await _db.LabelTemplates.OrderBy(t => t.Id).Select(t => (int?)t.Id).FirstOrDefaultAsync(cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = isNew ? 201 : 200,
                    Status = "Success",
                    Message = isNew ? "Label template created successfully" : "Label template updated successfully",
                    Data = LabelTemplateResponse.From(template, defaultId)
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error saving label template {Id}", request.Id);
                return Error(500, "An error occurred while saving the label template.");
            }
        }

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }

    public class SaveLabelTemplateEndpoints : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            // Admins only, unless an admin grants the settings page's "Update" action to a role.
            app.MapPost("/create-label-template", async (SaveLabelTemplateCommand command, IMediator mediator) =>
            {
                command.Id = 0;
                var result = await mediator.Send(command);
                return Results.Ok(result);
            }).WithTags("Barcodes").RequireAuthorization("AdminOnly");

            app.MapPut("/update-label-template/{id:int}", async (int id, SaveLabelTemplateCommand command, IMediator mediator) =>
            {
                command.Id = id;
                var result = await mediator.Send(command);
                return Results.Ok(result);
            }).WithTags("Barcodes").RequireAuthorization("AdminOnly");
        }
    }

    // Deletes a label template. Print history keeps the template's name. The last template
    // cannot be deleted, because the Print Barcode page needs one.
    public sealed record DeleteLabelTemplateCommand(int Id) : IRequest<Result>;

    public class DeleteLabelTemplateCommandHandler(
        AppDbContext _db,
        ILogger<DeleteLabelTemplateCommandHandler> _logger
    ) : IRequestHandler<DeleteLabelTemplateCommand, Result>
    {
        public async Task<Result> Handle(DeleteLabelTemplateCommand request, CancellationToken cancellationToken)
        {
            try
            {
                var template = await _db.LabelTemplates.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
                if (template is null) return Error(404, "Label template not found.");

                if (await _db.LabelTemplates.CountAsync(cancellationToken) <= 1)
                    return Error(400, "The last label template cannot be deleted. Change it instead.");

                _db.LabelTemplates.Remove(template);
                await _db.SaveChangesAsync(cancellationToken);

                return new Result { IsSuccess = true, StatusCode = 200, Status = "Success", Message = "Label template deleted successfully" };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error deleting label template {Id}", request.Id);
                return Error(500, "An error occurred while deleting the label template.");
            }
        }

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }

    public class DeleteLabelTemplateEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapDelete("/delete-label-template/{id:int}", async (int id, IMediator mediator) =>
            {
                var result = await mediator.Send(new DeleteLabelTemplateCommand(id));
                return Results.Ok(result);
            }).WithTags("Barcodes").RequireAuthorization("AdminOnly");
        }
    }
}
