using POSManager.Application.DTOs.Categories;
using POSManager.Application.DTOs.Inventory;
using POSManager.Application.DTOs.Products;
using POSManager.Application.DTOs.Scripts;
using POSManager.Application.Services;
using POSManager.Core.Enums;

namespace POSManager.Application.Scripting;

/// <summary>
/// Checks and runs PosScript. A dry run walks through the whole script against a
/// copy of the current catalogue in memory and changes nothing. A real run stops at
/// the first command that fails, so earlier commands stay applied.
/// </summary>
public class ScriptRunner(
    ProductService productService,
    CategoryService categoryService,
    InventoryService inventoryService)
{
    private const string DefaultCategory = "General";

    public ScriptValidationResponse Validate(string? source)
    {
        var parsed = ScriptParser.Parse(source);
        return new ScriptValidationResponse(!parsed.HasErrors, parsed.Statements.Count, parsed.Diagnostics);
    }

    public async Task<ScriptRunResponse> RunAsync(string? source, bool dryRun)
    {
        var parsed = ScriptParser.Parse(source);

        if (parsed.HasErrors || parsed.Statements.Count == 0)
        {
            return new ScriptRunResponse(
                false, dryRun, parsed.Diagnostics, [], 0, 0, parsed.Statements.Count);
        }

        var state = new CatalogueState();
        foreach (var category in await categoryService.GetAllAsync())
            state.Categories.TryAdd(category.Name, category.Id);
        state.Products.AddRange(await productService.GetAllAsync());

        var results = new List<ScriptStepResult>();
        var succeeded = 0;
        var failed = 0;

        for (var index = 0; index < parsed.Statements.Count; index++)
        {
            var statement = parsed.Statements[index];
            var label = Describe(statement);

            try
            {
                var (outcome, message) = await ExecuteAsync(statement, state, dryRun);
                results.Add(new ScriptStepResult(statement.Line, label, outcome, message));
                succeeded++;
            }
            catch (Exception ex)
            {
                failed++;
                results.Add(new ScriptStepResult(statement.Line, label, "Failed", ex.Message));
                break;
            }
        }

        var notRun = parsed.Statements.Count - succeeded - failed;
        return new ScriptRunResponse(failed == 0, dryRun, parsed.Diagnostics, results, succeeded, failed, notRun);
    }

    // -------------------------------------------------------------- execution

    private sealed class CatalogueState
    {
        public Dictionary<string, int> Categories { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<ProductResponse> Products { get; } = [];

        public ProductResponse? Find(string reference) =>
            Products.FirstOrDefault(p => p.IsActive && string.Equals(p.Name, reference, StringComparison.OrdinalIgnoreCase))
            ?? Products.FirstOrDefault(p => p.IsActive && string.Equals(p.Barcode, reference, StringComparison.OrdinalIgnoreCase))
            ?? Products.FirstOrDefault(p => p.IsActive && string.Equals(p.PLU, reference, StringComparison.OrdinalIgnoreCase));

        public void Replace(ProductResponse original, ProductResponse updated)
        {
            var position = Products.IndexOf(original);
            if (position >= 0)
                Products[position] = updated;
        }
    }

    private async Task<(string Outcome, string? Message)> ExecuteAsync(
        ScriptStatement statement, CatalogueState state, bool dryRun)
    {
        switch (statement)
        {
            case CategoryStatement s:
                return await CreateCategoryAsync(s, state, dryRun);
            case ProductStatement s:
                return await CreateProductAsync(s, state, dryRun);
            case StockStatement s:
                return await AdjustStockAsync(s, state, dryRun);
            case PriceStatement s:
                return await ChangePriceAsync(s, state, dryRun);
            case QuickStatement s:
                return await SetQuickAsync(s, state, dryRun);
            case DeactivateStatement s:
                return await DeactivateAsync(s, state, dryRun);
            default:
                throw new InvalidOperationException("This command is not supported.");
        }
    }

    private async Task<(string, string?)> CreateCategoryAsync(CategoryStatement s, CatalogueState state, bool dryRun)
    {
        if (state.Categories.ContainsKey(s.Name))
            return ("Skipped", $"Category '{s.Name}' already exists.");

        if (dryRun)
        {
            state.Categories[s.Name] = -1;
        }
        else
        {
            var created = await categoryService.CreateAsync(new CreateCategoryRequest(s.Name, s.Description));
            state.Categories[s.Name] = created.Id;
        }

        return ("Created", null);
    }

    private async Task<(string, string?)> CreateProductAsync(ProductStatement s, CatalogueState state, bool dryRun)
    {
        var categoryName = s.Category ?? DefaultCategory;
        string? note = null;

        if (s.Barcode is not null &&
            state.Products.Any(p => string.Equals(p.Barcode, s.Barcode, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"The barcode {s.Barcode} is already registered.");

        if (s.PLU is not null &&
            state.Products.Any(p => string.Equals(p.PLU, s.PLU, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"The PLU {s.PLU} is already registered.");

        if (state.Products.Any(p => p.IsActive && string.Equals(p.Name, s.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException(
                $"A product named '{s.Name}' already exists. Use 'price' or 'stock' to change it.");

        if (!state.Categories.TryGetValue(categoryName, out var categoryId))
        {
            if (dryRun)
            {
                categoryId = -1;
            }
            else
            {
                var category = await categoryService.CreateAsync(new CreateCategoryRequest(categoryName, null));
                categoryId = category.Id;
            }

            state.Categories[categoryName] = categoryId;
            note = $"Created category '{categoryName}'.";
        }

        ProductResponse product;
        if (dryRun)
        {
            product = new ProductResponse(
                -(state.Products.Count + 1), s.Name, s.Barcode, s.PLU, s.PurchasePrice, s.SellingPrice,
                s.Stock, categoryId, categoryName, true, s.Quick);
        }
        else
        {
            product = await productService.CreateAsync(new CreateProductRequest(
                s.Name, s.Barcode, s.PLU, s.PurchasePrice, s.SellingPrice, s.Stock, categoryId, s.Quick));
        }

        state.Products.Add(product);
        return ("Created", note);
    }

    private async Task<(string, string?)> AdjustStockAsync(StockStatement s, CatalogueState state, bool dryRun)
    {
        var product = Require(state, s.Target);

        var next = s.Action switch
        {
            StockAction.In => checked(product.QuantityInStock + s.Quantity),
            StockAction.Out => product.QuantityInStock - s.Quantity,
            _ => s.Quantity
        };

        if (next < 0)
            throw new InvalidOperationException(
                $"Not enough stock of {product.Name}: {product.QuantityInStock} available.");

        if (next == product.QuantityInStock)
            return ("Skipped", $"{product.Name} is already at {next}.");

        if (!dryRun)
        {
            if (s.Action == StockAction.In)
            {
                await inventoryService.AdjustStockAsync(product.Id,
                    new AdjustStockRequest(StockMovementType.StockIn, s.Quantity, s.Note));
            }
            else if (s.Action == StockAction.Out)
            {
                await inventoryService.AdjustStockAsync(product.Id,
                    new AdjustStockRequest(StockMovementType.StockOut, s.Quantity, s.Note));
            }
            else if (next == 0)
            {
                // A stock count of zero is recorded as removing everything.
                await inventoryService.AdjustStockAsync(product.Id,
                    new AdjustStockRequest(StockMovementType.StockOut, product.QuantityInStock, s.Note));
            }
            else
            {
                await inventoryService.AdjustStockAsync(product.Id,
                    new AdjustStockRequest(StockMovementType.Adjustment, next, s.Note));
            }
        }

        state.Replace(product, product with { QuantityInStock = next });
        return ("Updated", $"{product.Name}: {product.QuantityInStock} → {next}");
    }

    private async Task<(string, string?)> ChangePriceAsync(PriceStatement s, CatalogueState state, bool dryRun)
    {
        var product = Require(state, s.Target);
        var cost = s.Cost ?? product.PurchasePrice;

        ProductResponse updated;
        if (dryRun)
        {
            updated = product with { SellingPrice = s.Price, PurchasePrice = cost };
        }
        else
        {
            updated = await productService.UpdateAsync(product.Id, new UpdateProductRequest(
                    product.Name, product.Barcode, product.PLU, cost, s.Price,
                    product.QuantityInStock, product.CategoryId, product.IsQuickAccess))
                ?? throw new KeyNotFoundException($"'{product.Name}' no longer exists.");
        }

        state.Replace(product, updated);
        return ("Updated", $"{product.Name}: price {product.SellingPrice:0.00} → {s.Price:0.00}");
    }

    private async Task<(string, string?)> SetQuickAsync(QuickStatement s, CatalogueState state, bool dryRun)
    {
        var product = Require(state, s.Target);

        if (product.IsQuickAccess == s.Enabled)
            return ("Skipped", $"{product.Name} is already {(s.Enabled ? "in" : "out of")} Quick Access.");

        if (!dryRun && !await productService.SetQuickAccessAsync(product.Id, s.Enabled))
            throw new KeyNotFoundException($"'{product.Name}' no longer exists.");

        state.Replace(product, product with { IsQuickAccess = s.Enabled });
        return ("Updated", null);
    }

    private async Task<(string, string?)> DeactivateAsync(DeactivateStatement s, CatalogueState state, bool dryRun)
    {
        var product = Require(state, s.Target);

        if (!dryRun && !await productService.DeactivateAsync(product.Id))
            throw new KeyNotFoundException($"'{product.Name}' no longer exists.");

        state.Replace(product, product with { IsActive = false });
        return ("Updated", $"{product.Name} is now inactive.");
    }

    private static ProductResponse Require(CatalogueState state, string reference) =>
        state.Find(reference)
        ?? throw new KeyNotFoundException($"No active product matches '{reference}'.");

    private static string Describe(ScriptStatement statement) => statement switch
    {
        CategoryStatement s => $"category \"{s.Name}\"",
        ProductStatement s => $"product \"{s.Name}\"",
        StockStatement s => $"stock \"{s.Target}\" {s.Action.ToString().ToLowerInvariant()} {s.Quantity}",
        PriceStatement s => $"price \"{s.Target}\" {s.Price:0.00}",
        QuickStatement s => $"quick \"{s.Target}\" {(s.Enabled ? "on" : "off")}",
        DeactivateStatement s => $"deactivate \"{s.Target}\"",
        _ => "command"
    };
}
