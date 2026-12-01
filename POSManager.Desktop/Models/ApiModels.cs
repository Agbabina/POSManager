using System.ComponentModel;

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

/// <summary>
/// A line in the current sale. Raises change notifications so the cart list
/// and totals update live without forcing the whole list to rebuild.
/// </summary>
public sealed class CartLine : INotifyPropertyChanged
{
    private int _quantity = 1;

    public int ProductId { get; init; }
    public string Name { get; init; } = "";
    public string? Barcode { get; init; }
    public decimal UnitPrice { get; init; }

    public int Quantity
    {
        get => _quantity;
        set
        {
            if (_quantity == value) return;
            _quantity = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Quantity)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LineTotal)));
        }
    }

    public decimal LineTotal => UnitPrice * Quantity;

    public event PropertyChangedEventHandler? PropertyChanged;
}
public sealed record ImportProductDraftDto(string Name, string? Barcode, string? PLU, decimal PurchasePrice, decimal SellingPrice, int QuantityInStock, string Category, bool IsQuickAccess);
public sealed record ImportRowResultDto(int Row, ImportProductDraftDto? Product, string? Error, string Status);
public sealed record ImportPreviewDto(string Token, string FileName, int Total, int Valid, int Invalid, int Duplicates, List<ImportRowResultDto> Rows);
public sealed record ImportBatchDto(string BatchId, string FileName, DateTime ImportedAt, int Created, int Skipped, List<int> ProductIds);
public sealed record ImportConfirmResultDto(string BatchId, int Created, int Skipped, List<int> ProductIds, List<string> Errors);
