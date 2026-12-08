using BarcodeScanning;
using FoodExpiryApp.Models;
using FoodExpiryApp.Services;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;
using CommunityToolkit.Maui.Behaviors;

namespace FoodExpiryApp;

public class ScanPage : ContentPage
{
    private enum ScanPhase { AwaitingCode, AwaitingPhoto, Processing, Confirming }
    private ScanPhase _phase = ScanPhase.AwaitingCode;

    private readonly ProductRepository _repo;
    private readonly DataMatrixCaptureService _dm = new();
    private readonly ExpiryOcrService _ocr = new();

    private string? _gtin, _serial;
    private byte[]? _expiryPhoto;
    private Product _current = new();

    private CameraView _cameraView = null!;
    private Grid _photoPromptOverlay = null!;
    private Grid _loadingView = null!;
    private Grid _confirmViewOverlay = null!;
    private Label _scannerStatus = null!;
    private Button _skipBtn = null!;
    private Border _scanFrame = null!;

    private Label _loadingText = null!;

    private Image _productImage = null!;
    private Label _noPhotoLabel = null!;
    private Label _gtinLabel = null!;
    private Entry _nameEntry = null!;
    private Entry _brandEntry = null!;
    private Entry _volumeEntry = null!;
    private Entry _priceEntry = null!;
    private Picker _categoryPicker = null!;
    private DatePicker _datePicker = null!;

    // Защита от обращения к UI, когда страница уже скрыта/выгружается.
    private bool _isPageDisappearing;

    private const string StatePhaseKey  = "scan_phase_state";
    private const string StateGtinKey   = "scan_gtin_state";
    private const string StateSerialKey = "scan_serial_state";

