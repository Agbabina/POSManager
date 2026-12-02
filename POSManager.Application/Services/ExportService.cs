using System.Globalization;
using System.Text;

namespace POSManager.Application.Services;

public sealed record ExportFile(string FileName, string ContentType, byte[] Content);

/// <summary>CSV exports that open cleanly in Excel and can be re-imported.</summary>
public class ExportService(ProductService productService, SaleService saleService)
{
    private const string CsvType = "text/csv; charset=utf-8";

    public async Task<ExportFile> ExportProductsAsync()
    {
        var rows = new List<string[]>
        {
            new[] { "Name", "Barcode", "PLU", "Cost", "Price", "Stock", "Category", "QuickAccess", "Active" }
        };

        var products = (await productService.GetAllAsync()).OrderBy(product => product.Name).ToList();

        foreach (var p in products)
        {
            rows.Add(
            [
                Text(p.Name), Text(p.Barcode), Text(p.PLU),
                Money(p.PurchasePrice), Money(p.SellingPrice),
                p.QuantityInStock.ToString(CultureInfo.InvariantCulture),
                Text(p.CategoryName),
                p.IsQuickAccess ? "yes" : "no",
                p.IsActive ? "yes" : "no"
            ]);
        }

        return new ExportFile($"products-{DateTime.UtcNow:yyyyMMdd}.csv", CsvType, ToCsv(rows));
    }

    public async Task<ExportFile> ExportSalesAsync(DateTime? from, DateTime? to)
    {
        var sales = await saleService.GetAllAsync(TimeRange.ToUtc(from), TimeRange.ToUtc(to));

        var rows = new List<string[]>
        {
            new[] { "Receipt", "SoldAtUtc", "Product", "Barcode", "Quantity", "UnitPrice", "LineTotal", "SaleDiscount", "SaleTotal" }
        };

        foreach (var sale in sales)
        {
            foreach (var item in sale.Items)
            {
                rows.Add(
                [
                    Text(sale.ReceiptNumber),
                    sale.SoldAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    Text(item.ProductName), Text(item.Barcode),
                    item.Quantity.ToString(CultureInfo.InvariantCulture),
                    Money(item.UnitPrice), Money(item.LineTotal),
                    Money(sale.DiscountAmount), Money(sale.TotalAmount)
                ]);
            }
        }

        return new ExportFile($"sales-{DateTime.UtcNow:yyyyMMdd}.csv", CsvType, ToCsv(rows));
    }

    /// <summary>An example file people can fill in and upload on the import page.</summary>
    public ExportFile ImportTemplate()
    {
        var rows = new List<string[]>
        {
            new[] { "Name", "Barcode", "PLU", "Cost", "Price", "Stock", "Category", "QuickAccess" },
            new[] { "Cola 50cl", "5449000000996", "12", "220.00", "300.00", "24", "Drinks", "yes" },
            new[] { "Sugar 1kg", "6001234567890", "", "800.00", "1000.00", "10", "Groceries", "no" }
        };

        return new ExportFile("posmanager-import-template.csv", CsvType, ToCsv(rows));
    }

    // ---------------------------------------------------------------- helpers

    private static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Stops spreadsheet programs treating text such as "=1+1" as a formula.</summary>
    private static string Text(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
    }

    private static byte[] ToCsv(IEnumerable<string[]> rows)
    {
        var builder = new StringBuilder();

        foreach (var row in rows)
            builder.Append(string.Join(",", row.Select(Quote))).Append("\r\n");

        // A BOM lets Excel detect UTF-8, so symbols such as ₦ survive.
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(builder.ToString());
        return [.. preamble, .. body];
    }

    private static string Quote(string value) =>
        value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
}
