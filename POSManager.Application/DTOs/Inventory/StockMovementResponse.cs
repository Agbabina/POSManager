using POSManager.Core.Enums;

namespace POSManager.Application.DTOs.Inventory;

public record StockMovementResponse(
    int Id,
    int ProductId,
    string ProductName,
    StockMovementType Type,
    int QuantityChange,
    int PreviousQuantity,
    int NewQuantity,
    string? Note,
    DateTime CreatedAt);
