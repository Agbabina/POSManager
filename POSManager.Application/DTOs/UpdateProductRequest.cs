namespace POSManager.Application.DTOs.Products;

public record UpdateProductRequest(
    string Name, string? Barcode, string? PLU,
    decimal PurchasePrice, decimal SellingPrice,
    int QuantityInStock, int CategoryId,
    bool IsQuickAccess = false);
