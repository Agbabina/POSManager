namespace POSManager.Desktop.Models;

public sealed record ProductDto(int Id, string Name, string? Barcode, string? PLU, decimal PurchasePrice, decimal SellingPrice, int QuantityInStock, int CategoryId, string CategoryName, bool IsActive, bool IsQuickAccess);
public sealed record CategoryDto(int Id, string Name, string? Description);
public sealed record CreateProductDto(string Name, string? Barcode, string? PLU, decimal PurchasePrice, decimal SellingPrice, int QuantityInStock, int CategoryId, bool IsQuickAccess);
public sealed record UpdateProductDto(string Name, string? Barcode, string? PLU, decimal PurchasePrice, decimal SellingPrice, int QuantityInStock, int CategoryId, bool IsQuickAccess);
public sealed record CreateCategoryDto(string Name, string? Description);
public sealed record CreateSaleDto(List<CreateSaleItemDto> Items, decimal DiscountAmount, List<CreatePaymentDto> Payments);
public sealed record CreateSaleItemDto(int ProductId, int Quantity);
public sealed record CreatePaymentDto(int Method, decimal Amount, string? Reference);
public sealed record SaleDto(int Id, string ReceiptNumber, DateTime SoldAt, decimal Subtotal, decimal DiscountAmount, decimal TotalAmount, decimal AmountPaid, decimal Change, List<SaleItemDto> Items, List<PaymentDto> Payments);
public sealed record SaleItemDto(int ProductId, string ProductName, string? Barcode, int Quantity, decimal UnitPrice, decimal UnitCost, decimal LineTotal);
public sealed record PaymentDto(int Method, decimal Amount, string? Reference, DateTime PaidAt);
public sealed record AdjustStockDto(int Type, int Quantity, string? Note);
public sealed record StockMovementDto(int Id, int ProductId, string ProductName, int Type, int QuantityChange, int PreviousQuantity, int NewQuantity, string? Note, DateTime CreatedAt)
{
    public string TypeLabel => Type switch
    {
        1 => "Stock in",
        2 => "Stock out",
        3 => "Stock count",
        4 => "Sale",
        _ => "Other"
    };

    public string QuantityChangeLabel => QuantityChange > 0 ? $"+{QuantityChange}" : QuantityChange.ToString();
}
public sealed record LowStockDto(int ProductId, string ProductName, string? Barcode, int QuantityInStock, int Threshold);

public sealed class CartLine
{
    public int ProductId { get; init; }
    public string Name { get; init; } = "";
    public string? Barcode { get; init; }
    public decimal UnitPrice { get; init; }
    public int Quantity { get; set; } = 1;
    public decimal LineTotal => UnitPrice * Quantity;
}
