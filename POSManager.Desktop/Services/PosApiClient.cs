using System.Net.Http;
using System.IO;
using System.Net.Http.Json;
using System.Text.Json;
using POSManager.Desktop.Models;

namespace POSManager.Desktop.Services;

public sealed class PosApiClient
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private readonly HttpClient _importHttp = new() { Timeout = TimeSpan.FromSeconds(90) };
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string BaseUrl { get; private set; } = "http://localhost:5080/";

    public PosApiClient() => SetBaseUrl(BaseUrl);

    public void SetBaseUrl(string value)
    {
        var candidate = value.Trim().TrimEnd('/') + "/";
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("Enter a valid HTTP or HTTPS API address.");
        BaseUrl = uri.ToString();
        _http.BaseAddress = uri;
        _importHttp.BaseAddress = uri;
    }

    private async Task<T> Read<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            var message = body;
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("message", out var m)) message = m.GetString() ?? body;
                else if (doc.RootElement.TryGetProperty("title", out var t)) message = t.GetString() ?? body;
            }
            catch { }
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(message) ? $"API request failed ({(int)response.StatusCode})." : message);
        }
        var result = await response.Content.ReadFromJsonAsync<T>(JsonOptions);
        return result ?? throw new InvalidOperationException("The API returned an empty response.");
    }

    private async Task EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode) await Read<object>(response);
    }

    private async Task<List<T>> GetList<T>(string path) => await Read<List<T>>(await _http.GetAsync(path));
    public async Task<bool> CheckHealthAsync()
    {
        try
        {
            using var response = await _http.GetAsync("health");
            if (response.IsSuccessStatusCode) return true;
        }
        catch (HttpRequestException) { }
        catch (TaskCanceledException) { }

        // A saved desktop setting may contain an obsolete loopback hostname.
        // Retry the standard local API addresses before reporting the API offline.
        foreach (var fallback in new[] { "http://localhost:5080/", "http://127.0.0.1:5080/" })
        {
            if (string.Equals(BaseUrl, fallback, StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
                using var response = await probe.GetAsync(new Uri(new Uri(fallback), "health"));
                if (!response.IsSuccessStatusCode) continue;
                SetBaseUrl(fallback);
                return true;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
        }

        return false;
    }
    public Task<List<ProductDto>> GetProductsAsync() => GetList<ProductDto>("api/Product");
    public Task<List<ProductDto>> GetQuickAccessAsync() => GetList<ProductDto>("api/Product/quick-access");
    public Task<List<CategoryDto>> GetCategoriesAsync() => GetList<CategoryDto>("api/Category");
    public Task<List<SaleDto>> GetSalesAsync() => GetList<SaleDto>("api/Sale");
    public Task<List<LowStockDto>> GetLowStockAsync(int threshold = 5) => GetList<LowStockDto>($"api/Inventory/low-stock?threshold={threshold}");
    public Task<List<StockMovementDto>> GetMovementsAsync() => GetList<StockMovementDto>("api/Inventory/movements");
    public async Task<ProductDto> FindBarcodeAsync(string barcode) => await Read<ProductDto>(await _http.GetAsync($"api/Product/barcode/{Uri.EscapeDataString(barcode)}"));
    public async Task<ProductDto> CreateProductAsync(CreateProductDto request) => await Read<ProductDto>(await _http.PostAsJsonAsync("api/Product", request, JsonOptions));
    public async Task<CategoryDto> CreateCategoryAsync(CreateCategoryDto request) => await Read<CategoryDto>(await _http.PostAsJsonAsync("api/Category", request, JsonOptions));
    public async Task<ProductDto> UpdateProductAsync(int id, UpdateProductDto request) => await Read<ProductDto>(await _http.PutAsJsonAsync($"api/Product/{id}", request, JsonOptions));
    public async Task<SaleDto> CheckoutAsync(CreateSaleDto request) => await Read<SaleDto>(await _http.PostAsJsonAsync("api/Sale/checkout", request, JsonOptions));
    public async Task<StockMovementDto> AdjustStockAsync(int productId, AdjustStockDto request) => await Read<StockMovementDto>(await _http.PostAsJsonAsync($"api/Inventory/products/{productId}/adjust", request, JsonOptions));
    public async Task SetQuickAccessAsync(int id, bool enabled)
    {
        var response = await _http.PatchAsync($"api/Product/{id}/quick-access?enabled={enabled.ToString().ToLowerInvariant()}", null);
        await EnsureSuccess(response);
    }
    public async Task DeactivateProductAsync(int id)
    {
        var response = await _http.PatchAsync($"api/Product/{id}/deactivate", null);
        await EnsureSuccess(response);
    }
    public async Task DeleteProductAsync(int id)
    {
        var response = await _http.DeleteAsync($"api/Product/{id}");
        await EnsureSuccess(response);
    }
    public async Task<ImportPreviewDto> PreviewProductImportAsync(string filePath)
    {
        using var form = new MultipartFormDataContent();
        await using var stream = File.OpenRead(filePath);
        using var file = new StreamContent(stream);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", Path.GetFileName(filePath));
        return await Read<ImportPreviewDto>(await _importHttp.PostAsync("api/products/import/preview", form));
    }
    public async Task<ImportPreviewDto> PreviewProductImportTextAsync(string content)
    {
        var response = await _importHttp.PostAsJsonAsync("api/products/import/preview-text", new { content, fileName = "products.posm" }, JsonOptions);
        return await Read<ImportPreviewDto>(response);
    }
    public async Task<ImportConfirmResultDto> ConfirmProductImportAsync(string token) =>
        await Read<ImportConfirmResultDto>(await _importHttp.PostAsJsonAsync("api/products/import/confirm", new { token }, JsonOptions));
    public async Task<List<ImportBatchDto>> GetProductImportHistoryAsync() => await Read<List<ImportBatchDto>>(await _importHttp.GetAsync("api/products/import/history"));
    public async Task RollbackProductImportAsync(string batchId)
    {
        var response = await _importHttp.PostAsync($"api/products/import/{Uri.EscapeDataString(batchId)}/rollback", null);
        await EnsureSuccess(response);
    }
    public async Task<byte[]> DownloadProductImportErrorsAsync(string token)
    {
        using var response = await _importHttp.GetAsync($"api/products/import/preview/{Uri.EscapeDataString(token)}/errors.csv");
        if (!response.IsSuccessStatusCode) await Read<object>(response);
        return await response.Content.ReadAsByteArrayAsync();
    }

    public async Task DeleteCategoryAsync(int id)
    {
        var response = await _http.DeleteAsync($"api/Category/{id}");
        await EnsureSuccess(response);
    }
}