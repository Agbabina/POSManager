using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ExcelDataReader;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;

namespace POSManager.Api.Services;

public sealed record ImportProductDraft(
    string Name, string? Barcode, string? PLU, decimal PurchasePrice,
    decimal SellingPrice, int QuantityInStock, string Category, bool IsQuickAccess = false);

public sealed record ImportRowResult(int Row, ImportProductDraft? Product, string? Error, string Status);
public sealed record ImportPreview(string Token, string FileName, int Total, int Valid, int Invalid, int Duplicates, IReadOnlyList<ImportRowResult> Rows);
public sealed record ImportBatchResult(string BatchId, string FileName, DateTime ImportedAt, int Created, int Skipped, IReadOnlyList<int> ProductIds);

public sealed class ProductImportService
{
    private static readonly ConcurrentDictionary<string, List<ImportRowResult>> Previews = new();
    private static readonly ConcurrentDictionary<string, string> PreviewFiles = new();
    private readonly string _historyPath;
    private readonly object _historyLock = new();

    public ProductImportService(IWebHostEnvironment environment)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "ImportData");
        Directory.CreateDirectory(dataDirectory);
        _historyPath = Path.Combine(dataDirectory, "import-history.json");
    }

    public async Task<ImportPreview> PreviewAsync(Stream stream, string fileName, string? text = null)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var raw = text is not null ? ParsePosm(text) : await ParseFileAsync(stream, ext);
        var rows = new List<ImportRowResult>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 1;
        foreach (var item in raw)
        {
            try
            {
                var product = Map(item);
                var key = !string.IsNullOrWhiteSpace(product.Barcode) ? "B:" + product.Barcode :
                    !string.IsNullOrWhiteSpace(product.PLU) ? "P:" + product.PLU : "N:" + product.Name;
                var duplicate = !seen.Add(key);
                rows.Add(new ImportRowResult(index, product, duplicate ? "Duplicate within this import file." : null, duplicate ? "Duplicate" : "Valid"));
            }
            catch (Exception ex)
            {
                rows.Add(new ImportRowResult(index, null, ex.Message, "Invalid"));
            }
            index++;
        }

        if (rows.Count == 0) throw new InvalidDataException("No product rows were found in this file.");
        var token = Guid.NewGuid().ToString("N");
        Previews[token] = rows;
        PreviewFiles[token] = Path.GetFileName(fileName);
        return new ImportPreview(token, Path.GetFileName(fileName), rows.Count,
            rows.Count(x => x.Status == "Valid"), rows.Count(x => x.Status == "Invalid"),
            rows.Count(x => x.Status == "Duplicate"), rows);
    }

    public bool TryGetPreview(string token, out List<ImportRowResult> rows) => Previews.TryGetValue(token, out rows!);
    public string GetPreviewFileName(string token) => PreviewFiles.TryGetValue(token, out var name) ? name : "Product import";
    public ImportPreview MarkExistingDuplicates(string token, IEnumerable<string?> barcodes, IEnumerable<string?> plusCodes)
    {
        if (!Previews.TryGetValue(token, out var rows))
            throw new InvalidOperationException("Import preview expired.");
        var knownBarcodes = barcodes.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownPlus = plusCodes.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var updated = rows.Select(row =>
        {
            if (row.Status != "Valid" || row.Product is null) return row;
            var duplicate = (row.Product.Barcode is not null && knownBarcodes.Contains(row.Product.Barcode)) ||
                            (row.Product.PLU is not null && knownPlus.Contains(row.Product.PLU));
            return duplicate ? row with { Status = "Duplicate", Error = "Barcode or PLU already exists in POSManager." } : row;
        }).ToList();
        Previews[token] = updated;
        return new ImportPreview(token, GetPreviewFileName(token), updated.Count,
            updated.Count(x => x.Status == "Valid"), updated.Count(x => x.Status == "Invalid"),
            updated.Count(x => x.Status == "Duplicate"), updated);
    }

    public void CompletePreview(string token)
    {
        Previews.TryRemove(token, out _);
        PreviewFiles.TryRemove(token, out _);
    }

    public void AddHistory(ImportBatchResult batch)
    {
        lock (_historyLock)
        {
            var history = ReadHistory().Where(x => x.BatchId != batch.BatchId).Append(batch).ToList();
            File.WriteAllText(_historyPath, JsonSerializer.Serialize(history, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    public IReadOnlyList<ImportBatchResult> GetHistory()
    {
        lock (_historyLock) return ReadHistory().OrderByDescending(x => x.ImportedAt).ToArray();
    }

    public bool TryGetBatch(string id, out ImportBatchResult batch)
    {
        lock (_historyLock)
        {
            batch = ReadHistory().FirstOrDefault(x => x.BatchId == id)!;
            return batch is not null;
        }
    }

    private List<ImportBatchResult> ReadHistory()
    {
        if (!File.Exists(_historyPath)) return [];
        try { return JsonSerializer.Deserialize<List<ImportBatchResult>>(File.ReadAllText(_historyPath)) ?? []; }
        catch (JsonException) { return []; }
    }

    private static async Task<List<Dictionary<string, string>>> ParseFileAsync(Stream stream, string ext)
    {
        return ext switch
        {
            ".csv" => await ParseCsvAsync(stream),
            ".xlsx" or ".xls" => ParseExcel(stream),
            ".docx" => ParseDocx(stream),
            ".pdf" => ParsePdf(stream),
            ".txt" or ".posm" => ParseText(await new StreamReader(stream, leaveOpen: true).ReadToEndAsync()),
            _ => throw new InvalidDataException("Supported formats: CSV, XLS, XLSX, DOCX, PDF, TXT and POSM.")
        };
    }

    private static async Task<List<Dictionary<string, string>>> ParseCsvAsync(Stream stream)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);
        var lines = (await reader.ReadToEndAsync()).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2) throw new InvalidDataException("CSV must contain a header row and at least one product.");
        var headers = SplitCsvLine(lines[0]);
        var result = new List<Dictionary<string, string>>();
        foreach (var line in lines.Skip(1))
        {
            var values = SplitCsvLine(line);
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Count; i++) row[headers[i]] = i < values.Count ? values[i] : "";
            result.Add(row);
        }
        return result;
    }

    private static List<string> SplitCsvLine(string line)
    {
        var values = new List<string>(); var value = new System.Text.StringBuilder(); var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"' && quoted && i + 1 < line.Length && line[i + 1] == '"') { value.Append('"'); i++; }
            else if (c == '"') quoted = !quoted;
            else if (c == ',' && !quoted) { values.Add(value.ToString().Trim()); value.Clear(); }
            else value.Append(c);
        }
        values.Add(value.ToString().Trim());
        return values;
    }

    private static List<Dictionary<string, string>> ParseExcel(Stream stream)
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        using var reader = ExcelReaderFactory.CreateReader(stream);
        var result = new List<Dictionary<string, string>>();
        if (!reader.Read()) return result;
        var headers = Enumerable.Range(0, reader.FieldCount).Select(i => Convert.ToString(reader.GetValue(i))?.Trim() ?? "").ToArray();
        while (reader.Read())
        {
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Length; i++) row[headers[i]] = Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture) ?? "";
            if (row.Values.Any(v => !string.IsNullOrWhiteSpace(v))) result.Add(row);
        }
        return result;
    }

    private static List<Dictionary<string, string>> ParseDocx(Stream stream)
    {
        using var doc = WordprocessingDocument.Open(stream, false);
        var result = new List<Dictionary<string, string>>();
        var table = doc.MainDocumentPart?.Document.Body?.Descendants<Table>().FirstOrDefault();
        if (table is null) return ParseText(doc.MainDocumentPart?.Document.Body?.InnerText ?? "");
        var rows = table.Elements<TableRow>().ToList();
        if (rows.Count < 2) return result;
        var headers = rows[0].Elements<TableCell>().Select(c => c.InnerText.Trim()).ToArray();
        foreach (var tr in rows.Skip(1))
        {
            var cells = tr.Elements<TableCell>().Select(c => c.InnerText.Trim()).ToArray();
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Length; i++) row[headers[i]] = i < cells.Length ? cells[i] : "";
            result.Add(row);
        }
        return result;
    }

    private static List<Dictionary<string, string>> ParsePdf(Stream stream)
    {
        using var pdf = PdfDocument.Open(stream);
        var text = string.Join("\n", pdf.GetPages().Select(p => p.Text));
        return ParseText(text);
    }

    private static List<Dictionary<string, string>> ParseText(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var content = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();
        if (content.Length == 0) return [];
        if (content[0].TrimStart().StartsWith("{") || content[0].TrimStart().StartsWith("["))
            return ParsePosm(text);
        var headers = content[0].Split(new[] { '|', '\t', ';' }, StringSplitOptions.TrimEntries);
        var whitespaceColumns = headers.Length < 3;
        if (whitespaceColumns) headers = Regex.Split(content[0].Trim(), @"\s{2,}", RegexOptions.None);
        if (headers.Length < 3) throw new InvalidDataException("Text documents must contain a header row separated by |, tabs, semicolons or aligned columns, or valid POSM JSON.");
        return content.Skip(1).Select(line =>
        {
            var values = whitespaceColumns
                ? Regex.Split(line.Trim(), @"\s{2,}", RegexOptions.None)
                : line.Split(new[] { '|', '\t', ';' }, StringSplitOptions.TrimEntries);
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Length; i++) row[headers[i]] = i < values.Length ? values[i] : "";
            return row;
        }).ToList();
    }

    private static List<Dictionary<string, string>> ParsePosm(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var products = root.ValueKind == JsonValueKind.Array ? root :
            root.TryGetProperty("products", out var p) ? p :
            throw new InvalidDataException("POSM JSON must contain a products array.");
        if (products.ValueKind != JsonValueKind.Array) throw new InvalidDataException("The products property must be an array.");
        return products.EnumerateArray().Select(element =>
        {
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in element.EnumerateObject())
                row[property.Name] = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() ?? "" : property.Value.ToString();
            return row;
        }).ToList();
    }

    private static ImportProductDraft Map(Dictionary<string, string> row)
    {
        string Get(params string[] keys)
        {
            foreach (var key in keys)
                if (row.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)) return value.Trim();
            return "";
        }
        decimal Money(string value, string field)
        {
            if (!decimal.TryParse(value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var number) || number < 0)
                throw new InvalidDataException($"{field} must be a valid non-negative number.");
            return number;
        }
        int Count(string value, string field)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) || number < 0)
                throw new InvalidDataException($"{field} must be a non-negative whole number.");
            return number;
        }
        var name = Get("name", "product", "product name", "item", "item name", "description");
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidDataException("Product name is required.");
        var selling = Get("sellingprice", "selling price", "price", "retail price", "unit price");
        var purchase = Get("purchaseprice", "purchase price", "costprice", "cost price", "cost");
        var quantity = Get("quantityinstock", "quantity in stock", "quantity", "stock", "qty", "opening stock");
        var category = Get("category", "categoryname", "group");
        return new ImportProductDraft(name, Null(Get("barcode", "bar code", "ean")), Null(Get("plu", "code")),
            Money(string.IsNullOrWhiteSpace(purchase) ? "0" : purchase, "Purchase price"),
            Money(selling, "Selling price"), Count(string.IsNullOrWhiteSpace(quantity) ? "0" : quantity, "Quantity"),
            string.IsNullOrWhiteSpace(category) ? "General" : category,
            bool.TryParse(Get("isquickaccess", "quick access"), out var quick) && quick);
    }

    private static string? Null(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
