
namespace POSManager.Application.DTOs.Categories;

public record CategoryResponse(
    int Id,
    string Name,
    string? Description
);
