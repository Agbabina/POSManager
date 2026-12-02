using System.Globalization;
using POSManager.Application.DTOs.Reports;
using POSManager.Core.Interfaces;

namespace POSManager.Application.Services;

/// <summary>Read-only business reports: sales summary and stock valuation.</summary>
public class ReportService(ISaleRepository saleRepository, IProductRepository productRepository)
{
    public async Task<SalesSummaryResponse> GetSalesSummaryAsync(
        DateTime? from, DateTime? to, int offsetMinutes = 0)
    {
        if (offsetMinutes is < -840 or > 840)
            throw new ArgumentException("The time zone offset is out of range.");

        // "Days" are the person's local days: shift UTC by the offset to find which day a sale belongs to.
        var localNow = DateTime.UtcNow.AddMinutes(offsetMinutes);
        var end = TimeRange.ToUtc(to) ?? localNow.Date.AddDays(1).AddMinutes(-offsetMinutes);
        var start = TimeRange.ToUtc(from) ?? end.AddDays(-30);

        if (start >= end)
            throw new ArgumentException("The end date must be later than the start date.");

        if ((end - start).TotalDays > 366)
            throw new ArgumentException("Choose a date range of one year or less.");

        var sales = await saleRepository.GetAllAsync(start, end);

        var revenue = sales.Sum(s => s.TotalAmount);
        var discounts = sales.Sum(s => s.DiscountAmount);
        var costOfGoods = sales.Sum(s => s.Items.Sum(i => i.UnitCost * i.Quantity));
        var units = sales.Sum(s => s.Items.Sum(i => i.Quantity));

        var perDay = sales
            .GroupBy(s => s.SoldAt.AddMinutes(offsetMinutes).Date)
            .ToDictionary(g => g.Key, g => g.ToList());

        var daily = new List<DailySalesPoint>();
        var firstDay = start.AddMinutes(offsetMinutes).Date;
        var lastDay = end.AddMinutes(offsetMinutes).AddTicks(-1).Date;

        for (var day = firstDay; day <= lastDay; day = day.AddDays(1))
        {
            var label = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (!perDay.TryGetValue(day, out var daySales))
            {
                daily.Add(new DailySalesPoint(label, 0, 0m, 0m));
                continue;
            }

            var dayRevenue = daySales.Sum(s => s.TotalAmount);
            var dayCost = daySales.Sum(s => s.Items.Sum(i => i.UnitCost * i.Quantity));
            daily.Add(new DailySalesPoint(label, daySales.Count, dayRevenue, dayRevenue - dayCost));
        }

        var topProducts = sales
            .SelectMany(s => s.Items)
            .GroupBy(i => i.ProductId)
            .Select(g => new TopProductPoint(
                g.Key,
                g.Last().ProductName,
                g.Sum(i => i.Quantity),
                g.Sum(i => i.LineTotal),
                g.Sum(i => i.LineTotal - i.UnitCost * i.Quantity)))
            .OrderByDescending(p => p.Revenue)
            .Take(10)
            .ToList();

        // Change is handed back in cash, so it is taken off the cash total of each sale.
        var paymentTotals = new Dictionary<string, decimal>();
        foreach (var sale in sales)
        {
            foreach (var payment in sale.Payments)
            {
                var method = payment.Method.ToString();
                paymentTotals[method] = paymentTotals.GetValueOrDefault(method) + payment.Amount;
            }

            if (sale.Change > 0 && paymentTotals.ContainsKey("Cash"))
                paymentTotals["Cash"] = Math.Max(0m, paymentTotals["Cash"] - sale.Change);
        }

        var paymentMix = paymentTotals
            .Select(p => new PaymentMixPoint(p.Key, decimal.Round(p.Value, 2)))
            .OrderByDescending(p => p.Amount)
            .ToList();

        return new SalesSummaryResponse(
            start,
            end,
            sales.Count,
            units,
            decimal.Round(revenue, 2),
            decimal.Round(discounts, 2),
            decimal.Round(costOfGoods, 2),
            decimal.Round(revenue - costOfGoods, 2),
            sales.Count == 0 ? 0m : decimal.Round(revenue / sales.Count, 2),
            daily,
            topProducts,
            paymentMix);
    }

    public async Task<InventoryValuationResponse> GetInventoryValuationAsync()
    {
        var products = (await productRepository.GetAllAsync()).Where(p => p.IsActive).ToList();

        var costValue = products.Sum(p => p.PurchasePrice * p.QuantityInStock);
        var retailValue = products.Sum(p => p.SellingPrice * p.QuantityInStock);

        var categories = products
            .GroupBy(p => p.Category.Name)
            .Select(g => new CategoryValuePoint(
                g.Key,
                g.Count(),
                g.Sum(p => p.QuantityInStock),
                decimal.Round(g.Sum(p => p.PurchasePrice * p.QuantityInStock), 2),
                decimal.Round(g.Sum(p => p.SellingPrice * p.QuantityInStock), 2)))
            .OrderByDescending(c => c.RetailValue)
            .ToList();

        var top = products
            .Where(p => p.QuantityInStock > 0)
            .OrderByDescending(p => p.SellingPrice * p.QuantityInStock)
            .Take(10)
            .Select(p => new TopValueProductPoint(
                p.Id, p.Name, p.QuantityInStock, decimal.Round(p.SellingPrice * p.QuantityInStock, 2)))
            .ToList();

        return new InventoryValuationResponse(
            products.Count,
            products.Count(p => p.QuantityInStock == 0),
            products.Sum(p => p.QuantityInStock),
            decimal.Round(costValue, 2),
            decimal.Round(retailValue, 2),
            decimal.Round(retailValue - costValue, 2),
            categories,
            top);
    }
}
