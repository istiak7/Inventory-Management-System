using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Barcodes.Shared;
using Inventory_Management_System.Features.Brands.Shared.Repository;
using Inventory_Management_System.Features.Categories.Shared.Repository;
using Inventory_Management_System.Features.Products.Shared.Repository;
using Inventory_Management_System.Features.Realtime;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Repository;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Inventory_Management_System.Database;
using static Inventory_Management_System.Entities.Common.EntityConstant;

namespace Inventory_Management_System.Features.Products.Command.CreateProduct
{
    public class CreateProductCommandHandler(
        IProductRepository _productRepository,
        IBaseRepository<ProductVariant> _variantRepository,
        IProductSubCategoryRepository _subCategoryRepository,
        IBrandRepository _brandRepository,
        AppDbContext _db,
        IMediator _mediator,
        ILogger<CreateProductCommandHandler> _logger
    ) : IRequestHandler<CreateProductCommand, Result>
    {
        public async Task<Result> Handle(CreateProductCommand request, CancellationToken cancellationToken)
        {
            var subCategory = await _subCategoryRepository.GetByIdAsync(request.ProductSubCategoryId, cancellationToken);
            if (subCategory is null)
                return new Result { IsSuccess = false, StatusCode = 404, Status = "Not Found", Message = $"Sub-category with id {request.ProductSubCategoryId} was not found." };

            var brand = await _brandRepository.GetByIdAsync(request.BrandId, cancellationToken);
            if (brand is null)
                return new Result { IsSuccess = false, StatusCode = 404, Status = "Not Found", Message = $"Brand with id {request.BrandId} was not found." };

            // The unit must exist and be Active: inactive units stay on old products only.
            var unit = await _db.UnitOfMeasures.AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.UnitOfMeasureId, cancellationToken);
            if (unit is null)
                return new Result { IsSuccess = false, StatusCode = 404, Status = "Not Found", Message = $"Unit of measurement with id {request.UnitOfMeasureId} was not found." };
            if (unit.IsActive != (int)EntityStatus.Active)
                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"Unit of measurement '{unit.Name}' is inactive and cannot be used for a new product." };

            // SKU is optional: built from the sub-category code + product name (made unique) when not sent.
            var sku = string.IsNullOrWhiteSpace(request.SKU)
                ? await CatalogCodes.UniqueAsync(CatalogCodes.SkuBase(subCategory.Code, request.ProductName), CatalogCodes.SkuMaxLength,
                    async s => await _variantRepository.GetAsync(v => v.SKU == s, asNoTracking: true, cancellationToken) is not null)
                : request.SKU.Trim();
            var existing = await _variantRepository.GetAsync(v => v.SKU == sku, asNoTracking: true, cancellationToken);
            if (existing is not null)
                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"A variant with SKU '{sku}' already exists." };

            // A typed barcode must be printable and not used by another product.
            var (barcode, barcodeError) = await BarcodeStore.CheckManualAsync(_db, request.Barcode, 0, cancellationToken);
            if (barcodeError is not null)
                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = barcodeError };

            try
            {
                var product = new Product
                {
                    ProductName = request.ProductName,
                    ProductDescription = request.ProductDescription ?? string.Empty,
                    ProductImageUrl = request.ProductImageUrl ?? string.Empty,
                    IsReturnable = request.IsReturnable,
                    Warranty = string.IsNullOrWhiteSpace(request.Warranty) ? null : request.Warranty.Trim(),
                    ProductSubCategoryId = request.ProductSubCategoryId,
                    ProductSubCategories = subCategory,
                    BrandId = request.BrandId,
                    Brand = brand,
                    UnitOfMeasureId = unit.Id,
                    CreatedAt = DateTime.UtcNow
                };

                var variant = new ProductVariant
                {
                    SKU = sku,
                    Barcode = barcode,
                    SellingPrice = request.SellingPrice,
                    IsSerialized = request.IsSerialized,
                    AttributesJson = string.IsNullOrWhiteSpace(request.AttributesJson) ? "{}" : request.AttributesJson,
                    Product = product,
                };
                product.ProductVariants.Add(variant);

                await _productRepository.AddAsync(product, cancellationToken);
                await _productRepository.SaveChangesAsync(cancellationToken);

                // No barcode typed: make one when Barcode Settings say so (needs the new id).
                await BarcodeStore.AutoAssignAsync(_db, variant, _logger, cancellationToken);

                await _mediator.Publish(new CatalogChanged(product.Id, null, "Created"), cancellationToken);

                return new Result { IsSuccess = true, StatusCode = 201, Status = "Success", Message = "Product created successfully", Data = new { product.Id, VariantId = variant.Id, variant.Barcode } };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating product");
                return new Result { IsSuccess = false, StatusCode = 500, Status = "Error", Message = "An error occurred while creating the product." };
            }
        }
    }
}
