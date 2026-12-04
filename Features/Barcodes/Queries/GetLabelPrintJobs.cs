using System.Text.Json;
using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Barcodes.Command;
using Inventory_Management_System.Features.Barcodes.Shared;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Barcodes.Queries
{
    // The label print history, newest first.
    public sealed record GetLabelPrintJobsQuery(int PageNumber = 1, int PageSize = 10) : IRequest<Result>;

    public class GetLabelPrintJobsQueryHandler(AppDbContext _db) : IRequestHandler<GetLabelPrintJobsQuery, Result>
    {
        public async Task<Result> Handle(GetLabelPrintJobsQuery request, CancellationToken cancellationToken)
        {
            var jobs = await _db.LabelPrintJobs.AsNoTracking()
                .OrderByDescending(j => j.CreatedAt).ThenByDescending(j => j.Id)
                .Select(j => new LabelPrintJobListItem(
                    j.Id,
                    j.CreatedAt,
                    _db.Users.Where(u => u.Id == j.CreatedById).Select(u => u.Name).FirstOrDefault(),
                    j.TemplateName,
                    j.ProductCount,
                    j.TotalLabels,
                    j.Summary))
                .ToPagedResultAsync(request.PageNumber, request.PageSize, cancellationToken);

            return new Result
            {
                IsSuccess = true,
                StatusCode = 200,
                Status = "Success",
                Message = "Label print history retrieved successfully",
                Data = jobs
            };
        }
    }

    // One past print with its products as they are today (name, price, barcode), so it can be
    // printed again. Products deleted since are left out.
    public sealed record GetLabelPrintJobQuery(int Id) : IRequest<Result>;

    public class GetLabelPrintJobQueryHandler(AppDbContext _db) : IRequestHandler<GetLabelPrintJobQuery, Result>
    {
        public async Task<Result> Handle(GetLabelPrintJobQuery request, CancellationToken cancellationToken)
        {
            var job = await _db.LabelPrintJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);
            if (job is null)
                return new Result { IsSuccess = false, StatusCode = 404, Status = "Not Found", Message = "Label print not found." };

            var lines = JsonSerializer.Deserialize<List<LabelJobItem>>(job.ItemsJson, CreateLabelPrintJobCommandHandler.JsonOptions) ?? [];
            var ids = lines.Select(l => l.VariantId).Distinct().ToList();

            var variants = await _db.ProductVariants.AsNoTracking()
                .Where(v => ids.Contains(v.Id))
                .Select(v => new
                {
                    v.Id, v.ProductId, v.Product.ProductName, v.SKU, v.Barcode,
                    v.SellingPrice, v.IsSerialized, v.AttributesJson,
                })
                .ToDictionaryAsync(v => v.Id, cancellationToken);

            var items = lines
                .Where(l => variants.ContainsKey(l.VariantId))
                .Select(l =>
                {
                    var v = variants[l.VariantId];
                    return new LabelItemResponse(
                        v.Id, v.ProductId, v.ProductName, v.SKU, v.Barcode,
                        v.SellingPrice, v.IsSerialized, v.AttributesJson,
                        l.Quantity, l.SerialNumbers);
                })
                .ToList();

            return new Result
            {
                IsSuccess = true,
                StatusCode = 200,
                Status = "Success",
                Message = "Label print retrieved successfully",
                Data = new LabelPrintJobResponse(job.Id, job.CreatedAt, job.LabelTemplateId, job.TemplateName, job.TotalLabels, items)
            };
        }
    }

    public class LabelPrintJobEndpoints : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/get-label-print-jobs", async (IMediator mediator, int pageNumber = 1, int pageSize = 10) =>
            {
                var result = await mediator.Send(new GetLabelPrintJobsQuery(pageNumber, pageSize));
                return Results.Ok(result);
            }).WithTags("Barcodes").RequirePermission(Permissions.ProductsView);

            app.MapGet("/get-label-print-job/{id:int}", async (int id, IMediator mediator) =>
            {
                var result = await mediator.Send(new GetLabelPrintJobQuery(id));
                return Results.Ok(result);
            }).WithTags("Barcodes").RequirePermission(Permissions.ProductsView);
        }
    }
}
