using System.IO;
using System.Windows;
using Microsoft.Win32;
using POSManager.Desktop.Models;
using POSManager.Desktop.Services;

namespace POSManager.Desktop;

public partial class ProductImportWindow : Window
{
    private readonly PosApiClient _api;
    private string? _filePath;
    private ImportPreviewDto? _preview;

    public ProductImportWindow(PosApiClient api)
    {
        InitializeComponent();
        _api = api;
        PosmEditor.Text = Example;
        Loaded += async (_, _) => await RefreshHistoryAsync();
    }

    private const string Example = """
{
  "products": [
    {
      "name": "Coca-Cola 50cl",
      "barcode": "1234567890123",
      "plu": "DRK-001",
      "purchasePrice": 600,
      "sellingPrice": 800,
      "quantityInStock": 50,
      "category": "Drinks",
      "isQuickAccess": true
    },
    {
      "name": "Chocolate Biscuit",
      "barcode": "1234567890456",
      "purchasePrice": 300,
      "sellingPrice": 500,
      "quantityInStock": 30,
      "category": "Snacks"
    }
  ]
}
""";

    private void ChooseFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose product list",
            Filter = "Supported files|*.csv;*.xls;*.xlsx;*.docx;*.pdf;*.txt;*.posm|All files|*.*"
        };
        if (dialog.ShowDialog(this) != true) return;
        _filePath = dialog.FileName;
        SelectedFileText.Text = Path.GetFileName(_filePath);
        _preview = null;
        ConfirmButton.IsEnabled = false;
        DownloadErrorsButton.IsEnabled = false;
        StatusText.Text = "File selected. Preview it before importing.";
    }

    private async void PreviewFile_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_filePath)) { MessageBox.Show(this, "Choose a file first."); return; }
        await RunPreviewAsync(() => _api.PreviewProductImportAsync(_filePath));
    }

    private async void PreviewText_Click(object sender, RoutedEventArgs e) =>
        await RunPreviewAsync(() => _api.PreviewProductImportTextAsync(PosmEditor.Text));

    private async Task RunPreviewAsync(Func<Task<ImportPreviewDto>> action)
    {
        try
        {
            StatusText.Text = "Reading and validating products…";
            ConfirmButton.IsEnabled = false;
            _preview = await action();
            PreviewGrid.ItemsSource = _preview.Rows;
            ConfirmButton.IsEnabled = _preview.Valid > 0;
            DownloadErrorsButton.IsEnabled = _preview.Invalid + _preview.Duplicates > 0;
            DownloadTextErrorsButton.IsEnabled = _preview.Invalid + _preview.Duplicates > 0;
            StatusText.Text = $"{_preview.Total} rows · {_preview.Valid} valid · {_preview.Invalid} invalid · {_preview.Duplicates} duplicates. Nothing has been saved yet.";
        }
        catch (Exception ex) { StatusText.Text = "Preview failed: " + ex.Message; }
    }

    private async void ConfirmImport_Click(object sender, RoutedEventArgs e)
    {
        if (_preview is null) return;
        var answer = MessageBox.Show(this,
            $"Create {_preview.Valid} valid products? Invalid and duplicate rows will be skipped. This action will add opening stock movements.",
            "Confirm product import", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            ConfirmButton.IsEnabled = false;
            var result = await _api.ConfirmProductImportAsync(_preview.Token);
            StatusText.Text = $"Import complete: {result.Created} products created; {result.Skipped} rows skipped.";
            if (result.Errors.Count > 0)
                MessageBox.Show(this, string.Join(Environment.NewLine, result.Errors.Take(12)), "Some rows were skipped", MessageBoxButton.OK, MessageBoxImage.Warning);
            _preview = null;
            PreviewGrid.ItemsSource = null;
            await RefreshHistoryAsync();
        }
        catch (Exception ex) { StatusText.Text = "Import failed: " + ex.Message; ConfirmButton.IsEnabled = true; }
    }

    private async void DownloadErrors_Click(object sender, RoutedEventArgs e)
    {
        if (_preview is null) return;
        var dialog = new SaveFileDialog { FileName = "posmanager-import-errors.csv", Filter = "CSV file|*.csv" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var bytes = await _api.DownloadProductImportErrorsAsync(_preview.Token);
            await File.WriteAllBytesAsync(dialog.FileName, bytes);
            StatusText.Text = "Error report saved.";
        }
        catch (Exception ex) { StatusText.Text = "Could not download report: " + ex.Message; }
    }

    private void LoadExample_Click(object sender, RoutedEventArgs e) => PosmEditor.Text = Example;


    private async void RollbackBatch_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryGrid.SelectedItem is not ImportBatchDto batch)
        {
            MessageBox.Show(this, "Select an import batch first.");
            return;
        }
        if (MessageBox.Show(this, $"Deactivate the {batch.Created} products created by '{batch.FileName}'? Existing sales history will remain intact.",
                "Rollback import", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            await _api.RollbackProductImportAsync(batch.BatchId);
            StatusText.Text = $"Import batch {batch.BatchId} rolled back. Imported products were deactivated.";
            await RefreshHistoryAsync();
        }
        catch (Exception ex) { StatusText.Text = "Rollback failed: " + ex.Message; }
    }

    private async void RefreshHistory_Click(object sender, RoutedEventArgs e) => await RefreshHistoryAsync();

    private async Task RefreshHistoryAsync()
    {
        try { HistoryGrid.ItemsSource = await _api.GetProductImportHistoryAsync(); }
        catch (Exception ex) { StatusText.Text = "Could not load import history: " + ex.Message; }
    }
}