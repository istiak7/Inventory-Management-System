using Inventory_Management_System.Shared;
using MediatR;

namespace Inventory_Management_System.Features.SystemSetup.Queries.GetCompanySetting
{
    // BranchId null = the global default; a value = that branch (falls back to the default if not customized).
    public sealed record GetCompanySettingQuery(int? BranchId = null) : IRequest<Result>;
}
