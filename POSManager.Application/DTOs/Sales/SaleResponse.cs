using POSManager.Core.Enums;

namespace POSManager.Application.DTOs.Sales;

public record SaleResponse(
    int Id,
    string ReceiptNumber,
    DateTime SoldAt,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TotalAmount,
    decimal AmountPaid,
    decimal Change,
    List<SaleItemResponse> Items,
    List<PaymentResponse> Payments);

public record SaleItemResponse(
    int ProductId,
    string ProductName,
    string? Barcode,
    int Quantity,
    decimal UnitPrice,
    decimal UnitCost,
    decimal LineTotal);

public record PaymentResponse(
    PaymentMethod Method,
    decimal Amount,
    string? Reference,
    DateTime PaidAt);
