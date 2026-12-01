using POSManager.Core.Enums;

namespace POSManager.Application.DTOs.Inventory;

public record AdjustStockRequest(
    StockMovementType Type,
    int Quantity,
    string? Note);
