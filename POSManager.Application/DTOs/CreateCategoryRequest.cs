
namespace POSManager.Application.DTOs.Categories;

public record CreateCategoryRequest(
    string Name,
    string? Description
);
