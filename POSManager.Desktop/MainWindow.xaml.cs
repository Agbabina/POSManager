using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using POSManager.Desktop.Models;
using POSManager.Desktop.Services;

namespace POSManager.Desktop;

public partial class MainWindow : Window
{
    private readonly PosApiClient _api = new();
    private readonly ObservableCollection<CartLine> _cart = [];
    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private List<ProductDto> _products = [];
    private List<CategoryDto> _categories = [];
    private List<SaleDto> _sales = [];
    private bool _loadingTheme;
    private decimal _lastSuggestedPaymentAmount;
    private bool _updatingPaymentAmount;
    private int? _editingProductId;
    private bool _editingQuickAccess;
    private int? _selectedProductId;
    private int? _inventorySelectedProductId;
    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "POSManager", "desktop-settings.json");

    public MainWindow()
    {
        InitializeComponent();

        // The cart list binds straight to the collection. CartLine raises change
        // notifications, so no manual Items.Refresh() is needed anywhere.
        CartList.ItemsSource = _cart;
        _cart.CollectionChanged += Cart_CollectionChanged;

        UpdateClock();
        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();
        PaymentAmountBox.Text = "0";
        LoadLocalSettings();
        if (!File.Exists(SettingsPath))
        {
            _loadingTheme = true;
            FontFamilyBox.SelectedIndex = 1;
            _loadingTheme = false;
            ApplyInterfaceFont("Space Grotesk");
        }
        UpdateCartSummary();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        await RefreshAllAsync();
        BarcodeBox.Focus();
    }

    private void UpdateClock()
    {
        if (ClockText is not null)
            ClockText.Text = DateTime.Now.ToString("ddd, dd MMM  •  h:mm:ss tt");
    }

    protected override void OnClosed(EventArgs e)
    {
        _clockTimer.Stop();
        base.OnClosed(e);
    }

    private void LoadLocalSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return;
            var settings = JsonSerializer.Deserialize<DesktopSettings>(File.ReadAllText(SettingsPath));
            if (settings is null) return;
            ApiUrlBox.Text = settings.ApiUrl;
            _api.SetBaseUrl(settings.ApiUrl);
            _loadingTheme = true;
            ThemeBox.SelectedIndex = settings.Theme == "red" ? 1 : 0;
            FontFamilyBox.SelectedIndex = string.Equals(settings.FontFamily, "Space Grotesk", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            _loadingTheme = false;
            ApplyTheme(settings.Theme == "red");
            ApplyInterfaceFont(settings.FontFamily);
        }
        catch { ApplyTheme(false); }
    }

    private void SaveLocalSettings()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        var theme = ThemeBox.SelectedIndex == 1 ? "red" : "blue";
        var fontFamily = FontFamilyBox.SelectedIndex == 1 ? "Space Grotesk" : "Segoe UI";
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new DesktopSettings(_api.BaseUrl, theme, fontFamily)));
    }

    private async Task RefreshAllAsync()
    {
        try
        {
            var healthy = await _api.CheckHealthAsync();
            SetConnectionState(healthy);
            if (!healthy)
            {
                SettingsConnectionText.Text = "API is unreachable. Start POSManager.Api and check the address.";
                return;
            }

            var previousCategoryId = ProductCategoryBox.SelectedValue is int categoryId ? categoryId : (int?)null;
            _products = await _api.GetProductsAsync();
            _categories = await _api.GetCategoriesAsync();
            if (_categories.Count == 0)
            {
                await _api.CreateCategoryAsync(new CreateCategoryDto("General", "Default store category"));
                _categories = await _api.GetCategoriesAsync();
            }
            var activeProducts = _products.Where(p => p.IsActive).ToList();
            ProductsGrid.ItemsSource = activeProducts;
            ProductsGrid.SelectedItem = activeProducts.FirstOrDefault(p => p.Id == _selectedProductId) ?? activeProducts.FirstOrDefault();
            ProductCategoryBox.ItemsSource = _categories;
            ProductCategoryBox.SelectedValue = previousCategoryId.HasValue && _categories.Any(c => c.Id == previousCategoryId.Value)
                ? previousCategoryId.Value : _categories.FirstOrDefault()?.Id;
            if (!_products.Any(p => p.Id == _inventorySelectedProductId && p.IsActive))
                _inventorySelectedProductId = _products.FirstOrDefault(p => p.IsActive)?.Id;
            UpdateInventoryProductList();
            BuildQuickAccess(await _api.GetQuickAccessAsync());
            UpdateSelectedProductPanel();
            await RefreshInventoryAsync();
            await RefreshSalesAsync();
            SettingsConnectionText.Text = $"Connected to {_api.BaseUrl}";
        }
        catch (Exception ex)
        {
            SetConnectionState(false);
            ShowError(ex);
        }
    }

    private void SetConnectionState(bool connected)
    {
        ConnectionDot.Fill = connected ? new SolidColorBrush(Color.FromRgb(34, 197, 94)) : new SolidColorBrush(Color.FromRgb(239, 68, 68));
        ConnectionText.Text = connected ? "API connected" : "API offline";
    }

    private void BuildQuickAccess(List<ProductDto> products)
    {
        QuickAccessPanel.Children.Clear();
        if (products.Count == 0)
        {
            QuickAccessPanel.Children.Add(new TextBlock
            {
                Text = "No Quick Access products yet. Mark products from the Products page.",
                Foreground = (Brush)FindResource("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(4, 10, 4, 0),
                Width = 300
            });
            return;
        }

        foreach (var product in products)
        {
            var button = new Button
            {
                Width = 150,
                Height = 94,
                Margin = new Thickness(0, 0, 10, 0),
                Padding = new Thickness(12),
                Background = (Brush)FindResource("AccentSoftBrush"),
                Foreground = (Brush)FindResource("TextBrush"),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = product.Name, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, MaxHeight = 36 },
                        new TextBlock { Text = "₦" + product.SellingPrice.ToString("N2"), Foreground = (Brush)FindResource("AccentBrush"), FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 0, 0) },
                        new TextBlock { Text = $"Stock: {product.QuantityInStock}", Foreground = (Brush)FindResource("MutedBrush"), FontSize = 10 }
                    }
                },
                Tag = product
            };
            button.Click += QuickProduct_Click;
            QuickAccessPanel.Children.Add(button);
        }
    }

    private void QuickProduct_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ProductDto product }) AddToCart(product);
        BarcodeBox.Focus();
        BarcodeBox.SelectAll();
    }

    // ---------------------------------------------------------------------
    // Search / scanning
    // ---------------------------------------------------------------------

    private async void BarcodeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SearchAndAddAsync();
        }
        else if (e.Key == Key.Down &&
                 CashierProductResultsList.Visibility == Visibility.Visible &&
                 CashierProductResultsList.Items.Count > 0)
        {
            e.Handled = true;
            CashierProductResultsList.SelectedIndex = 0;
            CashierProductResultsList.Focus();
        }
    }

    private async void SearchProduct_Click(object sender, RoutedEventArgs e)
    {
        if (CashierProductResultsList.SelectedItem is ProductDto selected)
        {
            AddFromSearch(selected);
            return;
        }
        await SearchAndAddAsync();
    }

    private void AddFromSearch(ProductDto product)
    {
        AddToCart(product);
        BarcodeBox.Clear();
        CashierProductResultsList.Visibility = Visibility.Collapsed;
        ScannerStatusText.Text = $"Added {product.Name} · scan next item";
        BarcodeBox.Focus();
    }

    private void BarcodeBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (CashierProductResultsList is null || BarcodeBox is null) return;
        var term = BarcodeBox.Text.Trim();
        if (term.Length < 2)
        {
            CashierProductResultsList.Visibility = Visibility.Collapsed;
            return;
        }
        var matches = _products.Where(p => p.IsActive &&
            (p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             (p.Barcode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
             (p.PLU?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)))
            .OrderBy(p => p.Name).Take(50).ToList();
        CashierProductResultsList.ItemsSource = matches;
        CashierProductResultsList.Visibility = matches.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (matches.Count > 0) ScannerStatusText.Text = $"{matches.Count} matching product(s) · click one to add";
    }

    private void CashierProductResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CashierProductResultsList.SelectedItem is ProductDto product)
            ScannerStatusText.Text = $"Selected {product.Name} · {product.QuantityInStock} in stock";
    }

    // One click on a result adds it to the cart.
    private void CashierProductResultsList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source) return;
        if (ItemsControl.ContainerFromElement(CashierProductResultsList, source) is ListBoxItem { DataContext: ProductDto product })
        {
            AddFromSearch(product);
            e.Handled = true;
        }
    }

    private void CashierProductResultsList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && CashierProductResultsList.SelectedItem is ProductDto product)
        {
            AddFromSearch(product);
            e.Handled = true;
        }
    }

    private async Task SearchAndAddAsync()
    {
        var term = BarcodeBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(term)) return;
        try
        {
            var exact = _products.FirstOrDefault(p => p.IsActive &&
                (p.Barcode?.Equals(term, StringComparison.OrdinalIgnoreCase) == true ||
                 p.PLU?.Equals(term, StringComparison.OrdinalIgnoreCase) == true));
            if (exact is not null)
            {
                AddFromSearch(exact);
                return;
            }
            var matches = _products.Where(p => p.IsActive &&
                (p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                 (p.Barcode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                 (p.PLU?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)))
                .OrderBy(p => p.Name).Take(50).ToList();

            if (matches.Count > 1)
            {
                CashierProductResultsList.ItemsSource = matches;
                CashierProductResultsList.Visibility = Visibility.Visible;
                ScannerStatusText.Text = $"{matches.Count} matching products · choose the correct item";
                return;
            }

            ProductDto? product = matches.FirstOrDefault();
            if (product is null)
            {
                try { product = await _api.FindBarcodeAsync(term); }
                catch { /* Keep the local search result empty; the not-found message below is clearer. */ }
            }

            if (product is null)
            {
                ScannerStatusText.Text = "No product found · check barcode or register item";
                MessageBox.Show("No active product matched that barcode, PLU or name.", "Product not found", MessageBoxButton.OK, MessageBoxImage.Information);
                BarcodeBox.Focus();
                BarcodeBox.SelectAll();
                return;
            }
            AddFromSearch(product);
        }
        catch (Exception ex)
        {
            ScannerStatusText.Text = "Scan failed · check connection and barcode";
            ShowError(ex);
            BarcodeBox.Focus();
            BarcodeBox.SelectAll();
        }
    }

    // ---------------------------------------------------------------------
    // Cart
    // ---------------------------------------------------------------------

    private void Cart_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
            foreach (CartLine line in e.NewItems)
                line.PropertyChanged += CartLine_PropertyChanged;
        UpdateCartSummary();
    }

    private void CartLine_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // CartLine raises LineTotal right after Quantity changes.
        if (e.PropertyName == nameof(CartLine.LineTotal))
            UpdateCartSummary();
    }

    private void AddToCart(ProductDto product)
    {
        if (product.QuantityInStock <= 0)
        {
            MessageBox.Show($"{product.Name} is out of stock.", "Stock unavailable", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var existing = _cart.FirstOrDefault(x => x.ProductId == product.Id);
        if (existing is not null)
        {
            if (existing.Quantity >= product.QuantityInStock)
            {
                MessageBox.Show("The cart quantity cannot exceed available stock.", "Insufficient stock", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            existing.Quantity++;
            CartList.ScrollIntoView(existing);
        }
        else
        {
            var line = new CartLine { ProductId = product.Id, Name = product.Name, Barcode = product.Barcode, UnitPrice = product.SellingPrice };
            _cart.Add(line);
            CartList.ScrollIntoView(line);
        }
    }

    private decimal Subtotal => _cart.Sum(x => x.LineTotal);
    private decimal DiscountPercent => (DiscountPercentBox.SelectedItem as ComboBoxItem)?.Content?.ToString()?.TrimEnd('%') is string value && decimal.TryParse(value, out var percent) ? percent : 0;
    private decimal DiscountAmount => decimal.Round(Subtotal * DiscountPercent / 100m, 2);
    private decimal Total => Math.Max(0, Subtotal - DiscountAmount);

    private void UpdateCartSummary()
    {
        // XAML can raise events (e.g. the discount combo) before later controls exist.
        if (SubtotalText is null || TotalText is null || CartCountText is null ||
            EmptyCartPanel is null || PaymentBalanceText is null) return;

        SubtotalText.Text = "₦" + Subtotal.ToString("N2");
        TotalText.Text = "₦" + Total.ToString("N2");
        CartCountText.Text = $"{_cart.Sum(x => x.Quantity)} item(s) in cart";
        EmptyCartPanel.Visibility = _cart.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // Keep the suggested tender synchronized with the discounted total.
        // If a cashier has manually entered a different amount, preserve it.
        if (PaymentAmountBox is not null)
        {
            var currentIsSuggested = !decimal.TryParse(PaymentAmountBox.Text, out var currentAmount)
                || currentAmount == _lastSuggestedPaymentAmount;
            if (currentIsSuggested)
            {
                _updatingPaymentAmount = true;
                PaymentAmountBox.Text = Total.ToString("0.00");
                _lastSuggestedPaymentAmount = Total;
                _updatingPaymentAmount = false;
            }
        }
        UpdatePaymentBalance();
    }

    private void PaymentAmountBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_updatingPaymentAmount)
            UpdatePaymentBalance();
    }

    private void SecondaryPaymentAmountBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdatePaymentBalance();
        if (CheckoutOverlay?.Visibility == Visibility.Visible) UpdateCheckoutChange();
    }

    private void UpdatePaymentBalance()
    {
        if (PaymentBalanceText is null || PaymentAmountBox is null || SecondaryPaymentAmountBox is null) return;
        var first = decimal.TryParse(PaymentAmountBox.Text, out var firstAmount) ? firstAmount : 0m;
        var second = decimal.TryParse(SecondaryPaymentAmountBox.Text, out var secondAmount) ? secondAmount : 0m;
        var difference = first + second - Total;
        PaymentBalanceText.Text = difference >= 0
            ? "Change: ₦" + difference.ToString("N2")
            : "Remaining: ₦" + Math.Abs(difference).ToString("N2");
        PaymentBalanceText.Foreground = difference >= 0
            ? (Brush)FindResource("AccentBrush")
            : (Brush)FindResource("MutedBrush");
    }

    private void DiscountPercentBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateCartSummary();

    private void ClearCart_Click(object sender, RoutedEventArgs e)
    {
        _cart.Clear();
        DiscountPercentBox.SelectedIndex = 0;
        _lastSuggestedPaymentAmount = 0m;
        PaymentAmountBox.Text = "0";
        SecondaryPaymentAmountBox.Text = "0";
        UpdateCartSummary();
        BarcodeBox.Focus();
    }

    // Per-row controls ------------------------------------------------------

    private void CartLineIncrease_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: CartLine line }) return;
        var product = _products.FirstOrDefault(p => p.Id == line.ProductId);
        if (product is null || line.Quantity >= product.QuantityInStock)
        {
            MessageBox.Show("There is not enough stock to increase this quantity.", "Stock limit", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        line.Quantity++;
    }

    private void CartLineDecrease_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: CartLine line }) return;
        if (line.Quantity <= 1) _cart.Remove(line);
        else line.Quantity--;
    }

    private void CartLineRemove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: CartLine line })
            _cart.Remove(line);
        BarcodeBox.Focus();
    }

    private void CartQuantity_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox box)
            box.SelectAll();
    }

    private void CartQuantity_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = e.Text.Any(character => !char.IsDigit(character));
    }

    private void CartQuantity_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Enter commits the typed quantity (focus leaves the box, which triggers LostFocus).
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            BarcodeBox.Focus();
            BarcodeBox.SelectAll();
        }
    }

    private void CartQuantity_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox box || box.DataContext is not CartLine line) return;

        if (!int.TryParse(box.Text, out var requestedQuantity))
        {
            box.Text = line.Quantity.ToString();
            return;
        }

        var product = _products.FirstOrDefault(p => p.Id == line.ProductId);
        requestedQuantity = Math.Max(1, requestedQuantity);

        if (product is not null && requestedQuantity > product.QuantityInStock)
        {
            requestedQuantity = Math.Max(1, product.QuantityInStock);
            MessageBox.Show($"Only {product.QuantityInStock} unit(s) of {product.Name} are available.", "Stock limit", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        line.Quantity = requestedQuantity;
        box.Text = line.Quantity.ToString();
    }

    // ---------------------------------------------------------------------
    // Checkout
    // ---------------------------------------------------------------------

    private void Checkout_Click(object sender, RoutedEventArgs e)
    {
        if (_cart.Count == 0)
        {
            MessageBox.Show("Add at least one product before checkout.", "Empty cart", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        CheckoutItemsPanel.ItemsSource = _cart;
        CheckoutTotalText.Text = "₦" + Total.ToString("N2");
        CheckoutPaidBox.Text = PaymentAmountBox.Text;
        UpdateCheckoutChange();
        CheckoutOverlay.Visibility = Visibility.Visible;
        CheckoutPaidBox.Focus();
        CheckoutPaidBox.SelectAll();
    }

    private void CloseCheckout_Click(object sender, RoutedEventArgs e) =>
        CheckoutOverlay.Visibility = Visibility.Collapsed;

    private void CheckoutPaidBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (PaymentAmountBox is null || CheckoutPaidBox is null) return;
        PaymentAmountBox.Text = CheckoutPaidBox.Text;
        UpdateCheckoutChange();
    }

    private void UpdateCheckoutChange()
    {
        // WPF can fire TextChanged before all XAML controls are initialized.
        if (CheckoutPaidBox is null || CheckoutChangeText is null)
            return;

        var paid = decimal.TryParse(CheckoutPaidBox.Text, out var amount)
            ? amount : 0m;

        var balance = paid +
            (decimal.TryParse(SecondaryPaymentAmountBox?.Text, out var second) ? second : 0m)
            - Total;

        CheckoutChangeText.Text = balance >= 0
            ? "Change: ₦" + balance.ToString("N2")
            : "Due: ₦" + Math.Abs(balance).ToString("N2");

        CheckoutChangeText.Foreground = balance >= 0
            ? (Brush)FindResource("AccentBrush")
            : (Brush)FindResource("MutedBrush");

        if (CheckoutTotalText is not null)
            CheckoutTotalText.Text = "₦" + Total.ToString("N2");
    }

    private async void ConfirmCheckout_Click(object sender, RoutedEventArgs e)
    {
        PaymentAmountBox.Text = CheckoutPaidBox.Text;
        if (_cart.Count == 0)
        {
            MessageBox.Show("Add at least one product before checkout.", "Empty cart", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var discountAmount = DiscountAmount;
        if (!decimal.TryParse(PaymentAmountBox.Text, out var paid) || paid < 0)
        {
            MessageBox.Show("Enter a valid amount received.", "Payment required", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!decimal.TryParse(SecondaryPaymentAmountBox.Text, out var secondaryPaid) || secondaryPaid < 0)
        {
            MessageBox.Show("Enter a valid non-negative second payment amount.", "Invalid payment", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (paid + secondaryPaid < Total)
        {
            MessageBox.Show($"The payment is short by ₦{(Total - paid - secondaryPaid):N2}. Adjust the amount received or add a second payment.", "Insufficient payment", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (paid <= 0 && secondaryPaid <= 0)
        {
            MessageBox.Show("Enter an amount for at least one payment method.", "Payment required", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        try
        {
            var method = (PaymentMethodBox.SelectedItem as ComboBoxItem)?.Tag is string tag
                ? int.Parse(tag)
                : Convert.ToInt32((PaymentMethodBox.SelectedItem as ComboBoxItem)?.Tag ?? 1);
            var payments = new List<CreatePaymentDto>();
            if (paid > 0)
                payments.Add(new CreatePaymentDto(method, paid, NullIfEmpty(PaymentReferenceBox.Text)));
            if (secondaryPaid > 0)
            {
                var secondaryMethod = Convert.ToInt32((SecondaryPaymentMethodBox.SelectedItem as ComboBoxItem)?.Tag ?? "2");
                payments.Add(new CreatePaymentDto(secondaryMethod, secondaryPaid, null));
            }
            var request = new CreateSaleDto(
                _cart.Select(x => new CreateSaleItemDto(x.ProductId, x.Quantity)).ToList(),
                discountAmount,
                payments);
            var sale = await _api.CheckoutAsync(request);
            MessageBox.Show(
                $"Sale completed successfully.\n\nReceipt: {sale.ReceiptNumber}\nTotal: ₦{sale.TotalAmount:N2}\nPaid: ₦{sale.AmountPaid:N2}\nChange: ₦{sale.Change:N2}",
                "Checkout complete", MessageBoxButton.OK, MessageBoxImage.Information);
            CheckoutOverlay.Visibility = Visibility.Collapsed;
            _cart.Clear();
            DiscountPercentBox.SelectedIndex = 0;
            _lastSuggestedPaymentAmount = 0m;
            PaymentAmountBox.Text = "0";
            PaymentReferenceBox.Clear();
            SecondaryPaymentAmountBox.Text = "0";
            UpdateCartSummary();
            await RefreshAllAsync();
            BarcodeBox.Focus();
            ShowReceiptPreview(sale);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    // ---------------------------------------------------------------------
    // Products
    // ---------------------------------------------------------------------

    private async void CreateProduct_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ProductNameBox.Text) || ProductCategoryBox.SelectedValue is null)
        {
            MessageBox.Show("Enter a product name and choose a category.", "Missing information", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!decimal.TryParse(PurchasePriceBox.Text, out var cost) ||
            !decimal.TryParse(SellingPriceBox.Text, out var price) ||
            !int.TryParse(OpeningStockBox.Text, out var stock) || cost < 0 || price < 0 || stock < 0)
        {
            MessageBox.Show("Enter valid non-negative prices and opening stock.", "Invalid product values", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        try
        {
            var name = ProductNameBox.Text.Trim();
            var barcode = NullIfEmpty(ProductBarcodeBox.Text);
            var plu = NullIfEmpty(ProductPluBox.Text);
            var categoryId = Convert.ToInt32(ProductCategoryBox.SelectedValue);
            if (_editingProductId.HasValue)
            {
                var existingProduct = _products.First(p => p.Id == _editingProductId.Value);
                await _api.UpdateProductAsync(_editingProductId.Value, new UpdateProductDto(
                    name, barcode, plu, cost, price, existingProduct.QuantityInStock, categoryId,
                    ProductQuickAccessCheck.IsChecked == true));
            }
            else
            {
                await _api.CreateProductAsync(new CreateProductDto(
                    name, barcode, plu, cost, price, stock, categoryId, ProductQuickAccessCheck.IsChecked == true));
            }
            var wasEditing = _editingProductId.HasValue;
            _editingProductId = null;
            _editingQuickAccess = false;
            SaveProductButton.Content = "Save product";
            OpeningStockBox.IsEnabled = true;
            OpeningStockBox.ToolTip = "Opening quantity for a new product";
            ProductQuickAccessCheck.IsChecked = false;
            ProductNameBox.Clear(); ProductBarcodeBox.Clear(); ProductPluBox.Clear();
            PurchasePriceBox.Text = "0"; SellingPriceBox.Text = "0"; OpeningStockBox.Text = "0";
            await RefreshAllAsync();
            MessageBox.Show(wasEditing ? "Product updated." : "Product created.", "Catalogue updated", MessageBoxButton.OK, MessageBoxImage.Information);
            ProductNameBox.Focus();
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void EditProduct_Click(object sender, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not ProductDto product)
        {
            MessageBox.Show("Select a product first.", "No product selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _editingProductId = product.Id;
        _editingQuickAccess = product.IsQuickAccess;
        ProductQuickAccessCheck.IsChecked = product.IsQuickAccess;
        ProductNameBox.Text = product.Name;
        ProductBarcodeBox.Text = product.Barcode ?? "";
        ProductPluBox.Text = product.PLU ?? "";
        PurchasePriceBox.Text = product.PurchasePrice.ToString("0.00");
        SellingPriceBox.Text = product.SellingPrice.ToString("0.00");
        OpeningStockBox.Text = product.QuantityInStock.ToString();
        OpeningStockBox.IsEnabled = false;
        OpeningStockBox.ToolTip = "Use Inventory > Stock count to change stock and preserve movement history.";
        ProductCategoryBox.SelectedValue = product.CategoryId;
        SaveProductButton.Content = "Update product";
        ProductNameBox.Focus();
    }

    private async void CreateCategory_Click(object sender, RoutedEventArgs e)
    {
        var name = NewCategoryNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("Enter a category name.", "Category name required", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var created = await _api.CreateCategoryAsync(new CreateCategoryDto(name, null));
            NewCategoryNameBox.Clear();
            await RefreshAllAsync();
            ProductCategoryBox.SelectedValue = created.Id;
            MessageBox.Show("Category created and selected for your product.", "Category created", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void ToggleQuickAccess_Click(object sender, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not ProductDto product)
        {
            MessageBox.Show("Select a product first.", "No product selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try { await _api.SetQuickAccessAsync(product.Id, !product.IsQuickAccess); await RefreshAllAsync(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void DeactivateProduct_Click(object sender, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not ProductDto product) return;
        if (MessageBox.Show($"Deactivate {product.Name}? It will no longer be available at checkout.", "Confirm deactivation", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try { await _api.DeactivateProductAsync(product.Id); await RefreshAllAsync(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ProductFilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (ProductsGrid is null) return;
        var term = ProductFilterBox.Text.Trim();
        var filtered = _products.Where(p => p.IsActive &&
            (p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             (p.Barcode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
             (p.PLU?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
             (_categories.FirstOrDefault(category => category.Id == p.CategoryId)?.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)))
            .ToList();
        ProductsGrid.ItemsSource = filtered;
        ProductsGrid.SelectedItem = filtered.FirstOrDefault();
        UpdateSelectedProductPanel();
    }

    private void ProductsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is ProductDto product) _selectedProductId = product.Id;
        UpdateSelectedProductPanel();
    }

    private void UpdateSelectedProductPanel()
    {
        if (SelectedProductNameText is null) return;
        if (ProductsGrid.SelectedItem is not ProductDto product)
        {
            SelectedProductNameText.Text = "Select a product";
            SelectedProductCodeText.Text = "Barcode and PLU details appear here";
            SelectedSellingPriceText.Text = "₦0.00";
            SelectedCostText.Text = "₦0.00";
            SelectedMarginText.Text = "₦0.00";
            SelectedStockText.Text = "0 units";
            SelectedStockValueText.Text = "Stock cost value: ₦0.00";
            SelectedRetailValueText.Text = "Potential retail value: ₦0.00";
            SelectedStockStatusText.Text = "Select a product to inspect stock";
            QuickAccessActionButton.Content = "＋ Add to Quick Access";
            QuickAccessActionButton.IsEnabled = false;
            return;
        }

        _selectedProductId = product.Id;
        var margin = product.SellingPrice - product.PurchasePrice;
        var marginPercent = product.SellingPrice <= 0 ? 0 : margin / product.SellingPrice * 100;
        var stockCostValue = product.QuantityInStock * product.PurchasePrice;
        var retailValue = product.QuantityInStock * product.SellingPrice;
        SelectedProductNameText.Text = product.Name;
        SelectedProductCodeText.Text = "Barcode: " + (product.Barcode ?? "Not assigned") + "   ·   PLU: " + (product.PLU ?? "Not assigned") + "\n" + product.CategoryName;
        SelectedSellingPriceText.Text = "₦" + product.SellingPrice.ToString("N2");
        SelectedCostText.Text = "₦" + product.PurchasePrice.ToString("N2");
        SelectedMarginText.Text = "₦" + margin.ToString("N2") + "  (" + marginPercent.ToString("N1") + "%)";
        SelectedStockText.Text = product.QuantityInStock.ToString("N0") + " units";
        SelectedStockValueText.Text = "Stock cost value: ₦" + stockCostValue.ToString("N2");
        SelectedRetailValueText.Text = "Potential retail value: ₦" + retailValue.ToString("N2");
        SelectedStockStatusText.Text = product.QuantityInStock <= 5 ? "LOW STOCK · Reorder soon" : "STOCK LEVEL HEALTHY";
        SelectedStockStatusText.Foreground = product.QuantityInStock <= 5
            ? new SolidColorBrush(Color.FromRgb(217, 119, 6))
            : new SolidColorBrush(Color.FromRgb(22, 163, 74));
        QuickAccessActionButton.Content = product.IsQuickAccess ? "✓ Remove from Quick Access" : "＋ Add to Quick Access";
        QuickAccessActionButton.IsEnabled = true;
    }

    private async void ToggleSelectedQuickAccess_Click(object sender, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not ProductDto product) return;
        try
        {
            await _api.SetQuickAccessAsync(product.Id, !product.IsQuickAccess);
            await RefreshAllAsync();
            var updated = (ProductsGrid.ItemsSource as IEnumerable<ProductDto>)?.FirstOrDefault(p => p.Id == product.Id);
            if (updated is not null) ProductsGrid.SelectedItem = updated;
            UpdateSelectedProductPanel();
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void SalesFilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (SalesGrid is null) return;
        var term = SalesFilterBox.Text.Trim();
        SalesGrid.ItemsSource = _sales.Where(s =>
            s.ReceiptNumber.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void ManageQuickAccess_Click(object sender, RoutedEventArgs e)
    {
        Navigate(1, "Product catalogue", "Select a product and add or remove it from cashier Quick Access.");
        if (ProductsGrid.Items.Count > 0 && ProductsGrid.SelectedItem is null) ProductsGrid.SelectedIndex = 0;
        UpdateSelectedProductPanel();
    }

    private void ProductsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ProductsGrid.SelectedItem is ProductDto)
            EditProduct_Click(sender, e);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.B && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Checkout_Click(sender, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.F2)
        {
            BarcodeBox.Focus();
            BarcodeBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.F4)
        {
            Checkout_Click(sender, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (CheckoutOverlay.Visibility == Visibility.Visible)
            {
                CheckoutOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
            }
            else if (BarcodeBox.IsKeyboardFocusWithin || CashierProductResultsList.IsKeyboardFocusWithin)
            {
                BarcodeBox.Clear();
                CashierProductResultsList.Visibility = Visibility.Collapsed;
                BarcodeBox.Focus();
                e.Handled = true;
            }
        }
    }

    private void CancelProductEdit_Click(object sender, RoutedEventArgs e)
    {
        _editingProductId = null;
        _editingQuickAccess = false;
        SaveProductButton.Content = "Save product";
        OpeningStockBox.IsEnabled = true;
        OpeningStockBox.ToolTip = "Opening quantity for a new product";
        ProductQuickAccessCheck.IsChecked = false;
        ProductNameBox.Clear();
        ProductBarcodeBox.Clear();
        ProductPluBox.Clear();
        PurchasePriceBox.Text = "0";
        SellingPriceBox.Text = "0";
        OpeningStockBox.Text = "0";
        if (_categories.Count > 0) ProductCategoryBox.SelectedIndex = 0;
        ProductNameBox.Focus();
    }

    // ---------------------------------------------------------------------
    // Inventory
    // ---------------------------------------------------------------------

    private void InventoryProductSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (InventoryProductsList is null) return;
        UpdateInventoryProductList();
    }

    private void UpdateInventoryProductList()
    {
        if (InventoryProductsList is null) return;
        var term = InventoryProductSearchBox?.Text.Trim() ?? "";
        var matches = _products.Where(p => p.IsActive &&
            (string.IsNullOrWhiteSpace(term) ||
             p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             (p.Barcode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
             (p.PLU?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)))
            .OrderBy(p => p.Name)
            .ToList();

        InventoryProductsList.ItemsSource = matches;
        var selected = matches.FirstOrDefault(p => p.Id == _inventorySelectedProductId)
            ?? matches.FirstOrDefault();
        InventoryProductsList.SelectedItem = selected;
        if (selected is null)
        {
            _inventorySelectedProductId = null;
            UpdateInventoryProductSummary(null);
        }
    }

    private void InventoryProductsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (InventoryProductsList.SelectedItem is ProductDto product)
        {
            _inventorySelectedProductId = product.Id;
            UpdateInventoryProductSummary(product);
        }
        else if (InventoryProductsList.Items.Count == 0)
        {
            UpdateInventoryProductSummary(null);
        }
    }

    private void UpdateInventoryProductSummary(ProductDto? product)
    {
        if (InventorySelectedNameText is null) return;
        if (product is null)
        {
            InventorySelectedNameText.Text = "No matching product";
            InventorySelectedCodeText.Text = "Try another name, barcode or PLU.";
            InventorySelectedStockText.Text = "—";
            InventorySelectedPriceText.Text = "—";
            InventorySelectedStatusText.Text = "No product selected. Stock movement is disabled until you select one.";
            InventorySelectedStatusText.Foreground = (Brush)FindResource("MutedBrush");
            return;
        }

        InventorySelectedNameText.Text = product.Name;
        InventorySelectedCodeText.Text = $"Barcode: {product.Barcode ?? "Not assigned"}  ·  PLU: {product.PLU ?? "Not assigned"}";
        InventorySelectedStockText.Text = product.QuantityInStock.ToString("N0") + " units";
        InventorySelectedPriceText.Text = "₦" + product.SellingPrice.ToString("N2");
        var low = product.QuantityInStock <= 5;
        InventorySelectedStatusText.Text = low ? "LOW STOCK · Reorder or restock this item." : "Stock level healthy.";
        InventorySelectedStatusText.Foreground = low
            ? new SolidColorBrush(Color.FromRgb(217, 119, 6))
            : new SolidColorBrush(Color.FromRgb(22, 163, 74));
    }

    private async void AdjustStock_Click(object sender, RoutedEventArgs e)
    {
        if (InventoryProductsList.SelectedItem is not ProductDto selectedProduct ||
            !int.TryParse(MovementQuantityBox.Text, out var quantity) || quantity <= 0)
        {
            MessageBox.Show("Search for and select a product, then enter a quantity greater than zero.", "Invalid stock movement", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        try
        {
            var typeTag = (MovementTypeBox.SelectedItem as ComboBoxItem)?.Tag;
            var type = Convert.ToInt32(typeTag ?? 1);
            var productId = selectedProduct.Id;
            await _api.AdjustStockAsync(productId, new AdjustStockDto(type, quantity, NullIfEmpty(MovementNoteBox.Text)));
            MovementQuantityBox.Text = "1"; MovementNoteBox.Clear();
            await RefreshAllAsync();
            MessageBox.Show("Stock movement saved and inventory updated.", "Inventory updated", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async Task RefreshInventoryAsync()
    {
        LowStockGrid.ItemsSource = await _api.GetLowStockAsync();
        MovementsGrid.ItemsSource = await _api.GetMovementsAsync();
        BuildInventoryStockChart();
    }

    private void InventoryStockChart_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (InventoryStockChart is not null) BuildInventoryStockChart();
    }

    private void BuildInventoryStockChart()
    {
        if (InventoryStockChart is null) return;
        InventoryStockChart.Children.Clear();

        var items = _products.Where(p => p.IsActive)
            .OrderBy(p => p.QuantityInStock)
            .ThenBy(p => p.Name)
            .Take(6)
            .ToList();
        if (items.Count == 0) return;

        var width = Math.Max(260, InventoryStockChart.ActualWidth);
        var height = Math.Max(90, InventoryStockChart.ActualHeight);
        const double left = 8, right = 8, top = 8, bottom = 25;
        var plotHeight = height - top - bottom;
        var slot = (width - left - right) / items.Count;
        var max = Math.Max(1, items.Max(p => p.QuantityInStock));
        var barWidth = Math.Min(34, slot * 0.48);

        for (var i = 0; i < items.Count; i++)
        {
            var product = items[i];
            var barHeight = Math.Max(3, plotHeight * product.QuantityInStock / max);
            var x = left + slot * i + (slot - barWidth) / 2;
            var y = top + plotHeight - barHeight;
            var bar = new System.Windows.Shapes.Border
            {
                Width = barWidth,
                Height = barHeight,
                CornerRadius = new CornerRadius(5, 5, 2, 2),
                Background = product.QuantityInStock <= 5
                    ? new SolidColorBrush(Color.FromRgb(245, 158, 11))
                    : new SolidColorBrush(Color.FromRgb(45, 177, 151)),
                ToolTip = $"{product.Name}: {product.QuantityInStock} units"
            };
            Canvas.SetLeft(bar, x);
            Canvas.SetTop(bar, y);
            InventoryStockChart.Children.Add(bar);

            var quantity = new TextBlock
            {
                Text = product.QuantityInStock.ToString("N0"),
                Width = slot,
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("TextBrush"),
                TextAlignment = TextAlignment.Center
            };
            Canvas.SetLeft(quantity, left + slot * i);
            Canvas.SetTop(quantity, Math.Max(0, y - 15));
            InventoryStockChart.Children.Add(quantity);

            var label = new TextBlock
            {
                Text = product.Name.Length > 11 ? product.Name[..10] + "…" : product.Name,
                Width = slot,
                FontSize = 8,
                Foreground = (Brush)FindResource("MutedBrush"),
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Canvas.SetLeft(label, left + slot * i);
            Canvas.SetTop(label, height - bottom + 5);
            InventoryStockChart.Children.Add(label);
        }
    }

    // ---------------------------------------------------------------------
    // Sales + charts
    // ---------------------------------------------------------------------

    private async Task RefreshSalesAsync()
    {
        _sales = await _api.GetSalesAsync();
        SalesGrid.ItemsSource = _sales;
        var revenue = _sales.Sum(s => s.TotalAmount);
        SalesTotalText.Text = "₦" + revenue.ToString("N2");
        SalesCountText.Text = _sales.Count.ToString("N0");
        SalesAverageText.Text = "₦" + (_sales.Count == 0 ? 0 : revenue / _sales.Count).ToString("N2");
        var soldItems = _sales.SelectMany(s => s.Items).ToList();
        SalesUnitsText.Text = soldItems.Sum(i => i.Quantity).ToString("N0");
        var topProduct = soldItems.GroupBy(i => i.ProductName)
            .Select(g => new { Name = g.Key, Quantity = g.Sum(i => i.Quantity) })
            .OrderByDescending(g => g.Quantity).FirstOrDefault();
        SalesTopProductText.Text = topProduct is null ? "—" : $"{topProduct.Name} ({topProduct.Quantity})";
        BuildSalesChart();
    }

    private void BuildSalesChart()
    {
        var days = Enumerable.Range(0, 7)
            .Select(offset => DateTime.Today.AddDays(offset - 6))
            .ToList();
        var revenue = days.Select(day => _sales
            .Where(s => DateTime.SpecifyKind(s.SoldAt, DateTimeKind.Utc).ToLocalTime().Date == day.Date)
            .Sum(s => s.TotalAmount)).ToList();
        var units = days.Select(day => _sales
            .Where(s => DateTime.SpecifyKind(s.SoldAt, DateTimeKind.Utc).ToLocalTime().Date == day.Date)
            .SelectMany(s => s.Items).Sum(item => item.Quantity)).ToList();
        var labels = days.Select(day => day.ToString("ddd")).ToList();
        DrawLineChart(RevenueLineChart, revenue.Select(value => (double)value).ToList(), labels,
            value => "₦" + value.ToString("N0"));
        DrawLineChart(UnitsLineChart, units.Select(value => (double)value).ToList(), labels,
            value => value.ToString("N0") + " units");
    }

    private void SalesChartCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (RevenueLineChart is null || UnitsLineChart is null) return;
        BuildSalesChart();
    }

    private void DrawLineChart(Canvas canvas, List<double> values, List<string> labels, Func<double, string> formatValue)
    {
        canvas.Children.Clear();
        var width = Math.Max(320, canvas.ActualWidth);
        var height = Math.Max(150, canvas.ActualHeight);
        const double left = 34;
        const double right = 18;
        const double top = 20;
        const double bottom = 28;
        var plotWidth = width - left - right;
        var plotHeight = height - top - bottom;
        var max = Math.Max(1d, values.DefaultIfEmpty(0).Max() * 1.18d);

        for (var grid = 0; grid <= 3; grid++)
        {
            var y = top + plotHeight * grid / 3d;
            canvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = left,
                X2 = width - right,
                Y1 = y,
                Y2 = y,
                Stroke = (Brush)FindResource("BorderBrush"),
                StrokeThickness = 1
            });
        }

        var points = values.Select((value, index) => new Point(
            left + (labels.Count <= 1 ? plotWidth / 2 : plotWidth * index / (labels.Count - 1)),
            top + plotHeight * (1d - value / max))).ToList();

        for (var index = 0; index < points.Count - 1; index++)
        {
            canvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = points[index].X,
                Y1 = points[index].Y,
                X2 = points[index + 1].X,
                Y2 = points[index + 1].Y,
                Stroke = (Brush)FindResource("AccentBrush"),
                StrokeThickness = 3,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
        }

        for (var index = 0; index < points.Count; index++)
        {
            var point = points[index];
            var marker = new System.Windows.Shapes.Ellipse
            {
                Width = 9,
                Height = 9,
                Fill = (Brush)FindResource("AccentBrush"),
                Stroke = (Brush)FindResource("SurfaceBrush"),
                StrokeThickness = 2,
                ToolTip = $"{labels[index]}: {formatValue(values[index])}"
            };
            Canvas.SetLeft(marker, point.X - 4.5);
            Canvas.SetTop(marker, point.Y - 4.5);
            canvas.Children.Add(marker);

            var dayLabel = new TextBlock
            {
                Text = labels[index],
                FontSize = 9,
                Foreground = (Brush)FindResource("MutedBrush"),
                Width = 34,
                TextAlignment = TextAlignment.Center
            };
            Canvas.SetLeft(dayLabel, point.X - 17);
            Canvas.SetTop(dayLabel, height - bottom + 5);
            canvas.Children.Add(dayLabel);

            if (values[index] > 0)
            {
                var valueLabel = new TextBlock
                {
                    Text = formatValue(values[index]),
                    FontSize = 8,
                    Foreground = (Brush)FindResource("TextBrush"),
                    Width = 70,
                    TextAlignment = TextAlignment.Center
                };
                Canvas.SetLeft(valueLabel, Math.Clamp(point.X - 35, 0, width - 70));
                Canvas.SetTop(valueLabel, Math.Max(0, point.Y - 19));
                canvas.Children.Add(valueLabel);
            }
        }
    }

    private async void RefreshInventory_Click(object sender, RoutedEventArgs e)
    {
        try { await RefreshInventoryAsync(); }
        catch (Exception ex) { ShowError(ex); }
    }

    // ---------------------------------------------------------------------
    // Receipts
    // ---------------------------------------------------------------------

    private void ViewReceipt_Click(object sender, RoutedEventArgs e)
    {
        if (SalesGrid.SelectedItem is not SaleDto sale)
        {
            MessageBox.Show("Select a sale to view its receipt.", "No sale selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        ShowReceiptPreview(sale);
    }

    private void ShowReceiptPreview(SaleDto sale)
    {
        var lines = sale.Items.Select(i => $"{i.ProductName}  x{i.Quantity}   ₦{i.LineTotal:N2}");
        var payments = sale.Payments.Select(p => $"{PaymentName(p.Method)}   ₦{p.Amount:N2}");
        var receipt = $"                 POSMANAGER\n                 SALES RECEIPT\n========================================\nReceipt: {sale.ReceiptNumber}\nDate:    {sale.SoldAt:g}\n----------------------------------------\n{string.Join("\n", lines)}\n----------------------------------------\nSubtotal: ₦{sale.Subtotal:N2}\nDiscount: ₦{sale.DiscountAmount:N2}\nTOTAL:    ₦{sale.TotalAmount:N2}\n\nPAYMENTS\n{string.Join("\n", payments)}\nPaid:     ₦{sale.AmountPaid:N2}\nChange:   ₦{sale.Change:N2}\n\n          THANK YOU. COME AGAIN!";
        var preview = new Window { Title = $"Receipt · {sale.ReceiptNumber}", Owner = this, Width = 440, Height = 680, MinWidth = 360, MinHeight = 480, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = (Brush)FindResource("SurfaceBrush") };
        var layout = new DockPanel { Margin = new Thickness(18) };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var close = new Button { Content = "Close", Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(0, 0, 8, 0) };
        close.Click += (_, _) => preview.Close();
        var print = new Button { Content = "Print receipt", Padding = new Thickness(18, 8, 18, 8) };
        print.Click += (_, _) => PrintSaleReceipt(sale);
        var save = new Button { Content = "Save receipt", Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(0, 0, 8, 0), Background = (Brush)FindResource("AccentSoftBrush"), Foreground = (Brush)FindResource("AccentBrush") };
        save.Click += (_, _) => SaveSaleReceipt(sale, receipt);
        actions.Children.Add(save); actions.Children.Add(close); actions.Children.Add(print);
        DockPanel.SetDock(actions, Dock.Bottom);
        layout.Children.Add(actions);
        layout.Children.Add(new TextBox { Text = receipt, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, FontFamily = new FontFamily("Consolas"), FontSize = 12, BorderThickness = new Thickness(0), Background = (Brush)FindResource("AppBackgroundBrush"), Padding = new Thickness(14), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 0, 12) });
        preview.Content = layout;
        preview.ShowDialog();
    }

    private void SaveSaleReceipt(SaleDto sale, string receipt)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save sales receipt",
            FileName = $"Receipt-{sale.ReceiptNumber}.txt",
            DefaultExt = ".txt",
            Filter = "Text receipt (*.txt)|*.txt|All files (*.*)|*.*",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) == true)
            File.WriteAllText(dialog.FileName, receipt);
    }

    private void PrintReceipt_Click(object sender, RoutedEventArgs e)
    {
        if (SalesGrid.SelectedItem is not SaleDto sale)
        {
            MessageBox.Show("Select a completed sale first.", "No sale selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        PrintSaleReceipt(sale);
    }

    private void PrintSaleReceipt(SaleDto sale)
    {
        var document = new FlowDocument
        {
            PagePadding = new Thickness(28),
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11,
            ColumnWidth = 360
        };
        void AddLine(string value, bool bold = false, double size = 11)
        {
            var paragraph = new Paragraph(new Run(value))
            {
                Margin = new Thickness(0, 2, 0, 2),
                FontSize = size,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal
            };
            document.Blocks.Add(paragraph);
        }

        AddLine("             POSMANAGER", true, 16);
        AddLine("              SALES RECEIPT", true, 11);
        AddLine("----------------------------------------");
        AddLine($"Receipt: {sale.ReceiptNumber}");
        AddLine($"Date:    {sale.SoldAt:g}");
        AddLine("----------------------------------------");
        foreach (var item in sale.Items)
        {
            AddLine(item.ProductName);
            AddLine($"  {item.Quantity} x ₦{item.UnitPrice:N2}             ₦{item.LineTotal:N2}");
        }
        AddLine("----------------------------------------");
        AddLine($"Subtotal:                 ₦{sale.Subtotal:N2}");
        AddLine($"Discount:                  ₦{sale.DiscountAmount:N2}");
        AddLine($"TOTAL:                    ₦{sale.TotalAmount:N2}", true, 14);
        AddLine("");
        foreach (var payment in sale.Payments)
            AddLine($"{PaymentName(payment.Method)}:                 ₦{payment.Amount:N2}");
        AddLine($"Paid:                     ₦{sale.AmountPaid:N2}");
        AddLine($"Change:                   ₦{sale.Change:N2}");
        AddLine("");
        AddLine("          THANK YOU. COME AGAIN!", true);

        var dialog = new PrintDialog();
        if (dialog.ShowDialog() == true)
            dialog.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, $"POS receipt {sale.ReceiptNumber}");
    }

    private static string PaymentName(int method) => method switch
    {
        1 => "Cash",
        2 => "Transfer",
        3 => "Card",
        _ => "Other"
    };

    private async void RefreshSales_Click(object sender, RoutedEventArgs e)
    {
        try { await RefreshSalesAsync(); }
        catch (Exception ex) { ShowError(ex); }
    }
    private async void RefreshAll_Click(object sender, RoutedEventArgs e) => await RefreshAllAsync();

    // ---------------------------------------------------------------------
    // Settings, theme, navigation
    // ---------------------------------------------------------------------

    private async void SaveConnection_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _api.SetBaseUrl(ApiUrlBox.Text);
            var healthy = await _api.CheckHealthAsync();
            SetConnectionState(healthy);
            SettingsConnectionText.Text = healthy ? $"Connected to {_api.BaseUrl}" : "Could not reach the API. Check the host and port.";
            if (healthy) { SaveLocalSettings(); await RefreshAllAsync(); }
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingTheme || ThemeBox is null) return;
        ApplyTheme(ThemeBox.SelectedIndex == 1);
        try { SaveLocalSettings(); } catch { }
    }

    private void ApplyTheme(bool red)
    {
        var resources = Application.Current.Resources;
        resources["AccentBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(red ? "#DC2626" : "#2563EB"));
        resources["AccentHoverBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(red ? "#B91C1C" : "#1D4ED8"));
        resources["AccentSoftBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(red ? "#FEF2F2" : "#EFF6FF"));
    }

    private void FontFamilyBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingTheme || FontFamilyBox is null) return;
        var requested = FontFamilyBox.SelectedIndex == 1 ? "Space Grotesk" : "Segoe UI";
        ApplyInterfaceFont(requested);
        try { SaveLocalSettings(); } catch { }
    }

    private void ApplyInterfaceFont(string requested)
    {
        const string bundledFontLocation = "./Assets/Fonts/";
        var appPackUri = new Uri("pack://application:,,,/");
        var bundledSpaceGrotesk = requested == "Space Grotesk" &&
            Fonts.GetFontFamilies(appPackUri, bundledFontLocation).Any(font =>
                font.FamilyNames.Values.Any(name =>
                    string.Equals(name, "Space Grotesk", StringComparison.OrdinalIgnoreCase)));

        var installed = requested == "Space Grotesk" &&
            Fonts.SystemFontFamilies.Any(font =>
                font.FamilyNames.Values.Any(name =>
                    string.Equals(name, requested, StringComparison.OrdinalIgnoreCase)));

        if (bundledSpaceGrotesk)
        {
            Application.Current.Resources["AppFontFamily"] =
                new FontFamily(appPackUri, bundledFontLocation + "#Space Grotesk");
        }
        else
        {
            Application.Current.Resources["AppFontFamily"] =
                new FontFamily(installed ? requested : "Segoe UI");
        }

        if (FontAvailabilityText is not null)
        {
            FontAvailabilityText.Text = requested != "Space Grotesk" || bundledSpaceGrotesk || installed
                ? $"{requested} is active across the interface."
                : "Add the Space Grotesk .ttf or .otf font file to POSManager.Desktop/Assets/Fonts, then restart the app and select it here. Using Segoe UI for now.";
        }
    }

    private void ToggleSidebar_Click(object sender, RoutedEventArgs e)
    {
        var show = SidebarPanel.Visibility != Visibility.Visible;
        SidebarPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        RootSidebarColumn.Width = show ? new GridLength(236) : new GridLength(0);
    }

    private void NavCashier_Click(object sender, RoutedEventArgs e) => Navigate(0, "Cashier workspace", "Fast checkout. Accurate stock. One connected store.");
    private void NavProducts_Click(object sender, RoutedEventArgs e) => Navigate(1, "Product catalogue", "Manage your products, barcodes, categories and Quick Access.");
    private async void NavProductImport_Click(object sender, RoutedEventArgs e)
    {
        var window = new ProductImportWindow(_api) { Owner = this };
        window.ShowDialog();
        await RefreshAllAsync();
    }
    private void NavInventory_Click(object sender, RoutedEventArgs e) => Navigate(2, "Inventory control", "Track stock movement and keep an eye on low-stock products.");
    private void NavSales_Click(object sender, RoutedEventArgs e) => Navigate(3, "Sales history", "Review transactions from every connected cashier.");
    private void NavSettings_Click(object sender, RoutedEventArgs e) => Navigate(4, "Terminal settings", "Configure your connection and personalize the interface.");

    private void Navigate(int index, string title, string subtitle)
    {
        MainTabs.SelectedIndex = index;
        PageTitle.Text = title;
        PageSubtitle.Text = subtitle;
        UpdateNavigationState(index);
    }

    private void UpdateNavigationState(int selectedIndex)
    {
        var navigation = new[] { NavCashier, NavProducts, NavInventory, NavSales, NavSettings };
        for (var index = 0; index < navigation.Length; index++)
        {
            var selected = index == selectedIndex;
            navigation[index].Background = new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString(selected ? "#263A5E" : "#101C35"));
            navigation[index].Foreground = new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString(selected ? "#FFFFFF" : "#D5DDF0"));
            navigation[index].FontWeight = selected ? FontWeights.Bold : FontWeights.SemiBold;
        }
    }

    private void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(sender, MainTabs) || !ReferenceEquals(e.OriginalSource, MainTabs)) return;
        var titles = new[]
        {
            ("Cashier workspace", "Fast checkout. Accurate stock. One connected store."),
            ("Product catalogue", "Manage your products, barcodes, categories and Quick Access."),
            ("Inventory control", "Track stock movement and keep an eye on low-stock products."),
            ("Sales history", "Review transactions from every connected cashier."),
            ("Terminal settings", "Configure your connection and personalize the interface.")
        };
        if (MainTabs.SelectedIndex >= 0 && MainTabs.SelectedIndex < titles.Length)
        {
            MainTabs.BeginAnimation(OpacityProperty, new DoubleAnimation(0.78, 1.0, TimeSpan.FromMilliseconds(180)));
            PageTitle.Text = titles[MainTabs.SelectedIndex].Item1;
            PageSubtitle.Text = titles[MainTabs.SelectedIndex].Item2;
            UpdateNavigationState(MainTabs.SelectedIndex);
            if (MainTabs.SelectedIndex == 0)
                Dispatcher.BeginInvoke(new Action(() => BarcodeBox.Focus()), System.Windows.Threading.DispatcherPriority.Input);
            if (MainTabs.SelectedIndex == 1)
                UpdateSelectedProductPanel();
        }
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private void ShowError(Exception ex) => MessageBox.Show(ex.Message, "POSManager", MessageBoxButton.OK, MessageBoxImage.Error);
    private sealed record DesktopSettings(string ApiUrl, string Theme, string FontFamily = "Space Grotesk");
}