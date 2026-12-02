using System.Text;
using Microsoft.AspNetCore.Mvc;
using POSManager.Api.Services;
using POSManager.Application.DTOs.Products;
using POSManager.Application.Services;

namespace POSManager.Api.Controllers;

[ApiController]
[Route("api/products/import")]
public sealed class ProductImportController(
    ProductImportService importer,
    ProductService products,
    CategoryService categories) : ControllerBase
{
    private const long MaxFileBytes = 15 * 1024 * 1024;

    [HttpPost("preview")]
    [RequestSizeLimit(MaxFileBytes)]
    public async Task<IActionResult> Preview(IFormFile file)
    {
        if (file is null || file.Length == 0) return BadRequest(new { message = "Choose a file to import." });
        if (file.Length > MaxFileBytes) return BadRequest(new { message = "Maximum import file size is 15 MB." });
        var allowed = new[] { ".csv", ".xls", ".xlsx", ".docx", ".pdf", ".txt", ".posm" };
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowed.Contains(extension)) return BadRequest(new { message = "Supported formats: CSV, XLS, XLSX, DOCX, PDF, TXT and POSM." });
        try
        {
            ImportPreview preview;
            if (extension == ".posm")
            {
                using var reader = new StreamReader(file.OpenReadStream());
                var content = await reader.ReadToEndAsync();
                preview = await importer.PreviewAsync(Stream.Null, file.FileName, NormalizePosm(content));
            }
            else
            {
                await using var stream = file.OpenReadStream();
                preview = await importer.PreviewAsync(stream, file.FileName);
            }
            var existing = await products.GetAllAsync();
            preview = importer.MarkExistingDuplicates(preview.Token, existing.Select(x => x.Barcode), existing.Select(x => x.PLU));
            return Ok(preview);
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException or FormatException)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("preview-text")]
    [RequestSizeLimit(1024 * 1024)]
    public async Task<IActionResult> PreviewText([FromBody] ImportTextRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Content)) return BadRequest(new { message = "Paste POSM content first." });
        try
        {
            var preview = await importer.PreviewAsync(Stream.Null, string.IsNullOrWhiteSpace(request.FileName) ? "products.posm" : request.FileName, NormalizePosm(request.Content));
            var existing = await products.GetAllAsync();
            preview = importer.MarkExistingDuplicates(preview.Token, existing.Select(x => x.Barcode), existing.Select(x => x.PLU));
            return Ok(preview);
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException or FormatException)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("preview/{token}/errors.csv")]
    public IActionResult DownloadPreviewErrors(string token)
    {
        if (!importer.TryGetPreview(token, out var rows)) return NotFound();
        var builder = new StringBuilder("Row,Status,Error\r\n");
        foreach (var row in rows.Where(x => x.Status != "Valid"))
            builder.Append(row.Row).Append(',').Append(Escape(row.Status)).Append(',').Append(Escape(row.Error ?? "")).Append("\r\n");
        return File(Encoding.UTF8.GetBytes(builder.ToString()), "text/csv", "posmanager-import-errors.csv");
    }

    [HttpPost("confirm")]
    public async Task<IActionResult> Confirm([FromBody] ConfirmImportRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Token)) return BadRequest(new { message = "Import preview token is required." });
        if (!importer.TryGetPreview(request.Token, out var rows)) return NotFound(new { message = "This preview expired. Upload the file again." });

        var existing = await products.GetAllAsync();
        var existingBarcodes = existing.Where(x => !string.IsNullOrWhiteSpace(x.Barcode)).Select(x => x.Barcode!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingPlus = existing.Where(x => !string.IsNullOrWhiteSpace(x.PLU)).Select(x => x.PLU!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var createdIds = new List<int>();
        var skipped = 0;
        var errors = new List<string>();
        foreach (var row in rows.Where(x => x.Status == "Valid" && x.Product is not null))
        {
            var item = row.Product!;
            if ((item.Barcode is not null && existingBarcodes.Contains(item.Barcode)) ||
                (item.PLU is not null && existingPlus.Contains(item.PLU)))
            {
                skipped++;
                errors.Add($"Row {row.Row}: duplicate barcode or PLU already exists.");
                continue;
            }
            try
            {
                var category = (await categories.GetAllAsync()).FirstOrDefault(c => string.Equals(c.Name, item.Category, StringComparison.OrdinalIgnoreCase));
                var categoryId = category?.Id ?? (await categories.CreateAsync(new POSManager.Application.DTOs.Categories.CreateCategoryRequest(item.Category, "Created during product import."))).Id;
                var created = await products.CreateAsync(new CreateProductRequest(item.Name, item.Barcode, item.PLU,
                    item.PurchasePrice, item.SellingPrice, item.QuantityInStock, categoryId, item.IsQuickAccess));
                createdIds.Add(created.Id);
                if (item.Barcode is not null) existingBarcodes.Add(item.Barcode);
                if (item.PLU is not null) existingPlus.Add(item.PLU);
            }
            catch (Exception ex)
            {
                skipped++;
                errors.Add($"Row {row.Row}: {ex.Message}");
            }
        }

        var batchId = Guid.NewGuid().ToString("N");
        importer.AddHistory(new ImportBatchResult(batchId, importer.GetPreviewFileName(request.Token), DateTime.UtcNow, createdIds.Count, skipped, createdIds));
        importer.CompletePreview(request.Token);
        return Ok(new { batchId, created = createdIds.Count, skipped, productIds = createdIds, errors });
    }

    [HttpGet("history")]
    public IActionResult History() => Ok(importer.GetHistory());

    [HttpPost("{batchId}/rollback")]
    public async Task<IActionResult> Rollback(string batchId)
    {
        if (!importer.TryGetBatch(batchId, out var batch)) return NotFound(new { message = "Import batch was not found." });
        var rolledBack = 0;
        foreach (var id in batch.ProductIds)
            if (await products.DeactivateAsync(id)) rolledBack++;
        return Ok(new { batchId, deactivated = rolledBack, message = "Imported products were deactivated. Historical sales remain intact." });
    }

    // POSM accepts either JSON or a compact, one-product-per-line format:
    // Cola 50cl | barcode=123 | cost=600 | price=800 | stock=24 | category=Drinks
    private static string NormalizePosm(string content)
    {
        var trimmed = content.Trim();
        if (trimmed.StartsWith("{", StringComparison.Ordinal) || trimmed.StartsWith("[", StringComparison.Ordinal))
            return content;

        var products = new List<Dictionary<string, string>>();
        foreach (var line in content.Split(new[] { "\\r\\n", "\\n" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                continue;

            var fields = line.Split('|', StringSplitOptions.TrimEntries);
            var name = fields[0].Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidDataException("Each POSM product line must start with a product name.");

            var product = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["name"] = name
            };

            foreach (var field in fields.Skip(1))
            {
                var separator = field.IndexOf('=');
                if (separator <= 0)
                    throw new InvalidDataException($"Invalid POSM field '{field}'. Use key=value, for example price=800.");

                var key = field[..separator].Trim().ToLowerInvariant();
                var value = field[(separator + 1)..].Trim().Trim('"');
                key = key switch
                {
                    "price" => "sellingPrice",
                    "cost" => "purchasePrice",
                    "stock" or "qty" => "quantityInStock",
                    "quick" => "isQuickAccess",
                    _ => key
                };
                product[key] = value;
            }

            products.Add(product);
        }

        if (products.Count == 0)
            throw new InvalidDataException("Add at least one product line to your POSM content.");

        return System.Text.Json.JsonSerializer.Serialize(new { products });
    }

    private static string Escape(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
}

public sealed record ImportTextRequest(string Content, string? FileName = null);
public sealed record ConfirmImportRequest(string Token);
