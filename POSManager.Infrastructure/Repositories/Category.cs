
using Microsoft.EntityFrameworkCore;
using POSManager.Core.Entities;
using POSManager.Core.Interfaces;
using POSManager.Infrastructure.Persistence;

namespace POSManager.Infrastructure.Repositories;

public class CategoryRepository(AppDbContext context) : ICategoryRepository
{
    public async Task<List<Category>> GetAllAsync()
    {
        return await context.Categories
            .AsNoTracking()
            .ToListAsync();
    }
    public async Task<bool> NameExistsAsync(
    string name,
    int? excludeCategoryId = null)
    {
        return await context.Categories.AnyAsync(c =>
            c.Name.ToLower() == name.ToLower() &&
            (excludeCategoryId == null || c.Id != excludeCategoryId));
    }

    public async Task<Category?> GetByIdAsync(int id)
    {
        return await context.Categories
            .FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task<bool> ExistsAsync(int id)
    {
        return await context.Categories
            .AnyAsync(c => c.Id == id);
    }

    public async Task AddAsync(Category category)
    {
        await context.Categories.AddAsync(category);
    }

    public void Update(Category category)
    {
        context.Categories.Update(category);
    }

    public async Task SaveChangesAsync()
    {
        await context.SaveChangesAsync();
    }
}
