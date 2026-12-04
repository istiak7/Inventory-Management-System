using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Pos.Shared;
using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.Pos.Queries.GetPosSettings
{
    // The POS settings as the POS screen and the POS Settings page read them. Before an admin
    // has saved anything, the built-in defaults are returned (IsSaved = false).
    public sealed record GetPosSettingsQuery : IRequest<Result>;

    public class GetPosSettingsQueryHandler(AppDbContext _db) : IRequestHandler<GetPosSettingsQuery, Result>
    {
        public async Task<Result> Handle(GetPosSettingsQuery request, CancellationToken cancellationToken)
        {
            var settings = await PosSettingsReader.LoadAsync(_db, cancellationToken);

            return new Result
            {
                IsSuccess = true,
                StatusCode = 200,
                Status = "Success",
                Message = "POS settings retrieved successfully",
                Data = await PosSettingsReader.ToResponseAsync(_db, settings, cancellationToken)
            };
        }
    }

    public class GetPosSettingsEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet("/get-pos-settings", async (IMediator mediator) =>
            {
                var result = await mediator.Send(new GetPosSettingsQuery());
                return Results.Ok(result);
            }).WithTags("POS").RequirePermission(Permissions.SalesView);
        }
    }
}
