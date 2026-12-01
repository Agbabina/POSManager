using POSManager.Core.Enums;

namespace POSManager.Core.Entities;

public class StockMovement
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public StockMovementType Type { get; set; }
    public int QuantityChange { get; set; }
    public int PreviousQuantity { get; set; }
    public int NewQuantity { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
    public Product Product { get; set; } = null!;
}