    public ScanPage(ProductRepository repo)
    {
        _repo = repo;
        Title = "Сканирование";
        NavigationPage.SetHasNavigationBar(this, false);
        ThemeManager.BindPage(this);
        BuildUI();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isPageDisappearing = false;

        // Разрешение на камеру.
        try
        {
            var status = await Permissions.RequestAsync<Permissions.Camera>();
            if (status != PermissionStatus.Granted)
            {
                try
                {
                    await DisplayAlert("Ошибка", "Нужно разрешение на камеру", "OK");
                    await Navigation.PopAsync();
                }
                catch { /* страница могла уже исчезнуть */ }
                return;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] Camera permission error: {ex}");
            return;
        }

        // Восстанавливаем состояние после перезапуска/скрытия.
        try { RestoreState(); }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] RestoreState error: {ex}");
            ClearState();
        }

        if (_phase == ScanPhase.AwaitingCode)
            _cameraView.CameraEnabled = true;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _isPageDisappearing = true;

        try { _cameraView.CameraEnabled = false; } catch { }
        _expiryPhoto = null;
    }

    // =========================================================
    // СОХРАНЕНИЕ/ВОССТАНОВЛЕНИЕ СОСТОЯНИЯ
    // =========================================================

    private void SaveState()
    {
        try
        {
            Preferences.Default.Set(StatePhaseKey, (int)_phase);
            Preferences.Default.Set(StateGtinKey, _gtin ?? "");
            Preferences.Default.Set(StateSerialKey, _serial ?? "");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] SaveState error: {ex}");
        }
    }

    private void ClearState()
    {
        try
        {
            Preferences.Default.Remove(StatePhaseKey);
            Preferences.Default.Remove(StateGtinKey);
            Preferences.Default.Remove(StateSerialKey);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] ClearState error: {ex}");
        }
    }

    private void RestoreState()
    {
        if (!Preferences.Default.ContainsKey(StatePhaseKey))
            return;

        var savedPhase  = (ScanPhase)Preferences.Default.Get(StatePhaseKey, 0);
        var savedGtin   = Preferences.Default.Get(StateGtinKey, "");
        var savedSerial = Preferences.Default.Get(StateSerialKey, "");

        // Восстанавливаемся только в «Осмотре фото» — во всех остальных случаях
        // безопасно начать заново с камеры, чтобы не тащить устаревший GTIN.
        if (savedPhase == ScanPhase.AwaitingPhoto &&
            !string.IsNullOrWhiteSpace(savedGtin))
        {
            _gtin   = savedGtin;
            _serial = string.IsNullOrWhiteSpace(savedSerial) ? null : savedSerial;
            _phase  = ScanPhase.AwaitingPhoto;
            UpdateVisibility();
        }
        else
        {
            _gtin = null;
            _serial = null;
            _phase = ScanPhase.AwaitingCode;
            ClearState();
            UpdateVisibility();
        }
    }

    // =========================================================
    // UI
    // =========================================================

    private void BuildUI()
    {
        _cameraView = new CameraView
        {
            CameraEnabled = false,
            VibrationOnDetected = true,
            BarcodeSymbologies =
                BarcodeSymbologies.DataMatrix |
                BarcodeSymbologies.QrCode |
                BarcodeSymbologies.Ean13
        };
        _cameraView.OnDetectionFinished += OnBarcodeDetected;

        // ----- Верхняя панель с кнопкой «назад» -----
        var topBar = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star)
            },
            Padding = new Thickness(10, 30, 10, 10),
            BackgroundColor = Color.FromRgba(0, 0, 0, 0.5)
        };

        var backBtn = new Image
        {
            Source = "icon_back.png",
            WidthRequest = 24,
            HeightRequest = 24,
            VerticalOptions = LayoutOptions.Center
        };
        try
        {
            backBtn.Behaviors.Add(new IconTintColorBehavior
            {
                TintColor = ThemeManager.AccentColor
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] Back tint error: {ex.Message}");
        }
        backBtn.GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(async () =>
            {
                try { await Navigation.PopAsync(); }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[ScanPage] Back error: {ex}");
                }
            })
        });

        topBar.Add(backBtn, 0, 0);
        topBar.Add(new Label
        {
            Text = "Сканирование",
            TextColor = Colors.White,
            FontSize = 20,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.Center,
            Margin = new Thickness(15, 0, 0, 0)
        }, 1, 0);

        // ----- Статус и рамка -----
        _scannerStatus = new Label
        {
            Text = "Наведите на код ЧЗ",
            TextColor = Colors.White,
            BackgroundColor = Color.FromRgba(0, 0, 0, 0.6),
            Padding = 10,
            FontSize = 14,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(20, 80, 20, 0)
        };

        _scanFrame = new Border
        {
            WidthRequest = 260, HeightRequest = 260,
            Stroke = ThemeManager.AccentColor, StrokeThickness = 4,
            StrokeShape = new RoundRectangle { CornerRadius = 24 },
            BackgroundColor = Colors.Transparent,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };

        var scanHint = new Label
        {
            Text = "Поместите код в рамку",
            TextColor = Colors.White,
            BackgroundColor = Color.FromRgba(0, 0, 0, 0.6),
            Padding = 8,
            FontSize = 13,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 300, 0, 0)
        };

        _skipBtn = new Button
        {
            Text = "Сфоткать дату без кода",
            BackgroundColor = ThemeManager.AccentColor,
            TextColor = Colors.White,
            CornerRadius = 14,
            HeightRequest = 50,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(20, 0, 20, 30)
        };
        _skipBtn.Clicked += OnSkipCode;

        _photoPromptOverlay = BuildPhotoPrompt();
        _loadingView = BuildLoadingView();
        _confirmViewOverlay = BuildConfirmView();

        var overlay = new Grid();
        overlay.Add(_cameraView);
        overlay.Add(_scanFrame);
        overlay.Add(scanHint);
        overlay.Add(_scannerStatus);
        overlay.Add(_skipBtn);
        overlay.Add(_photoPromptOverlay);
        overlay.Add(_loadingView);
        overlay.Add(_confirmViewOverlay);
        overlay.Add(topBar);

        var mainGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };
        mainGrid.Add(overlay, 0, 0);
        mainGrid.Add(new BottomNavBar(0, _repo), 0, 1);

        Content = mainGrid;
        UpdateVisibility();
    }

    // =========================================================
    // СКАНИРОВАНИЕ
    // =========================================================

    private void OnBarcodeDetected(object? sender, OnDetectionFinishedEventArg e)
    {
        try
        {
            if (e.BarcodeResults == null || e.BarcodeResults.Count == 0) return;
            var result = e.BarcodeResults.FirstOrDefault();
            if (result == null) return;

            var raw = result.RawValue ?? result.DisplayValue ?? "";
            if (string.IsNullOrWhiteSpace(raw)) return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    if (_isPageDisappearing) return;

                    _cameraView.CameraEnabled = false;
                    var parsed = _dm.TryParse(raw);

                    if (parsed != null)
                    {
                        _gtin = parsed.Value.Gtin;
                        _serial = parsed.Value.Serial;
                    }
                    else if (raw.Length == 13 && raw.All(char.IsDigit))
                    {
                        _gtin = raw;
                        _serial = null;
                    }
                    else
                    {
                        _cameraView.CameraEnabled = true;
                        return;
                    }

                    _phase = ScanPhase.AwaitingPhoto;
                    SaveState();
                    UpdateVisibility();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[ScanPage] Barcode handler error: {ex}");
                }
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[ScanPage] OnBarcodeDetected error: {ex}");
        }
    }

    private void OnSkipCode(object? s, EventArgs e)
    {
        try { _cameraView.CameraEnabled = false; } catch { }
        _phase = ScanPhase.AwaitingPhoto;
        SaveState();
        UpdateVisibility();
    }

    private async void OnTakeExpiryPhoto(object? s, EventArgs e)
    {
        try
        {
            var cameraStatus = await Permissions.RequestAsync<Permissions.Camera>();
            if (cameraStatus != PermissionStatus.Granted) return;
            if (_isPageDisappearing) return;

            if (!MediaPicker.Default.IsCaptureSupported) return;

            SaveState(); // на случай kill во время съёмки

            var photo = await MediaPicker.Default.CapturePhotoAsync();
            if (photo == null || _isPageDisappearing) return;

            await using var stream = await photo.OpenReadAsync();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            _expiryPhoto = ms.ToArray();

            if (_isPageDisappearing) return;

            _phase = ScanPhase.Processing;
            SaveState();
            UpdateVisibility();

            await ProcessAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] Photo error: {ex}");

            _phase = ScanPhase.AwaitingPhoto;
            UpdateVisibility();

            if (!_isPageDisappearing)
            {
                try { await DisplayAlert("Ошибка камеры", ex.Message, "OK"); }
                catch { }
            }
        }
    }

    private void OnRetakePhoto(object? s, EventArgs e)
    {
        _expiryPhoto = null;
        _phase = ScanPhase.AwaitingPhoto;
        SaveState();
        UpdateVisibility();
    }

    // =========================================================
    // ОБРАБОТКА
    // =========================================================

    private async Task ProcessAsync()
    {
        DateTime? expiry = null;

        try
        {
            if (_expiryPhoto != null)
            {
                var ocrTask = _ocr.ReadFromPhotoAsync(_expiryPhoto);
                var timeoutTask = Task.Delay(TimeSpan.FromSeconds(30));
                var completedTask = await Task.WhenAny(ocrTask, timeoutTask);

                if (_isPageDisappearing)
                    return;

                if (completedTask == timeoutTask)
                {
                    if (!_isPageDisappearing)
                    {
                        try
                        {
                            await DisplayAlert(
                                "Тайм-аут",
                                "Не удалось распознать дату за 30 секунд.",
                                "OK");
                        }
                        catch { }
                    }

                    _phase = ScanPhase.AwaitingPhoto;
                    UpdateVisibility();
                    return;
                }

                expiry = await ocrTask;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] OCR Error: {ex}");
        }

        if (_isPageDisappearing) return;

        // ----- Поиск товара по GTIN -----
        ProductInfo? info = null;

        try
        {
            if (!string.IsNullOrEmpty(_gtin))
            {
                if (_loadingText != null)
                    _loadingText.Text = "Ищем в открытых базах...";

                var services = IPlatformApplication.Current?.Services;

                var factsClient = services?.GetService<OpenFactsClient>();
                if (factsClient != null)
                    info = await factsClient.TryGetByGtinAsync(_gtin);

                if (_isPageDisappearing) return;

                if (info == null)
                {
                    if (_loadingText != null)
                        _loadingText.Text = "Ищем в магазинах...";

                    var webSearch = services?.GetService<WebSearchParser>();
                    if (webSearch != null)
                        info = await webSearch.SearchAsync(_gtin);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] Info lookup error: {ex}");
        }

        if (_isPageDisappearing) return;

        // ----- Картинка -----
        string? localPath = null;

        try
        {
            if (info?.ImageUrl != null && !string.IsNullOrEmpty(_serial))
            {
                var imgService = IPlatformApplication.Current?.Services
                    ?.GetService<ProductImageService>();

                if (imgService != null)
                    localPath = await imgService.DownloadToCacheAsync(
                        info.ImageUrl, _serial);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] Image download error: {ex}");
        }

        if (_isPageDisappearing) return;

        // ----- Модель -----
        _current = new Product
        {
            Name = info?.Name ?? "",
            Brand = info?.Brand ?? "",
            Volume = info?.Volume ?? "",
            Barcode = _gtin ?? "",
            Gtin = _gtin,
            Serial = _serial,
            // Если OCR не распознал дату — ставим "сегодня", чтобы пользователь
            // сразу заметил неверное значение и поправил вручную.
            ExpiryDate = expiry ?? DateTime.Today,
            RemoteImageUrl = info?.ImageUrl,
            LocalImagePath = localPath
        };

        // ----- Заполнение формы -----
        try
        {
            _nameEntry.Text = _current.Name;
            _brandEntry.Text = _current.Brand;
            _volumeEntry.Text = _current.Volume;

            // Безопасная установка даты: DatePicker бросит ArgumentException,
            // если значение вне Min/Max. Клампим.
            var date = _current.ExpiryDate;
            if (date < _datePicker.MinimumDate) date = _datePicker.MinimumDate;
            if (date > _datePicker.MaximumDate) date = _datePicker.MaximumDate;
            _datePicker.Date = date;

            if (string.IsNullOrWhiteSpace(_current.Name))
            {
                _gtinLabel.Text =
                    $"Код: {_gtin}\n⚠️ Товар не найден, введите название вручную.";
            }
            else if (expiry == null)
            {
                _gtinLabel.Text =
                    $"Код: {_gtin}\n⚠️ Дата не распознана, установите вручную.";
            }
            else
            {
                _gtinLabel.Text = $"Код: {_gtin}";
            }

            if (_current.HasLocalImage)
            {
                _productImage.Source = ImageSource.FromFile(_current.LocalImagePath);
                _productImage.IsVisible = true;
                _noPhotoLabel.IsVisible = false;
            }
            else
            {
                _productImage.IsVisible = false;
                _noPhotoLabel.IsVisible = true;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] Fill form error: {ex}");
        }

        _phase = ScanPhase.Confirming;
        SaveState();
        UpdateVisibility();
    }

    // =========================================================
    // СОХРАНЕНИЕ
    // =========================================================

    private async void OnSave(object? s, EventArgs e)
    {
        try
        {
            var name = _nameEntry.Text?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                if (!_isPageDisappearing)
                {
                    try { await DisplayAlert("Ошибка", "Введите название товара", "OK"); }
                    catch { }
                }
                return;
            }

            _current.Name = name;
            _current.Brand = _brandEntry.Text ?? "";
            _current.Volume = _volumeEntry.Text ?? "";

            // Авто-детект категории, если оставили "Другое".
            var selectedCat = _categoryPicker.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(selectedCat) ||
                selectedCat == ProductFilters.Other)
            {
                var detected = ProductFilters.DetectCategoryByName(_current.Name);
                if (detected != ProductFilters.Other)
                    selectedCat = detected;
            }
            _current.Category = selectedCat ?? ProductFilters.Other;

            _current.ExpiryDate = _datePicker.Date;

            if (double.TryParse(_priceEntry.Text, out double price))
                _current.Price = price;
            else
                _current.Price = 0;

            await _repo.Save(_current);

            if (_isPageDisappearing) return;

            ClearState();
            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] Save error: {ex}");

            if (!_isPageDisappearing)
            {
                try { await DisplayAlert("Ошибка", ex.Message, "OK"); }
                catch { }
            }
        }
    }

    // =========================================================
    // ВИДИМОСТЬ
    // =========================================================

    private void UpdateVisibility()
    {
        try
        {
            bool isScanning = _phase == ScanPhase.AwaitingCode;

            _cameraView.IsVisible = isScanning;
            _cameraView.CameraEnabled = isScanning;

            _scanFrame.IsVisible = isScanning;
            _scannerStatus.IsVisible = isScanning;
            _skipBtn.IsVisible = isScanning;

            _photoPromptOverlay.IsVisible = _phase == ScanPhase.AwaitingPhoto;
            _loadingView.IsVisible = _phase == ScanPhase.Processing;
            _confirmViewOverlay.IsVisible = _phase == ScanPhase.Confirming;

            if (isScanning) _scannerStatus.Text = "Наведите на код ЧЗ";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScanPage] UpdateVisibility error: {ex}");
        }
    }

    // =========================================================
    // ОВЕРЛЕИ
    // =========================================================

    private Grid BuildPhotoPrompt()
    {
        var title = new Label
        {
            Text = "Код распознан",
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.White,
            HorizontalTextAlignment = TextAlignment.Center
        };
        var subtitle = new Label
        {
            Text = "Сфотографируйте срок годности",
            FontSize = 15,
            TextColor = Color.FromArgb("#B7B2C1"),
            HorizontalTextAlignment = TextAlignment.Center
        };
        var btn = new Button
        {
            Text = "Сфотографировать",
            CornerRadius = 14,
            HeightRequest = 52,
            HorizontalOptions = LayoutOptions.Fill,
            Margin = new Thickness(0, 16, 0, 0)
        };
        btn.SetDynamicResource(VisualElement.BackgroundColorProperty, ThemeManager.Accent);
        btn.SetDynamicResource(Button.TextColorProperty, ThemeManager.AccentText);
        btn.Clicked += OnTakeExpiryPhoto;

        var card = new Border
        {
            StrokeThickness = 2,
            Stroke = ThemeManager.AccentColor,
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            BackgroundColor = Color.FromArgb("#201D28"),
            Padding = 24,
            WidthRequest = 320,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Center,
            Content = new VerticalStackLayout
            {
                Spacing = 12,
                Children = { title, subtitle, btn }
            }
        };

        return new Grid
        {
            BackgroundColor = Color.FromRgba(0, 0, 0, 0.85),
            Children = { card }
        };
    }

    private Grid BuildLoadingView()
    {
        _loadingText = new Label
        {
            Text = "Ищем дату...",
            FontSize = 15,
            TextColor = Colors.White,
            HorizontalTextAlignment = TextAlignment.Center
        };

        var retakeBtn = new Button
        {
            Text = "Отменить и перефотографировать",
            BackgroundColor = Colors.Transparent,
            TextColor = ThemeManager.AccentColor,
            BorderColor = ThemeManager.AccentColor,
            BorderWidth = 1,
            CornerRadius = 14,
            HeightRequest = 44,
            Margin = new Thickness(0, 20, 0, 0)
        };
        retakeBtn.Clicked += OnRetakePhoto;

        var card = new Border
        {
            StrokeThickness = 2,
            Stroke = ThemeManager.AccentColor,
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            BackgroundColor = Color.FromArgb("#201D28"),
            Padding = 24,
            WidthRequest = 320,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Center,
            Content = new VerticalStackLayout
            {
                Spacing = 16,
                HorizontalOptions = LayoutOptions.Center,
                Children =
                {
                    new ActivityIndicator
                    {
                        IsRunning = true,
                        Color = ThemeManager.AccentColor,
                        HeightRequest = 48,
                        WidthRequest = 48
                    },
                    _loadingText,
                    retakeBtn
                }
            }
        };

        return new Grid
        {
            BackgroundColor = Color.FromRgba(0, 0, 0, 0.85),
            Children = { card }
        };
    }

    private Grid BuildConfirmView()
    {
        _productImage = new Image
        {
            HeightRequest = 140,
            Aspect = Aspect.AspectFit,
            IsVisible = false
        };
        _noPhotoLabel = new Label
        {
            Text = "Нет фото",
            FontSize = 13,
            TextColor = Colors.Gray,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        };

        var photoGrid = new Grid { HeightRequest = 140 };
        photoGrid.Add(_noPhotoLabel);
        photoGrid.Add(_productImage);

        var photoBorder = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Padding = 6,
            Content = photoGrid
        };
        photoBorder.SetDynamicResource(Border.StrokeProperty, ThemeManager.Border);
        photoBorder.SetDynamicResource(VisualElement.BackgroundColorProperty, ThemeManager.Surface);

        var captureBtn = new Button
        {
            Text = "Сфоткать упаковку",
            BackgroundColor = Colors.Transparent,
            TextColor = ThemeManager.AccentColor,
            BorderColor = ThemeManager.AccentColor,
            BorderWidth = 1,
            CornerRadius = 10,
            HeightRequest = 38,
            FontSize = 13
        };
        captureBtn.Clicked += async (_, _) =>
        {
            try
            {
                var imgService = IPlatformApplication.Current?.Services
                    ?.GetService<ProductImageService>();
                if (imgService == null) return;

                var path = await imgService.CaptureOwnPhotoAsync(
                    _current.Serial ?? "unknown");

                if (path != null && !_isPageDisappearing)
                {
                    _current.LocalImagePath = path;
                    _productImage.Source = ImageSource.FromFile(path);
                    _productImage.IsVisible = true;
                    _noPhotoLabel.IsVisible = false;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[ScanPage] Capture own photo error: {ex}");
            }
        };

        _gtinLabel = new Label { FontSize = 11 };
        ThemeManager.BindText(_gtinLabel, secondary: true);

        _nameEntry = new Entry { Placeholder = "Название (обязательно)", HeightRequest = 46 };
        ThemeManager.BindEntry(_nameEntry);

        _brandEntry = new Entry { Placeholder = "Бренд", HeightRequest = 46 };
        ThemeManager.BindEntry(_brandEntry);

        _volumeEntry = new Entry { Placeholder = "Объём (0.5 л)", HeightRequest = 46 };
        ThemeManager.BindEntry(_volumeEntry);

        _priceEntry = new Entry
        {
            Placeholder = "Цена (руб)",
            HeightRequest = 46,
            Keyboard = Keyboard.Numeric
        };
        ThemeManager.BindEntry(_priceEntry);

        _categoryPicker = new Picker { Title = "Категория" };
        _categoryPicker.ItemsSource = ProductFilters.Order.ToList();
        _categoryPicker.SelectedIndex = Array.IndexOf(
            ProductFilters.Order, ProductFilters.Other);

        // Разрешаем прошедшие даты — просрочка это нормальный кейс.
        _datePicker = new DatePicker
        {
            Date = DateTime.Today,
            MinimumDate = new DateTime(1990, 1, 1),
            MaximumDate = DateTime.Today.AddYears(10)
        };

        var saveBtn = new Button
        {
            Text = "Сохранить",
            CornerRadius = 14,
            HeightRequest = 52,
            Margin = new Thickness(0, 8, 0, 0)
        };
        saveBtn.SetDynamicResource(VisualElement.BackgroundColorProperty, ThemeManager.Accent);
        saveBtn.SetDynamicResource(Button.TextColorProperty, ThemeManager.AccentText);
        saveBtn.Clicked += OnSave;

        var formStack = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                photoBorder,
                captureBtn,
                _gtinLabel,
                _nameEntry,
                _brandEntry,
                _volumeEntry,
                _priceEntry,
                _categoryPicker,
                _datePicker,
                saveBtn
            }
        };

        var card = new Border
        {
            StrokeThickness = 2,
            Stroke = ThemeManager.AccentColor,
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            BackgroundColor = Color.FromArgb("#201D28"),
            Padding = 16,
            Margin = new Thickness(16),
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Center,
            Content = new ScrollView { Content = formStack }
        };

        return new Grid
        {
            BackgroundColor = Color.FromRgba(0, 0, 0, 0.85),
            Children = { card }
        };
    }
}
