using Microsoft.EntityFrameworkCore;
using POSManager.Core.Entities;
using POSManager.Core.Interfaces;
using POSManager.Infrastructure.Persistence;

namespace POSManager.Infrastructure.Repositories;

public class CategoryRepository(AppDbContext context) : ICategoryRepository
{
    public Task<List<Category>> GetAllAsync() =>
        context.Categories.AsNoTracking().ToListAsync();

    public Task<bool> NameExistsAsync(string name, int? excludeCategoryId = null) =>
        context.Categories.AnyAsync(c =>
            c.Name.ToLower() == name.ToLower() &&
            (excludeCategoryId == null || c.Id != excludeCategoryId));

    public Task<Category?> GetByIdAsync(int id) =>
        context.Categories.FirstOrDefaultAsync(c => c.Id == id);

    public Task<bool> ExistsAsync(int id) =>
        context.Categories.AnyAsync(c => c.Id == id);

    public Task<bool> HasProductsAsync(int id) =>
        context.Products.AnyAsync(p => p.CategoryId == id);

    public Task AddAsync(Category category) =>
        context.Categories.AddAsync(category).AsTask();

    public void Update(Category category) => context.Categories.Update(category);

    public void Delete(Category category) => context.Categories.Remove(category);

    public Task SaveChangesAsync() => context.SaveChangesAsync();
}