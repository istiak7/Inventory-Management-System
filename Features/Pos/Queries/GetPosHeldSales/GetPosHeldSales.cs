using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Pos.Shared;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Pos.Queries.GetPosHeldSales
{
    // The sales on hold at one warehouse, newest first, each with its cart so the POS screen
    // can resume it without another request.
    public sealed record GetPosHeldSalesQuery(int BranchId) : IRequest<Result>;

    public sealed record PosHeldSaleResponse(
        int Id,
        int BranchId,
        string CustomerName,
        string Note,
        int ItemCount,
        decimal TotalAmount,
        DateTime HeldAt,
        string? HeldBy,
        PosCart Cart
    );

    public class GetPosHeldSalesQueryHandler(
        AppDbContext _db,
        ICurrentUser _currentUser
    ) : IRequestHandler<GetPosHeldSalesQuery, Result>
    {
        // A till never has more than a handful on hold; the cap only guards against a runaway list.
        private const int MaxHeldSales = 100;

        public async Task<Result> Handle(GetPosHeldSalesQuery request, CancellationToken cancellationToken)
        {
            // Staff see only their own warehouse's held sales.
            if (_currentUser.BranchId is int userBranchId && userBranchId != request.BranchId)
                return new Result { IsSuccess = false, StatusCode = 403, Status = "Forbidden", Message = "You can only work with your own branch." };

            var rows = await _db.PosHeldSales.AsNoTracking()
                .Where(h => h.BranchId == request.BranchId)
                .OrderByDescending(h => h.UpDatedAt)
                .Take(MaxHeldSales)
                .Select(h => new
                {
                    h.Id,
                    h.BranchId,
                    h.CustomerName,
                    h.Note,
                    h.ItemCount,
                    h.TotalAmount,
                    h.UpDatedAt,
                    HeldBy = _db.Users.Where(u => u.Id == h.CreatedById).Select(u => u.Name).FirstOrDefault(),
                    h.CartJson,
                })
                .ToListAsync(cancellationToken);

            var held = rows
                .Select(h => new PosHeldSaleResponse(
                    h.Id, h.BranchId, h.CustomerName, h.Note, h.ItemCount, h.TotalAmount,
                    h.UpDatedAt, h.HeldBy, PosCartJson.Deserialize(h.CartJson)))
                .ToList();

            return new Result
            {
                IsSuccess = true,
                StatusCode = 200,
                Status = "Success",
                Message = "Held sales retrieved successfully",
                Data = held
            };
        }
    }

    public class GetPosHeldSalesEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/get-pos-held-sales", async (IMediator mediator, int branchId) =>
            {
                var result = await mediator.Send(new GetPosHeldSalesQuery(branchId));
                return Results.Ok(result);
            }).WithTags("POS").RequirePermission(Permissions.SalesView);
        }
    }
}
