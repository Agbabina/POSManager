
using POSManager.Application.DTOs.Products;
using POSManager.Core.Entities;
using POSManager.Core.Enums;
using POSManager.Core.Interfaces;

namespace POSManager.Application.Services;

public class ProductService(
    IProductRepository productRepository,
    ICategoryRepository categoryRepository,
    IInventoryRepository inventoryRepository)
{
    public async Task<List<ProductResponse>> GetAllAsync()
    {
        var products = await productRepository.GetAllAsync();

        return products.Select(MapToResponse).ToList();
    }

    public async Task<ProductResponse?> GetByIdAsync(int id)
    {
        var product = await productRepository.GetByIdAsync(id);

        return product is null ? null : MapToResponse(product);
    }

    public async Task<ProductResponse> CreateAsync(
        CreateProductRequest request)
    {
        ValidateProduct(
            request.Name,
            request.PurchasePrice,
            request.SellingPrice,
            request.QuantityInStock);

        await ValidateCategory(request.CategoryId);
        await ValidateIdentifiers(request.Barcode, request.PLU);

        var product = new Product
        {
            Name = request.Name.Trim(),
            Barcode = Normalize(request.Barcode),
            PLU = Normalize(request.PLU),
            PurchasePrice = request.PurchasePrice,
            SellingPrice = request.SellingPrice,
            QuantityInStock = request.QuantityInStock,
            CategoryId = request.CategoryId,
            IsActive = true,
            IsQuickAccess = request.IsQuickAccess
        };

        await productRepository.AddAsync(product);
        if (product.QuantityInStock > 0)
        {
            await inventoryRepository.AddMovementAsync(new StockMovement
            {
                Product = product,
                Type = StockMovementType.StockIn,
                QuantityChange = product.QuantityInStock,
                PreviousQuantity = 0,
                NewQuantity = product.QuantityInStock,
                Note = "Opening stock",
                CreatedAt = DateTime.UtcNow
            });
        }
        await productRepository.SaveChangesAsync();

        var savedProduct = await productRepository.GetByIdAsync(product.Id);

        return MapToResponse(savedProduct!);
    }

    public async Task<ProductResponse?> UpdateAsync(
        int id,
        UpdateProductRequest request)
    {
        var product = await productRepository.GetByIdAsync(id);

        if (product is null)
            return null;

        ValidateProduct(
            request.Name,
            request.PurchasePrice,
            request.SellingPrice,
            request.QuantityInStock);

        await ValidateCategory(request.CategoryId);
        await ValidateIdentifiers(request.Barcode, request.PLU, id);

        product.Name = request.Name.Trim();
        product.Barcode = Normalize(request.Barcode);
        product.PLU = Normalize(request.PLU);
        product.PurchasePrice = request.PurchasePrice;
        product.SellingPrice = request.SellingPrice;
        var previousStock = product.QuantityInStock;
        product.QuantityInStock = request.QuantityInStock;
        product.CategoryId = request.CategoryId;
        product.IsQuickAccess = request.IsQuickAccess;

        if (previousStock != product.QuantityInStock)
        {
            await inventoryRepository.AddMovementAsync(new StockMovement
            {
                Product = product,
                Type = StockMovementType.Adjustment,
                QuantityChange = product.QuantityInStock - previousStock,
                PreviousQuantity = previousStock,
                NewQuantity = product.QuantityInStock,
                Note = "Stock changed during product edit",
                CreatedAt = DateTime.UtcNow
            });
        }

        productRepository.Update(product);
        await productRepository.SaveChangesAsync();

        return MapToResponse(product);
    }

    public async Task<List<ProductResponse>> GetQuickAccessAsync()
    {
        var products = await productRepository.GetAllAsync();
        return products.Where(p => p.IsActive && p.IsQuickAccess)
            .Select(MapToResponse).ToList();
    }

    public async Task<bool> SetQuickAccessAsync(int id, bool enabled)
    {
        var product = await productRepository.GetByIdAsync(id);
        if (product is null) return false;
        product.IsQuickAccess = enabled;
        productRepository.Update(product);
        await productRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeactivateAsync(int id)
    {
        var product = await productRepository.GetByIdAsync(id);

        if (product is null)
            return false;

        product.IsActive = false;

        productRepository.Update(product);
        await productRepository.SaveChangesAsync();

        return true;
    }

    public async Task<ProductResponse?> GetByBarcodeAsync(string barcode)
    {
        var normalizedBarcode = Normalize(barcode);

        if (normalizedBarcode is null)
            return null;

        var product = await productRepository.GetByBarcodeAsync(normalizedBarcode);

        if (product is null || !product.IsActive)
            return null;

        return MapToResponse(product);
    }

    public async Task<List<ProductResponse>> SearchByNameAsync(string searchTerm)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
            return [];

        var products = await productRepository.SearchByNameAsync(searchTerm.Trim());

        return products
            .Where(p => p.IsActive)
            .Select(MapToResponse)
            .ToList();
    }

    private async Task ValidateCategory(int categoryId)
    {
        if (!await categoryRepository.ExistsAsync(categoryId))
            throw new ArgumentException("The selected category does not exist.");
    }

    private async Task ValidateIdentifiers(
        string? barcode,
        string? plu,
        int? excludeProductId = null)
    {
        var normalizedBarcode = Normalize(barcode);
        var normalizedPlu = Normalize(plu);

        if (normalizedBarcode is not null &&
            await productRepository.BarcodeExistsAsync(
                normalizedBarcode, excludeProductId))
        {
            throw new ArgumentException("This barcode is already registered.");
        }

        if (normalizedPlu is not null &&
            await productRepository.PLUExistsAsync(
                normalizedPlu, excludeProductId))
        {
            throw new ArgumentException("This PLU is already registered.");
        }
    }

    private static void ValidateProduct(
        string name,
        decimal purchasePrice,
        decimal sellingPrice,
        int quantity)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Product name is required.");

        if (purchasePrice < 0 || sellingPrice < 0)
            throw new ArgumentException("Prices cannot be negative.");

        if (quantity < 0)
            throw new ArgumentException("Stock quantity cannot be negative.");
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static ProductResponse MapToResponse(Product product)
    {
        return new ProductResponse(
            product.Id,
            product.Name,
            product.Barcode,
            product.PLU,
            product.PurchasePrice,
            product.SellingPrice,
            product.QuantityInStock,
            product.CategoryId,
            product.Category.Name,
            product.IsActive,
            product.IsQuickAccess
        );
    }
}
