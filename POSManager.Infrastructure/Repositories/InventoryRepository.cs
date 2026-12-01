using Microsoft.EntityFrameworkCore;
using POSManager.Core.Entities;
using POSManager.Core.Interfaces;
using POSManager.Infrastructure.Persistence;

namespace POSManager.Infrastructure.Repositories;

public class InventoryRepository(AppDbContext context) : IInventoryRepository
{
    public Task<Product?> GetProductAsync(int productId) =>
        context.Products.FirstOrDefaultAsync(p => p.Id == productId);

    public async Task AddMovementAsync(StockMovement movement) =>
        await context.StockMovements.AddAsync(movement);

    public Task<List<StockMovement>> GetMovementsAsync(int? productId, DateTime? from, DateTime? to)
    {
        var query = context.StockMovements.AsNoTracking()
            .Include(m => m.Product).AsQueryable();

        if (productId.HasValue) query = query.Where(m => m.ProductId == productId.Value);
        if (from.HasValue) query = query.Where(m => m.CreatedAt >= from.Value);
        if (to.HasValue) query = query.Where(m => m.CreatedAt < to.Value);

        return query.OrderByDescending(m => m.CreatedAt).ToListAsync();
    }

    public Task<List<Product>> GetLowStockProductsAsync(int threshold) =>
        context.Products.AsNoTracking()
            .Where(p => p.IsActive && p.QuantityInStock <= threshold)
            .OrderBy(p => p.QuantityInStock)
            .ToListAsync();

    public Task SaveChangesAsync() => context.SaveChangesAsync();
}
