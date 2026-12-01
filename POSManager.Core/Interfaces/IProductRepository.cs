
using POSManager.Core.Entities;

namespace POSManager.Core.Interfaces;

public interface IProductRepository
{
    Task<List<Product>> GetAllAsync();
    Task<Product?> GetByIdAsync(int id);
    Task<Product?> GetByBarcodeAsync(string barcode);
    Task<List<Product>> SearchByNameAsync(string searchTerm);

    Task<bool> BarcodeExistsAsync(string barcode, int? excludeProductId = null);

    Task AddAsync(Product product);
    void Update(Product product);
    Task<bool> PLUExistsAsync(string plu, int? excludeProductId = null);
    Task SaveChangesAsync();
}
