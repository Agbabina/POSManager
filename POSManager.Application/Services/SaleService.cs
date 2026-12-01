using POSManager.Application.DTOs.Sales;
using POSManager.Core.Entities;
using POSManager.Core.Interfaces;

namespace POSManager.Application.Services;

public class SaleService(ISaleRepository saleRepository)
{
    public async Task<SaleResponse> CheckoutAsync(CreateSaleRequest request)
    {
        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException("A sale must contain at least one item.");

        if (request.Items.Any(i => i.ProductId <= 0 || i.Quantity <= 0))
            throw new ArgumentException("Every sale item must have a valid product and quantity.");

        if (request.Items.GroupBy(i => i.ProductId).Any(g => g.Count() > 1))
            throw new ArgumentException("A product can only appear once in the checkout request.");

        if (request.DiscountAmount < 0)
            throw new ArgumentException("Discount cannot be negative.");

        if (request.Payments is null || request.Payments.Count == 0)
            throw new ArgumentException("At least one payment is required.");

        if (request.Payments.Any(p => p.Amount <= 0))
            throw new ArgumentException("Payment amounts must be greater than zero.");

        if (request.Payments.Any(p => !Enum.IsDefined(p.Method)))
            throw new ArgumentException("A payment method is invalid.");

        var now = DateTime.UtcNow;
        var sale = new Sale
        {
            ReceiptNumber = $"POS-{now:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..30],
            SoldAt = now,
            DiscountAmount = decimal.Round(request.DiscountAmount, 2),
            Items = request.Items.Select(i => new SaleItem
            {
                ProductId = i.ProductId,
                Quantity = i.Quantity
            }).ToList(),
            Payments = request.Payments.Select(p => new Payment
            {
                Method = p.Method,
                Amount = decimal.Round(p.Amount, 2),
                Reference = string.IsNullOrWhiteSpace(p.Reference) ? null : p.Reference.Trim(),
                PaidAt = now
            }).ToList()
        };

        // The repository owns the transaction and authoritative stock/price checks.
        return Map(await saleRepository.CreateAsync(sale));
    }

    public async Task<List<SaleResponse>> GetAllAsync(DateTime? from, DateTime? to)
    {
        ValidateDateRange(from, to);
        return (await saleRepository.GetAllAsync(from, to)).Select(Map).ToList();
    }

    public async Task<SaleResponse?> GetByIdAsync(int id)
    {
        if (id <= 0) throw new ArgumentException("Sale ID must be positive.");
        var sale = await saleRepository.GetByIdAsync(id);
        return sale is null ? null : Map(sale);
    }

    public async Task<SaleResponse?> GetByReceiptNumberAsync(string receiptNumber)
    {
        if (string.IsNullOrWhiteSpace(receiptNumber))
            throw new ArgumentException("Receipt number is required.");
        var sale = await saleRepository.GetByReceiptNumberAsync(receiptNumber.Trim());
        return sale is null ? null : Map(sale);
    }

    private static void ValidateDateRange(DateTime? from, DateTime? to)
    {
        if (from.HasValue && to.HasValue && from.Value >= to.Value)
            throw new ArgumentException("The end date must be later than the start date.");
    }

    private static SaleResponse Map(Sale sale) => new(
        sale.Id, sale.ReceiptNumber, sale.SoldAt, sale.Subtotal,
        sale.DiscountAmount, sale.TotalAmount, sale.AmountPaid, sale.Change,
        sale.Items.Select(i => new SaleItemResponse(
            i.ProductId, i.ProductName, i.Barcode, i.Quantity,
            i.UnitPrice, i.UnitCost, i.LineTotal)).ToList(),
        sale.Payments.Select(p => new PaymentResponse(
            p.Method, p.Amount, p.Reference, p.PaidAt)).ToList());
}
