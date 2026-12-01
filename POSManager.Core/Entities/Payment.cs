using POSManager.Core.Enums;

namespace POSManager.Core.Entities;

public class Payment
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public DateTime PaidAt { get; set; }

    public Sale Sale { get; set; } = null!;
}
