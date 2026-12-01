
using Microsoft.EntityFrameworkCore;
using POSManager.Core.Entities;
using POSManager.Core.Interfaces;
using POSManager.Infrastructure.Persistence;

namespace POSManager.Infrastructure.Repositories;

public class ProductRepository(AppDbContext context) : IProductRepository
{
    public async Task<List<Product>> GetAllAsync()
    {
        return await context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .ToListAsync();
    }

    public async Task<Product?> GetByIdAsync(int id)
    {
        return await context.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<Product?> GetByBarcodeAsync(string barcode)
    {
        return await context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Barcode == barcode);
    }

    public async Task<List<Product>> SearchByNameAsync(string searchTerm)
    {
        return await context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Where(p => EF.Functions.Like(p.Name, $"%{searchTerm}%"))
            .ToListAsync();
    }

    public async Task<bool> BarcodeExistsAsync(
        string barcode,
        int? excludeProductId = null)
    {
        return await context.Products.AnyAsync(p =>
            p.Barcode == barcode &&
            (excludeProductId == null || p.Id != excludeProductId));
    }

    public async Task AddAsync(Product product)
    {
        await context.Products.AddAsync(product);
    }
    public async Task<bool> PLUExistsAsync(
    string plu,
    int? excludeProductId = null)
    {
        return await context.Products.AnyAsync(p =>
            p.PLU == plu &&
            (excludeProductId == null || p.Id != excludeProductId));
    }

    public void Update(Product product)
    {
        context.Products.Update(product);
    }

    public async Task SaveChangesAsync()
    {
        await context.SaveChangesAsync();
    }
}
