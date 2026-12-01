
namespace POSManager.Application.DTOs.Products;

public record ProductResponse(
    int Id,
    string Name,
    string? Barcode,
    string? PLU,
    decimal PurchasePrice,
    decimal SellingPrice,
    int QuantityInStock,
    int CategoryId,
    string CategoryName,
    bool IsActive
);
