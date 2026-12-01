using Microsoft.EntityFrameworkCore;
using POSManager.Core.Entities;
using POSManager.Core.Interfaces;
using POSManager.Infrastructure.Persistence;

namespace POSManager.Infrastructure.Repositories;

public class SaleRepository(AppDbContext context) : ISaleRepository
{
    public async Task<Sale> CreateAsync(Sale sale)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();

        var productIds = sale.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await context.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        foreach (var item in sale.Items)
        {
            if (!products.TryGetValue(item.ProductId, out var product) || !product.IsActive)
                throw new InvalidOperationException($"Product {item.ProductId} is unavailable.");

            if (product.QuantityInStock < item.Quantity)
                throw new InvalidOperationException(
                    $"Insufficient stock for {product.Name}. Available: {product.QuantityInStock}.");

            // Capture the current product details at the point of checkout.
            item.ProductName = product.Name;
            item.Barcode = product.Barcode;
            item.UnitPrice = product.SellingPrice;
            item.UnitCost = product.PurchasePrice;
            item.LineTotal = decimal.Round(item.UnitPrice * item.Quantity, 2);

            var previousQuantity = product.QuantityInStock;
            product.QuantityInStock -= item.Quantity;
            context.StockMovements.Add(new StockMovement
            {
                ProductId = product.Id,
                Type = POSManager.Core.Enums.StockMovementType.Sale,
                QuantityChange = -item.Quantity,
                PreviousQuantity = previousQuantity,
                NewQuantity = product.QuantityInStock,
                Note = $"Sale {sale.ReceiptNumber}",
                CreatedAt = sale.SoldAt
            });
        }

        sale.Subtotal = sale.Items.Sum(i => i.LineTotal);
        if (sale.DiscountAmount > sale.Subtotal)
            throw new InvalidOperationException("Discount cannot exceed the sale subtotal.");

        sale.TotalAmount = sale.Subtotal - sale.DiscountAmount;
        sale.AmountPaid = sale.Payments.Sum(p => p.Amount);
        if (sale.AmountPaid < sale.TotalAmount)
            throw new InvalidOperationException(
                $"Insufficient payment. Amount due: {sale.TotalAmount - sale.AmountPaid:0.00}.");

        sale.Change = sale.AmountPaid - sale.TotalAmount;

        context.Sales.Add(sale);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();

        return sale;
    }

    public Task<List<Sale>> GetAllAsync(DateTime? from, DateTime? to)
    {
        var query = context.Sales.AsNoTracking()
            .Include(s => s.Items)
            .Include(s => s.Payments)
            .AsQueryable();

        if (from.HasValue)
            query = query.Where(s => s.SoldAt >= from.Value);
        if (to.HasValue)
            query = query.Where(s => s.SoldAt < to.Value);

        return query.OrderByDescending(s => s.SoldAt).ToListAsync();
    }

    public Task<Sale?> GetByIdAsync(int id) =>
        context.Sales.AsNoTracking()
            .Include(s => s.Items)
            .Include(s => s.Payments)
            .FirstOrDefaultAsync(s => s.Id == id);

    public Task<Sale?> GetByReceiptNumberAsync(string receiptNumber) =>
        context.Sales.AsNoTracking()
            .Include(s => s.Items)
            .Include(s => s.Payments)
            .FirstOrDefaultAsync(s => s.ReceiptNumber == receiptNumber);
}
