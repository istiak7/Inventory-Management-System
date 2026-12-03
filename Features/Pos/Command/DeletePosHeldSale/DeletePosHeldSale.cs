using Inventory_Management_System.Database;
using Inventory_Management_System.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Inventory_Management_System.Features.Pos.Command.DeletePosHeldSale
{
    // Discards (cancels) a sale that was on hold. It was only a saved cart, so the row is
    // removed: there is no stock or money to put back.
    public sealed record DeletePosHeldSaleCommand(int Id) : IRequest<Result>;

    public class DeletePosHeldSaleHandler(
        AppDbContext _db,
        ICurrentUser _currentUser,
        ILogger<DeletePosHeldSaleHandler> _logger
    ) : IRequestHandler<DeletePosHeldSaleCommand, Result>
    {
        public async Task<Result> Handle(DeletePosHeldSaleCommand request, CancellationToken cancellationToken)
        {
            try
            {
                var held = await _db.PosHeldSales.FirstOrDefaultAsync(h => h.Id == request.Id, cancellationToken);

                // Staff may only discard held sales of their own warehouse; another warehouse's
                // row answers the same as one that does not exist.
                if (held == null || (_currentUser.BranchId is int userBranchId && held.BranchId != userBranchId))
                    return new Result { IsSuccess = false, StatusCode = 404, Status = "Error", Message = "This held sale was already completed or discarded." };

                _db.PosHeldSales.Remove(held);
                await _db.SaveChangesAsync(cancellationToken);

                return new Result { IsSuccess = true, StatusCode = 200, Status = "Success", Message = "Held sale discarded" };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error discarding held POS sale {Id}", request.Id);
                return new Result { IsSuccess = false, StatusCode = 500, Status = "Error", Message = "An error occurred while discarding the held sale." };
            }
        }
    }

    public class DeletePosHeldSaleEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapDelete("/delete-pos-held-sale/{id:int}", async (int id, IMediator mediator) =>
            {
                var result = await mediator.Send(new DeletePosHeldSaleCommand(id));
                return Results.Ok(result);
            }).WithTags("POS").RequirePermission(Permissions.SalesManage);
        }
    }
}
