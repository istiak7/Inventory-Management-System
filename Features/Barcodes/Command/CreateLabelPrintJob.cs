using System.Text.Json;
using FluentValidation;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Barcodes.Shared;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Barcodes.Command
{
    // Records that labels were printed (or downloaded as PDF), so they can be printed again
    // from the history. Nothing else changes: printing labels never touches stock.
    public class CreateLabelPrintJobCommand : IRequest<Result>
    {
        public const int MaxLines = 500;
        public const int MaxLabels = 5000;

        public int? LabelTemplateId { get; set; }
        public List<LabelJobItem> Items { get; set; } = [];
    }

    public class CreateLabelPrintJobValidator : AbstractValidator<CreateLabelPrintJobCommand>
    {
        public CreateLabelPrintJobValidator()
        {
            RuleFor(x => x.Items)
                .NotEmpty().WithMessage("Add at least one product.")
                .Must(items => items.Count <= CreateLabelPrintJobCommand.MaxLines)
                .WithMessage($"At most {CreateLabelPrintJobCommand.MaxLines} products can be printed at once.")
                .Must(items => items.Sum(i => (long)Math.Max(i.Quantity, i.SerialNumbers?.Count ?? 0)) <= CreateLabelPrintJobCommand.MaxLabels)
                .WithMessage($"At most {CreateLabelPrintJobCommand.MaxLabels} labels can be printed at once.");

            RuleForEach(x => x.Items).ChildRules(item =>
            {
                item.RuleFor(i => i.VariantId).GreaterThan(0).WithMessage("A valid product is required.");
                item.RuleFor(i => i.Quantity).InclusiveBetween(1, 1000).WithMessage("Label quantity must be between 1 and 1000.");
                item.RuleFor(i => i.SerialNumbers)
                    .Must(s => s is null || s.All(x => !string.IsNullOrWhiteSpace(x) && x.Length <= 100))
                    .WithMessage("Serial numbers must be 1 to 100 characters.");
            });
        }
    }

    public class CreateLabelPrintJobCommandHandler(
        AppDbContext _db,
        ILogger<CreateLabelPrintJobCommandHandler> _logger
    ) : IRequestHandler<CreateLabelPrintJobCommand, Result>
    {
        internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        public async Task<Result> Handle(CreateLabelPrintJobCommand request, CancellationToken cancellationToken)
        {
            try
            {
                LabelTemplate? template = null;
                if (request.LabelTemplateId is int templateId)
                {
                    template = await _db.LabelTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == templateId, cancellationToken);
                    if (template is null) return Error(404, "The selected label template was not found.");
                }

                var ids = request.Items.Select(i => i.VariantId).Distinct().ToList();
                var names = await _db.ProductVariants.AsNoTracking()
                    .Where(v => ids.Contains(v.Id))
                    .Select(v => new { v.Id, v.Product.ProductName })
                    .ToDictionaryAsync(v => v.Id, v => v.ProductName, cancellationToken);

                if (names.Count != ids.Count)
                    return Error(404, "One of the products was not found. Remove it and try again.");

                var items = request.Items
                    .Select(i => new LabelJobItem
                    {
                        VariantId = i.VariantId,
                        Quantity = i.Quantity,
                        SerialNumbers = [.. (i.SerialNumbers ?? []).Select(s => s.Trim()).Distinct()],
                    })
                    .ToList();

                var summary = string.Join(", ", items.Select(i => $"{names[i.VariantId]} x{i.LabelCount}"));

                var job = new LabelPrintJob
                {
                    LabelTemplateId = template?.Id,
                    TemplateName = template?.Name ?? string.Empty,
                    ProductCount = ids.Count,
                    TotalLabels = items.Sum(i => i.LabelCount),
                    Summary = summary.Length > 300 ? summary[..297] + "..." : summary,
                    ItemsJson = JsonSerializer.Serialize(items, JsonOptions),
                };

                _db.LabelPrintJobs.Add(job);
                await _db.SaveChangesAsync(cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 201,
                    Status = "Success",
                    Message = "Label print saved to history",
                    Data = job.Id
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error saving a label print job");
                return Error(500, "An error occurred while saving the label print.");
            }
        }

        private static Result Error(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }

    public class CreateLabelPrintJobEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPost("/create-label-print-job", async (CreateLabelPrintJobCommand command, IMediator mediator) =>
            {
                var result = await mediator.Send(command);
                return Results.Ok(result);
            }).WithTags("Barcodes").RequirePermission(Permissions.ProductsView);
        }
    }
}
