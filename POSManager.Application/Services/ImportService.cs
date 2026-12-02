using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using POSManager.Application.DTOs.Categories;
using POSManager.Application.DTOs.Import;
using POSManager.Application.DTOs.Products;
using POSManager.Application.Import;

namespace POSManager.Application.Services;

/// <summary>
/// Imports products from CSV, Excel, Word and PDF files in two steps:
/// <see cref="PreviewAsync"/> reads and validates the file without saving anything, and
/// <see cref="CommitAsync"/> applies the rows the person approved.
/// </summary>
public partial class ImportService(
    ProductService productService,
    CategoryService categoryService)
{
    public const string StatusNew = "New";
    public const string StatusUpdate = "Update";
    public const string StatusError = "Error";

    private const string DefaultCategory = "General";

    private static readonly Dictionary<string, string> HeaderAliases = BuildAliases();

    private static readonly Dictionary<string, string> FieldLabels = new()
    {
        ["name"] = "Name",
        ["barcode"] = "Barcode",
        ["plu"] = "PLU",
        ["cost"] = "Cost price",
        ["price"] = "Selling price",
        ["stock"] = "Stock",
        ["category"] = "Category",
        ["quick"] = "Quick access"
    };

    // ---------------------------------------------------------------- preview

    public async Task<ImportPreviewResponse> PreviewAsync(string fileName, byte[] content)
    {
        if (content is null || content.Length == 0)
            throw new ArgumentException("The uploaded file is empty.");

        if (content.Length > TableReader.MaxFileBytes)
            throw new ArgumentException("The file is larger than 10 MB.");

        var table = TableReader.Read(fileName, content);
        var mapped = MapRows(table);
        var analysis = await AnalyzeAsync(mapped.Rows);

        var rows = analysis.Rows.Select(r => new ImportPreviewRow(
            r.Input.RowNumber,
            r.Name,
            r.Barcode,
            r.Plu,
            r.Input.PurchasePrice,
            r.Input.SellingPrice,
            r.Input.QuantityInStock,
            r.Category ?? r.Match?.CategoryName ?? DefaultCategory,
            r.Input.IsQuickAccess,
            r.Status,
            r.Match?.Name,
            r.Errors)).ToList();

        var summary = new ImportSummary(
            rows.Count,
            rows.Count(r => r.Status == StatusNew),
            rows.Count(r => r.Status == StatusUpdate),
            rows.Count(r => r.Status == StatusError),
            analysis.NewCategories.Count);

        return new ImportPreviewResponse(
            Path.GetFileName(fileName),
            table.Format,
            mapped.ColumnMap,
            rows,
            summary,
            mapped.Warnings);
    }

    // ----------------------------------------------------------------- commit

    public async Task<ImportCommitResponse> CommitAsync(ImportCommitRequest request)
    {
        if (request.Rows is null || request.Rows.Count == 0)
            throw new ArgumentException("There are no rows to import.");

        if (request.Rows.Count > TableReader.MaxRows)
            throw new ArgumentException($"An import can contain at most {TableReader.MaxRows:N0} rows.");

        if (!Enum.IsDefined(request.StockMode))
            throw new ArgumentException("Choose whether imported stock should be added or replace the current stock.");

        // Never trust the client: validate and match everything again.
        var analysis = await AnalyzeAsync(request.Rows.Select(r => new RawRow(r, [])).ToList());

        var categories = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var category in await categoryService.GetAllAsync())
            categories.TryAdd(category.Name, category.Id);

        var results = new List<ImportRowResult>();
        var created = 0;
        var updated = 0;
        var failed = 0;
        var categoriesCreated = 0;

        for (var index = 0; index < analysis.Rows.Count; index++)
        {
            var row = analysis.Rows[index];

            if (row.Errors.Count > 0)
            {
                failed++;
                results.Add(new ImportRowResult(row.Input.RowNumber, row.Name, "Skipped", string.Join(" ", row.Errors)));
                continue;
            }

            try
            {
                int? categoryId = null;
                var categoryName = row.Category ?? (row.Match is null ? DefaultCategory : null);

                if (categoryName is not null)
                {
                    if (!categories.TryGetValue(categoryName, out var existingId))
                    {
                        var newCategory = await categoryService.CreateAsync(
                            new CreateCategoryRequest(categoryName, null));
                        existingId = newCategory.Id;
                        categories[categoryName] = existingId;
                        categoriesCreated++;
                    }
                    categoryId = existingId;
                }

                if (row.Match is null)
                {
                    await productService.CreateAsync(new CreateProductRequest(
                        row.Name,
                        row.Barcode,
                        row.Plu,
                        row.Input.PurchasePrice ?? 0m,
                        row.Input.SellingPrice!.Value,
                        row.Input.QuantityInStock ?? 0,
                        categoryId!.Value,
                        row.Input.IsQuickAccess ?? false));

                    created++;
                    results.Add(new ImportRowResult(row.Input.RowNumber, row.Name, "Created", null));
                }
                else
                {
                    var existing = row.Match;
                    var quantity = request.StockMode == ImportStockMode.Replace
                        ? row.Input.QuantityInStock ?? existing.QuantityInStock
                        : checked(existing.QuantityInStock + (row.Input.QuantityInStock ?? 0));

                    var saved = await productService.UpdateAsync(existing.Id, new UpdateProductRequest(
                        row.Name,
                        row.Barcode ?? existing.Barcode,
                        row.Plu ?? existing.PLU,
                        row.Input.PurchasePrice ?? existing.PurchasePrice,
                        row.Input.SellingPrice ?? existing.SellingPrice,
                        quantity,
                        categoryId ?? existing.CategoryId,
                        row.Input.IsQuickAccess ?? existing.IsQuickAccess));

                    if (saved is null)
                    {
                        failed++;
                        results.Add(new ImportRowResult(row.Input.RowNumber, row.Name, "Failed", "The product no longer exists."));
                    }
                    else
                    {
                        updated++;
                        results.Add(new ImportRowResult(row.Input.RowNumber, row.Name, "Updated", null));
                    }
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException)
            {
                failed++;
                results.Add(new ImportRowResult(row.Input.RowNumber, row.Name, "Failed", ex.Message));
            }
            catch (Exception ex)
            {
                // Something unexpected (for example a database error). Stop here, because the
                // database context may be in a bad state, and report what was and was not done.
                failed++;
                results.Add(new ImportRowResult(row.Input.RowNumber, row.Name, "Failed", "Unexpected error: " + ex.Message));

                for (var rest = index + 1; rest < analysis.Rows.Count; rest++)
                {
                    var skipped = analysis.Rows[rest];
                    results.Add(new ImportRowResult(skipped.Input.RowNumber, skipped.Name, "Not attempted",
                        "Import stopped after an unexpected error."));
                }
                break;
            }
        }

        return new ImportCommitResponse(created, updated, failed, categoriesCreated, results);
    }

    // --------------------------------------------------------------- analysis

    private sealed record RawRow(ImportRowInput Input, List<string> ParseErrors);

    private sealed class AnalyzedRow
    {
        public required ImportRowInput Input { get; init; }
        public required string Name { get; init; }
        public string? Barcode { get; init; }
        public string? Plu { get; init; }
        public string? Category { get; init; }
        public ProductResponse? Match { get; init; }
        public required List<string> Errors { get; init; }
        public string Status => Errors.Count > 0 ? StatusError : Match is null ? StatusNew : StatusUpdate;
    }

    private sealed record Analysis(List<AnalyzedRow> Rows, HashSet<string> NewCategories);

    private async Task<Analysis> AnalyzeAsync(List<RawRow> rawRows)
    {
        var products = await productService.GetAllAsync();
        var categories = await categoryService.GetAllAsync();

        var byBarcode = new Dictionary<string, ProductResponse>(StringComparer.OrdinalIgnoreCase);
        var byPlu = new Dictionary<string, ProductResponse>(StringComparer.OrdinalIgnoreCase);
        var byName = new Dictionary<string, ProductResponse>(StringComparer.OrdinalIgnoreCase);

        // Active products first, so a name that exists twice matches the live one.
        foreach (var product in products.OrderByDescending(p => p.IsActive))
        {
            if (product.Barcode is not null) byBarcode.TryAdd(product.Barcode, product);
            if (product.PLU is not null) byPlu.TryAdd(product.PLU, product);
            byName.TryAdd(product.Name.Trim(), product);
        }

        var knownCategories = new HashSet<string>(categories.Select(c => c.Name), StringComparer.OrdinalIgnoreCase);
        var newCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var seenBarcodes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var seenPlus = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var seenNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var updatedProductIds = new HashSet<int>();

        var rows = new List<AnalyzedRow>();

        foreach (var raw in rawRows)
        {
            var input = raw.Input;
            var errors = new List<string>(raw.ParseErrors);

            var name = Clean(input.Name) ?? string.Empty;
            var barcode = CleanCode(input.Barcode);
            var plu = CleanCode(input.PLU);
            var category = Clean(input.CategoryName);

            if (name.Length == 0) errors.Add("Name is required.");
            else if (name.Length > 200) errors.Add("Name is longer than 200 characters.");
            if (barcode is { Length: > 100 }) errors.Add("Barcode is longer than 100 characters.");
            if (plu is { Length: > 50 }) errors.Add("PLU is longer than 50 characters.");
            if (category is { Length: > 100 }) errors.Add("Category is longer than 100 characters.");
            if (input.PurchasePrice < 0 || input.SellingPrice < 0) errors.Add("Prices cannot be negative.");
            if (input.QuantityInStock < 0) errors.Add("Stock cannot be negative.");

            // Find the existing product this row refers to: barcode, then PLU, then name.
            ProductResponse? byBarcodeMatch = null;
            ProductResponse? byPluMatch = null;
            if (barcode is not null) byBarcode.TryGetValue(barcode, out byBarcodeMatch);
            if (plu is not null) byPlu.TryGetValue(plu, out byPluMatch);

            if (byBarcodeMatch is not null && byPluMatch is not null && byBarcodeMatch.Id != byPluMatch.Id)
                errors.Add($"The barcode belongs to '{byBarcodeMatch.Name}' but the PLU belongs to '{byPluMatch.Name}'.");

            var match = byBarcodeMatch ?? byPluMatch;
            if (match is null && name.Length > 0 && byName.TryGetValue(name, out var nameMatch))
                match = nameMatch;

            if (match is not null)
            {
                if (!match.IsActive)
                    errors.Add($"This matches '{match.Name}', which is inactive. Reactivate or rename it before importing.");
                else if (!updatedProductIds.Add(match.Id))
                    errors.Add($"'{match.Name}' is already updated by an earlier row in this file.");
            }
            else if (input.SellingPrice is null)
            {
                errors.Add("Selling price is required for new products.");
            }

            // Duplicates inside the file itself.
            if (barcode is not null && !seenBarcodes.TryAdd(barcode, input.RowNumber))
                errors.Add($"This barcode already appears on row {seenBarcodes[barcode]}.");
            if (plu is not null && !seenPlus.TryAdd(plu, input.RowNumber))
                errors.Add($"This PLU already appears on row {seenPlus[plu]}.");
            if (barcode is null && plu is null && name.Length > 0 && !seenNames.TryAdd(name, input.RowNumber))
                errors.Add($"This product name already appears on row {seenNames[name]}.");

            if (errors.Count == 0)
            {
                var categoryName = category ?? (match is null ? DefaultCategory : null);
                if (categoryName is not null && !knownCategories.Contains(categoryName))
                    newCategories.Add(categoryName);
            }

            rows.Add(new AnalyzedRow
            {
                Input = input,
                Name = name,
                Barcode = barcode,
                Plu = plu,
                Category = category,
                Match = match,
                Errors = errors
            });
        }

        return new Analysis(rows, newCategories);
    }

    // ---------------------------------------------------------- column mapping

    private sealed record MappedTable(
        Dictionary<string, string> ColumnMap,
        List<RawRow> Rows,
        List<string> Warnings);

    private static MappedTable MapRows(ParsedTable table)
    {
        var rows = table.Rows;
        var warnings = new List<string>();

        var headerIndex = -1;
        Dictionary<string, int> columns = [];

        for (var i = 0; i < Math.Min(rows.Count, 10); i++)
        {
            var found = DetectColumns(rows[i].Cells);
            if (found.ContainsKey("name"))
            {
                headerIndex = i;
                columns = found;
                break;
            }
        }

        if (headerIndex < 0)
        {
            throw new ArgumentException(
                "Could not find a header row. The first row must name the columns, for example: " +
                "Name, Barcode, PLU, Cost, Price, Stock, Category. Download the template for an example.");
        }

        if (!columns.ContainsKey("price"))
            warnings.Add("No selling price column was found. New products cannot be created without a price.");

        var headerKey = string.Join("|", rows[headerIndex].Cells.Select(NormalizeHeader));
        var repeatedHeaders = 0;
        var mapped = new List<RawRow>();

        foreach (var row in rows.Skip(headerIndex + 1))
        {
            // PDFs and Word tables often repeat the header on every page.
            if (string.Join("|", row.Cells.Select(NormalizeHeader)) == headerKey)
            {
                repeatedHeaders++;
                continue;
            }

            var errors = new List<string>();
            string? Cell(string field) =>
                columns.TryGetValue(field, out var index) && index < row.Cells.Count
                    ? Clean(row.Cells[index])
                    : null;

            var cost = RoundMoney(ParseDecimal(Cell("cost"), "Cost price", errors));
            var price = RoundMoney(ParseDecimal(Cell("price"), "Selling price", errors));
            var stock = ParseWhole(Cell("stock"), "Stock", errors);
            var quick = ParseYesNo(Cell("quick"), "Quick access", errors);

            mapped.Add(new RawRow(
                new ImportRowInput(
                    row.Number,
                    Cell("name"),
                    Cell("barcode"),
                    Cell("plu"),
                    cost,
                    price,
                    stock,
                    Cell("category"),
                    quick),
                errors));
        }

        if (repeatedHeaders > 0)
            warnings.Add($"Skipped {repeatedHeaders} repeated header row(s).");

        if (mapped.Count == 0)
            throw new ArgumentException("The file has a header row but no product rows below it.");

        var columnMap = columns.ToDictionary(
            pair => FieldLabels[pair.Key],
            pair => rows[headerIndex].Cells[pair.Value].Trim());

        return new MappedTable(columnMap, mapped, warnings);
    }

    private static Dictionary<string, int> DetectColumns(List<string> headerCells)
    {
        var columns = new Dictionary<string, int>();
        for (var i = 0; i < headerCells.Count; i++)
        {
            if (HeaderAliases.TryGetValue(NormalizeHeader(headerCells[i]), out var field))
                columns.TryAdd(field, i);
        }
        return columns;
    }

    private static string NormalizeHeader(string value) =>
        new string(value.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    private static Dictionary<string, string> BuildAliases()
    {
        var map = new Dictionary<string, string>();

        void Add(string field, params string[] names)
        {
            foreach (var name in names)
                map[name] = field;
        }

        Add("name", "name", "productname", "product", "item", "itemname");
        Add("barcode", "barcode", "upc", "ean", "gtin", "sku", "code", "barcodenumber");
        Add("plu", "plu", "plucode");
        Add("cost", "cost", "costprice", "purchaseprice", "buyingprice", "buyprice", "unitcost", "purchasecost");
        Add("price", "price", "sellingprice", "saleprice", "retailprice", "unitprice", "sellprice");
        Add("stock", "stock", "qty", "quantity", "quantityinstock", "onhand", "instock", "openingstock", "units");
        Add("category", "category", "categoryname", "group", "department");
        Add("quick", "quickaccess", "quick", "favourite", "favorite");

        return map;
    }

    // ----------------------------------------------------------------- parsing

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Cleans a barcode/PLU, undoing the damage Excel does to long numbers.</summary>
    private static string? CleanCode(string? value)
    {
        var text = Clean(value);
        if (text is null) return null;

        // 5.449E+12 -> 5449000000000
        if (ScientificRegex().IsMatch(text) &&
            decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            return number.ToString("0", CultureInfo.InvariantCulture);

        // 12345.0 -> 12345
        if (TrailingZeroRegex().IsMatch(text))
            return text[..text.IndexOf('.')];

        return text;
    }

    private static decimal? RoundMoney(decimal? value) =>
        value.HasValue ? decimal.Round(value.Value, 2) : null;

    private static decimal? ParseDecimal(string? text, string label, List<string> errors)
    {
        if (text is null) return null;

        var compact = text.Replace(",", "").Replace(" ", "").Replace(" ", "");
        var match = MoneyRegex().Match(compact);

        if (!match.Success ||
            !decimal.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            errors.Add($"{label} '{text}' is not a valid number.");
            return null;
        }

        return value;
    }

    private static int? ParseWhole(string? text, string label, List<string> errors)
    {
        var value = ParseDecimal(text, label, errors);
        if (value is null) return null;

        if (value != decimal.Truncate(value.Value))
        {
            errors.Add($"{label} '{text}' must be a whole number.");
            return null;
        }

        if (value > int.MaxValue || value < int.MinValue)
        {
            errors.Add($"{label} '{text}' is too large.");
            return null;
        }

        return (int)value;
    }

    private static bool? ParseYesNo(string? text, string label, List<string> errors)
    {
        if (text is null) return null;

        switch (text.Trim().ToLowerInvariant())
        {
            case "yes" or "y" or "true" or "1" or "x" or "quick":
                return true;
            case "no" or "n" or "false" or "0":
                return false;
            default:
                errors.Add($"{label} '{text}' must be yes or no.");
                return null;
        }
    }

    [GeneratedRegex(@"^(?:₦|\$|£|€|NGN|N)?(-?\d+(?:\.\d+)?(?:E[+-]?\d+)?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MoneyRegex();

    [GeneratedRegex(@"^\d+(?:\.\d+)?E\+?\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScientificRegex();

    [GeneratedRegex(@"^\d+\.0+$")]
    private static partial Regex TrailingZeroRegex();
}
