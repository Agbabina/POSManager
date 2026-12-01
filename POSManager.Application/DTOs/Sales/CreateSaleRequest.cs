using POSManager.Core.Enums;

namespace POSManager.Application.DTOs.Sales;

public record CreateSaleRequest(
    List<CreateSaleItemRequest> Items,
    decimal DiscountAmount,
    List<CreatePaymentRequest> Payments);

public record CreateSaleItemRequest(int ProductId, int Quantity);

public record CreatePaymentRequest(
    PaymentMethod Method,
    decimal Amount,
    string? Reference);
