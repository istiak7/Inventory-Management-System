using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Barcodes.Shared;
using Inventory_Management_System.Features.Categories.Shared.Repository;
using Inventory_Management_System.Features.Products.Shared.Dtos;
using Inventory_Management_System.Features.Products.Shared.Repository;
using Inventory_Management_System.Features.Realtime;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Repository;
using MediatR;

namespace Inventory_Management_System.Features.Products.Command.CreateProductVariant
{
    public class CreateProductVariantCommandHandler(
        IProductRepository _productRepository,
        IBaseRepository<ProductVariant> _variantRepository,
        IProductSubCategoryRepository _subCategoryRepository,
        AppDbContext _db,
        IMediator _mediator,
        ILogger<CreateProductVariantCommandHandler> _logger
    ) : IRequestHandler<CreateProductVariantCommand, Result>
    {
        public async Task<Result> Handle(CreateProductVariantCommand request, CancellationToken cancellationToken)
        {
            var product = await _productRepository.GetByIdAsync(request.ProductId, cancellationToken);
            if (product is null)
                return new Result { IsSuccess = false, StatusCode = 404, Status = "Not Found", Message = $"Product with id {request.ProductId} was not found." };

            var sku = request.SKU?.Trim();
            if (string.IsNullOrWhiteSpace(sku))
            {
                // SKU is optional: sub-category code of the product + product name, made unique.
                var subCategory = await _subCategoryRepository.GetByIdAsync(product.ProductSubCategoryId, cancellationToken);
                sku = await CatalogCodes.UniqueAsync(CatalogCodes.SkuBase(subCategory?.Code, product.ProductName), CatalogCodes.SkuMaxLength,
                    async s => await _variantRepository.GetAsync(v => v.SKU == s, asNoTracking: true, cancellationToken) is not null);
            }

            var existing = await _variantRepository.GetAsync(v => v.SKU == sku, asNoTracking: true, cancellationToken);
            if (existing is not null)
                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = $"A variant with SKU '{sku}' already exists." };

            // A typed barcode must be printable and not used by another product.
            var (barcode, barcodeError) = await BarcodeStore.CheckManualAsync(_db, request.Barcode, 0, cancellationToken);
            if (barcodeError is not null)
                return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = barcodeError };

            try
            {
                var variant = new ProductVariant
                {
                    ProductId = product.Id,
                    SKU = sku,
                    Barcode = barcode,
                    SellingPrice = request.SellingPrice,
                    IsSerialized = request.IsSerialized,
                    AttributesJson = string.IsNullOrWhiteSpace(request.AttributesJson) ? "{}" : request.AttributesJson,
                    Product = product,
                };

                await _variantRepository.AddAsync(variant, cancellationToken);
                await _variantRepository.SaveChangesAsync(cancellationToken);

                // No barcode typed: make one when Barcode Settings say so (needs the new id).
                await BarcodeStore.AutoAssignAsync(_db, variant, _logger, cancellationToken);

                await _mediator.Publish(new CatalogChanged(product.Id, variant.Id, "Created"), cancellationToken);

                var response = new ProductVariantResponse(
                    variant.Id, variant.ProductId, product.ProductName, variant.SKU, variant.Barcode,
                    variant.SellingPrice, variant.IsSerialized, variant.AttributesJson, variant.CreatedAt);

                return new Result { IsSuccess = true, StatusCode = 201, Status = "Success", Message = "Variant created successfully", Data = response };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating product variant");
                return new Result { IsSuccess = false, StatusCode = 500, Status = "Error", Message = "An error occurred while creating the variant." };
            }
        }
    }
}
