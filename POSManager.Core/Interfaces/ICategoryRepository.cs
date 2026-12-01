using POSManager.Core.Entities;

namespace POSManager.Core.Interfaces;

public interface ICategoryRepository
{
    Task<List<Category>> GetAllAsync();
    Task<Category?> GetByIdAsync(int id);
    Task<bool> ExistsAsync(int id);
    Task<bool> HasProductsAsync(int id);

    Task AddAsync(Category category);
    void Update(Category category);
    void Delete(Category category);
    Task<bool> NameExistsAsync(string name, int? excludeCategoryId = null);
    Task SaveChangesAsync();
}