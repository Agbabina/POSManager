namespace POSManager.Core.Entities;

public class Product
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Barcode { get; set; }

    public string? PLU { get; set; }

    public decimal PurchasePrice { get; set; }

    public decimal SellingPrice { get; set; }

    public int QuantityInStock { get; set; }

    public int CategoryId { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsQuickAccess { get; set; } = false;

    public Category Category { get; set; } = null!;
}