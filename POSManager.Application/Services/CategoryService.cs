using POSManager.Application.DTOs.Categories;
using POSManager.Core.Entities;
using POSManager.Core.Interfaces;

namespace POSManager.Application.Services;

public class CategoryService(ICategoryRepository categoryRepository)
{
    public async Task<List<CategoryResponse>> GetAllAsync() =>
        (await categoryRepository.GetAllAsync()).Select(MapToResponse).ToList();

    public async Task<CategoryResponse?> GetByIdAsync(int id)
    {
        var category = await categoryRepository.GetByIdAsync(id);
        return category is null ? null : MapToResponse(category);
    }

    public async Task<CategoryResponse> CreateAsync(CreateCategoryRequest request)
    {
        ValidateName(request.Name);
        var name = request.Name.Trim();
        if (await categoryRepository.NameExistsAsync(name))
            throw new ArgumentException("This category already exists.");

        var category = new Category { Name = name, Description = Normalize(request.Description) };
        await categoryRepository.AddAsync(category);
        await categoryRepository.SaveChangesAsync();
        return MapToResponse(category);
    }

    public async Task<CategoryResponse?> UpdateAsync(int id, UpdateCategoryRequest request)
    {
        var category = await categoryRepository.GetByIdAsync(id);
        if (category is null) return null;

        ValidateName(request.Name);
        var name = request.Name.Trim();
        if (await categoryRepository.NameExistsAsync(name, id))
            throw new ArgumentException("This category already exists.");

        category.Name = name;
        category.Description = Normalize(request.Description);
        categoryRepository.Update(category);
        await categoryRepository.SaveChangesAsync();
        return MapToResponse(category);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0) throw new ArgumentException("Category ID must be positive.");
        var category = await categoryRepository.GetByIdAsync(id);
        if (category is null) return false;

        if (await categoryRepository.HasProductsAsync(id))
            throw new InvalidOperationException("This category still contains products. Move or remove those products before deleting it.");

        categoryRepository.Delete(category);
        await categoryRepository.SaveChangesAsync();
        return true;
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Category name is required.");
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CategoryResponse MapToResponse(Category category) =>
        new(category.Id, category.Name, category.Description);
}