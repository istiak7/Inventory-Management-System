using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Barcodes.Shared;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Barcodes.Queries
{
    // Every label template, the default one first.
    public sealed record GetLabelTemplatesQuery : IRequest<Result>;

    public class GetLabelTemplatesQueryHandler(AppDbContext _db) : IRequestHandler<GetLabelTemplatesQuery, Result>
    {
        public async Task<Result> Handle(GetLabelTemplatesQuery request, CancellationToken cancellationToken)
        {
            var templates = await _db.LabelTemplates.AsNoTracking().OrderBy(t => t.Id).ToListAsync(cancellationToken);
            var settings = await BarcodeStore.LoadSettingsAsync(_db, cancellationToken);
            var defaultId = settings.DefaultLabelTemplateId ?? templates.FirstOrDefault()?.Id;

            return new Result
            {
                IsSuccess = true,
                StatusCode = 200,
                Status = "Success",
                Message = "Label templates retrieved successfully",
                Data = templates
                    .Select(t => LabelTemplateResponse.From(t, defaultId))
                    .OrderByDescending(t => t.IsDefault)
                    .ToList()
            };
        }
    }

    public class GetLabelTemplatesEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/get-label-templates", async (IMediator mediator) =>
            {
                var result = await mediator.Send(new GetLabelTemplatesQuery());
                return Results.Ok(result);
            }).WithTags("Barcodes").RequirePermission(Permissions.ProductsView);
        }
    }
}
