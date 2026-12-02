namespace POSManager.Application.DTOs.Reports;

public record DailySalesPoint(string Date, int SaleCount, decimal Revenue, decimal Profit);

public record TopProductPoint(int ProductId, string ProductName, int UnitsSold, decimal Revenue, decimal Profit);

public record PaymentMixPoint(string Method, decimal Amount);

public record SalesSummaryResponse(
    DateTime From,
    DateTime To,
    int SaleCount,
    int UnitsSold,
    decimal Revenue,
    decimal Discounts,
    decimal CostOfGoods,
    decimal GrossProfit,
    decimal AverageSale,
    List<DailySalesPoint> Daily,
    List<TopProductPoint> TopProducts,
    List<PaymentMixPoint> PaymentMix);

public record CategoryValuePoint(
    string Category,
    int ProductCount,
    int Units,
    decimal CostValue,
    decimal RetailValue);

public record TopValueProductPoint(int ProductId, string ProductName, int Units, decimal RetailValue);

public record InventoryValuationResponse(
    int ActiveProducts,
    int OutOfStock,
    int Units,
    decimal CostValue,
    decimal RetailValue,
    decimal PotentialProfit,
    List<CategoryValuePoint> Categories,
    List<TopValueProductPoint> TopProducts);
