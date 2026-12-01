using POSManager.Application.DTOs.Inventory;
using POSManager.Core.Entities;
using POSManager.Core.Enums;
using POSManager.Core.Interfaces;

namespace POSManager.Application.Services;

public class InventoryService(IInventoryRepository repository)
{
    public async Task<StockMovementResponse> AdjustStockAsync(int productId, AdjustStockRequest request)
    {
        if (productId <= 0) throw new ArgumentException("Product ID must be positive.");
        if (request.Quantity <= 0) throw new ArgumentException("Quantity must be greater than zero.");
        if (!Enum.IsDefined(request.Type) || request.Type == StockMovementType.Sale)
            throw new ArgumentException("Choose StockIn, StockOut or Adjustment.");

        var product = await repository.GetProductAsync(productId)
            ?? throw new KeyNotFoundException("Product was not found.");

        var previous = product.QuantityInStock;
        var next = request.Type switch
        {
            StockMovementType.StockIn => checked(previous + request.Quantity),
            StockMovementType.StockOut => previous - request.Quantity,
            StockMovementType.Adjustment => request.Quantity,
            _ => previous
        };

        if (next < 0) throw new InvalidOperationException("Stock cannot become negative.");

        var change = next - previous;
        if (change == 0)
            throw new ArgumentException("Stock is already at the requested quantity.");

        product.QuantityInStock = next;
        var movement = new StockMovement
        {
            ProductId = product.Id,
            Type = request.Type,
            QuantityChange = change,
            PreviousQuantity = previous,
            NewQuantity = next,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await repository.AddMovementAsync(movement);
        await repository.SaveChangesAsync();

        return Map(movement, product.Name);
    }

    public async Task<List<StockMovementResponse>> GetMovementsAsync(int? productId, DateTime? from, DateTime? to)
    {
        if (productId is <= 0) throw new ArgumentException("Product ID must be positive.");
        if (from.HasValue && to.HasValue && from >= to)
            throw new ArgumentException("The end date must be later than the start date.");

        var movements = await repository.GetMovementsAsync(productId, from, to);
        return movements.Select(m => Map(m, m.Product.Name)).ToList();
    }

    public async Task<List<LowStockProductResponse>> GetLowStockAsync(int threshold)
    {
        if (threshold < 0) throw new ArgumentException("Threshold cannot be negative.");
        var products = await repository.GetLowStockProductsAsync(threshold);
        return products.Select(p => new LowStockProductResponse(
            p.Id, p.Name, p.Barcode, p.QuantityInStock, threshold)).ToList();
    }

    private static StockMovementResponse Map(StockMovement m, string productName) =>
        new(m.Id, m.ProductId, productName, m.Type, m.QuantityChange,
            m.PreviousQuantity, m.NewQuantity, m.Note, m.CreatedAt);
}

public record LowStockProductResponse(
    int ProductId, string ProductName, string? Barcode, int QuantityInStock, int Threshold);
