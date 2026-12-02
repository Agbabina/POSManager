namespace POSManager.Application.DTOs.Import;

/// <summary>How imported stock quantities are applied to products that already exist.</summary>
public enum ImportStockMode
{
    /// <summary>Add the quantity in the file to the current stock (typical for restock sheets).</summary>
    Add = 1,

    /// <summary>Replace the current stock with the quantity in the file (typical for stock counts).</summary>
    Replace = 2
}

/// <summary>
/// One product row. Nullable values mean "the file did not say":
/// for existing products they keep their current value.
/// </summary>
public record ImportRowInput(
    int RowNumber,
    string? Name,
    string? Barcode,
    string? PLU,
    decimal? PurchasePrice,
    decimal? SellingPrice,
    int? QuantityInStock,
    string? CategoryName,
    bool? IsQuickAccess = null);

public record ImportPreviewRow(
    int RowNumber,
    string Name,
    string? Barcode,
    string? PLU,
    decimal? PurchasePrice,
    decimal? SellingPrice,
    int? QuantityInStock,
    string CategoryName,
    bool? IsQuickAccess,
    string Status,
    string? MatchedProduct,
    List<string> Errors);

public record ImportSummary(
    int TotalRows,
    int NewProducts,
    int Updates,
    int Errors,
    int NewCategories);

public record ImportPreviewResponse(
    string FileName,
    string Format,
    Dictionary<string, string> ColumnMap,
    List<ImportPreviewRow> Rows,
    ImportSummary Summary,
    List<string> Warnings);

public record ImportCommitRequest(
    List<ImportRowInput> Rows,
    ImportStockMode StockMode = ImportStockMode.Add);

public record ImportRowResult(
    int RowNumber,
    string Name,
    string Outcome,
    string? Message);

public record ImportCommitResponse(
    int Created,
    int Updated,
    int Failed,
    int CategoriesCreated,
    List<ImportRowResult> Results);
