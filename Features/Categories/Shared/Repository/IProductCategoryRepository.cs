using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Categories.Shared.Dtos;
using Inventory_Management_System.Shared.Extensions.PaginationExtensions;
using Inventory_Management_System.Shared.Repository;

namespace Inventory_Management_System.Features.Categories.Shared.Repository
{
    public interface IProductCategoryRepository : IBaseRepository<ProductCategories>
    {
        Task<PagedResult<CategoryResponse>> GetAllPagedAsync(
            int pageNumber,
            int pageSize,
            string? search = null,
            CancellationToken cancellationToken = default
        );
    }
}
