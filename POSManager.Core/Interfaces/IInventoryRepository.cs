using POSManager.Core.Entities;

namespace POSManager.Core.Interfaces;

public interface IInventoryRepository
{
    Task<Product?> GetProductAsync(int productId);
    Task AddMovementAsync(StockMovement movement);
    Task<List<StockMovement>> GetMovementsAsync(int? productId, DateTime? from, DateTime? to);
    Task<List<Product>> GetLowStockProductsAsync(int threshold);
    Task SaveChangesAsync();
}
