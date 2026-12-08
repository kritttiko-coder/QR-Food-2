using FoodExpiryApp.Models;
using FoodExpiryApp.Services;
using FoodExpiryApp.Services.Maps;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Layouts;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;
using CommunityToolkit.Maui.Behaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Globalization;
using System.Threading.Tasks;

namespace FoodExpiryApp;

public class StorePage : ContentPage
{
    private readonly ProductRepository _repo;
    private readonly StoreService? _storeService;
    private readonly PriceService? _priceService;
    private readonly StoreSearchService? _storeSearch;

    private VerticalStackLayout _shopItemsContainer = null!;
    private VerticalStackLayout _storesListLayout = null!;
    private Label _locText = null!;
    private Grid _rootGrid = null!;

    private Controls.MiniMapView? _miniMap;
    private Location? _currentLocation;

    private Image _refreshIcon = null!;

    private bool _isLoadingLocation;
    private bool _locationLoadAttempted;

    // Защита от обращения к UI, когда страница уже скрыта/выгружается.
    private bool _isPageDisappearing;

    private List<ShoppingItem> _shoppingItems = new();
    private IReadOnlyList<NearbyStore> _nearbyStores =
        Array.Empty<NearbyStore>();

    private string _searchText = "";

    private const string ShoppingListKey = "shopping_list";
    private const string CustomTemplatesKey = "store_custom_templates";

    private sealed class SavedTemplate
    {
        public string Name { get; set; } = "";
        public List<ShoppingItem> Items { get; set; } = new();
    }

    public StorePage(ProductRepository repo)
    {
        _repo = repo;

        // Берём сервисы только из DI. Не создаём вручную.
        var services = IPlatformApplication.Current?.Services;

        _storeService = services?.GetService<StoreService>();
        _priceService = services?.GetService<PriceService>();
        _storeSearch = services?.GetService<StoreSearchService>();

        Title = Loc.T("StoreTitle");
        NavigationPage.SetHasNavigationBar(this, false);
        ThemeManager.BindPage(this);
        LoadShoppingList();
        ThemeManager.Apply();
        BuildUI();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // Страница снова на экране — снимаем флаг.
        _isPageDisappearing = false;

        // Плавное появление. Ошибки анимации не должны валить приложение.
        try
        {
            Opacity = 0;
            await FadeTo(1, 200, Easing.CubicOut);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[StorePage] Fade error: {ex}");
            Opacity = 1;
        }

        if (_isPageDisappearing)
            return;

        // Если данные уже были загружены, пока страница была скрыта,
        // UI мог не успеть обновиться — докрасим.
        if (_nearbyStores.Count > 0 || _currentLocation != null)
        {
            try { RenderStores(); }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[StorePage] Re-render stores on appear: {ex}");
            }
        }

        if (!_locationLoadAttempted && !_isLoadingLocation)
        {
            _locationLoadAttempted = true;
            await LoadLocationAndStoresAsync();
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _isPageDisappearing = true;
    }

    // =========================================================
    // СПИСОК ПОКУПОК
    // =========================================================

    private void LoadShoppingList()
    {
        try
        {
            var json = Preferences.Default.Get(ShoppingListKey, "");

            _shoppingItems = string.IsNullOrWhiteSpace(json)
                ? new List<ShoppingItem>
                {
                    new() { Name = "Молоко", Quantity = "2 шт.", Emoji = "🥛" },
                    new() { Name = "Хлеб", Quantity = "1 шт.", Emoji = "🍞" },
                    new() { Name = "Яйца", Quantity = "1 уп.", Emoji = "🥚" },
                    new() { Name = "Яблоки", Quantity = "1 кг", Emoji = "🍎" },
                    new() { Name = "Вода", Quantity = "2 шт.", Emoji = "💧" }
                }
                : JsonSerializer.Deserialize<List<ShoppingItem>>(json)
                    ?? new List<ShoppingItem>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Shopping list load error: {ex}");

            _shoppingItems = new List<ShoppingItem>();
        }

        SaveShoppingList();
    }

    private void SaveShoppingList()
    {
        try
        {
            Preferences.Default.Set(
                ShoppingListKey,
                JsonSerializer.Serialize(_shoppingItems));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Shopping list save error: {ex}");
        }
    }

    // =========================================================
    // НЕОНОВАЯ ЛИНИЯ
    // =========================================================

    private Border CreateNeonLine(Color? lineColor = null)
    {
        var accent = lineColor ?? ThemeManager.AccentColor;

        var line = new Border
        {
            HeightRequest = 2,
            StrokeThickness = 0,
            BackgroundColor = accent,
            Stroke = Colors.Transparent,

            StrokeShape = new RoundRectangle
            {
                CornerRadius = 2
            },

            Padding = 0
        };

        line.Shadow = new Shadow
        {
            Brush = new SolidColorBrush(accent),
            Offset = new Point(0, 0),
            Radius = 12,
            Opacity = 0.9f
        };

        return line;
    }

    // =========================================================
    // ПОСТРОЕНИЕ ИНТЕРФЕЙСА
    // =========================================================

    private void BuildUI()
    {
        BackgroundColor = Color.FromArgb("#090811");

        // -----------------------------------------------------
        // ШАПКА
        // -----------------------------------------------------

        var header = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto)
            },

            ColumnSpacing = 12
        };

        var title = new Label
        {
            Text = Loc.T("StoreTitle"),
            FontSize = 28,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.Center,
            TextColor = Colors.White
        };

        var locationRow = new HorizontalStackLayout
        {
            Spacing = 5,
            VerticalOptions = LayoutOptions.Center
        };

        locationRow.Children.Add(
            CreateTintedIcon("icon_pin.png", 19));

        _locText = new Label
        {
            Text = "Поиск GPS...",
            TextColor = Color.FromArgb("#C99AFF"),
            FontSize = 14,
            VerticalOptions = LayoutOptions.Center
        };

        locationRow.Children.Add(_locText);

        locationRow.Children.Add(
            CreateTintedIcon("icon_chevron_down.png", 13));

        locationRow.GestureRecognizers.Add(
            new TapGestureRecognizer
            {
                Command = new Command(async () =>
                    await ShowCityPicker())
            });

        var mapButton = CreateTintedIcon("icon_map.png", 27);

        mapButton.GestureRecognizers.Add(
            new TapGestureRecognizer
            {
                Command = new Command(async () =>
                    await OpenSelectedMap())
            });

        header.Add(title, 0, 0);
        header.Add(locationRow, 1, 0);
        header.Add(mapButton, 2, 0);

        // -----------------------------------------------------
        // ПОИСК
        // -----------------------------------------------------

        var search = new SearchBar
        {
            Placeholder = "Поиск по магазинам или продуктам",
            HeightRequest = 54,
            FontSize = 15,
            CancelButtonColor = Color.FromArgb("#A978F5")
        };

        ThemeManager.BindSearch(search);

        var searchFrame = new Border
        {
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#29253A"),

            StrokeShape = new RoundRectangle
            {
                CornerRadius = 20
            },

            BackgroundColor = Color.FromArgb("#191727"),
            Padding = new Thickness(8, 0),
            Content = search
        };

        search.TextChanged += (_, e) =>
        {
            _searchText = e.NewTextValue?.Trim() ?? "";

            RenderShoppingList();
            RenderStores();
        };

        // -----------------------------------------------------
        // ОСНОВНАЯ СЕТКА
        // -----------------------------------------------------

        var mainGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(
                    new GridLength(0.45, GridUnitType.Star)),

                new ColumnDefinition(
                    new GridLength(0.55, GridUnitType.Star))
            },

            ColumnSpacing = 10,
            HeightRequest = 590
        };

        // -----------------------------------------------------
        // ЛЕВАЯ ПАНЕЛЬ: СПИСОК ПОКУПОК
        // -----------------------------------------------------

        _shopItemsContainer = new VerticalStackLayout
        {
            Spacing = 17
        };

        var shoppingHeader = new HorizontalStackLayout
        {
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 8)
        };

        shoppingHeader.Children.Add(
            CreateTintedIcon("icon_basket.png", 23));

        shoppingHeader.Children.Add(
            new Label
            {
                Text = Loc.T("ShoppingList"),
                FontSize = 16,
                TextColor = Colors.White,
                VerticalOptions = LayoutOptions.Center
            });

        var listScroll = new ScrollView
        {
            Content = _shopItemsContainer,
            VerticalOptions = LayoutOptions.Fill,
            VerticalScrollBarVisibility = ScrollBarVisibility.Never
        };

        var addButton = CreateOutlineButton(
            "+  Добавить",
            Color.FromArgb("#B66AFF"));

        addButton.GestureRecognizers.Add(
            new TapGestureRecognizer
            {
                Command = new Command(async () =>
                    await ShowAddItemPopup())
            });

        var deleteButton = CreateOutlineButton(
            "▤  Удалить",
            Color.FromArgb("#FF354F"));

        deleteButton.GestureRecognizers.Add(
            new TapGestureRecognizer
            {
                Command = new Command(async () =>
                    await DeleteCheckedItems())
            });

        var listActions = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },

            ColumnSpacing = 7,
            Margin = new Thickness(0, 12, 0, 0)
        };

        listActions.Add(addButton, 0, 0);
        listActions.Add(deleteButton, 1, 0);

        var leftContent = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        leftContent.Add(shoppingHeader, 0, 0);
        leftContent.Add(listScroll, 0, 1);
        leftContent.Add(listActions, 0, 2);

        var leftPanel = new Border
        {
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#29253A"),

            StrokeShape = new RoundRectangle
            {
                CornerRadius = 23
            },

            BackgroundColor = Color.FromArgb("#12111E"),
            Padding = new Thickness(12),
            Content = leftContent
        };

        mainGrid.Add(leftPanel, 0, 0);

        // -----------------------------------------------------
        // ПРАВАЯ КОЛОНКА
        // -----------------------------------------------------

        var rightGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(
                    new GridLength(1.45, GridUnitType.Star)),

                new RowDefinition(
                    new GridLength(1, GridUnitType.Star))
            },

            RowSpacing = 10
        };

        // -----------------------------------------------------
        // МИНИ-КАРТА
        // -----------------------------------------------------

        try
        {
            var mapProviders =
                IPlatformApplication.Current?.Services
                    .GetServices<IMapProvider>()?.ToList()
                ?? new List<IMapProvider>();

            _miniMap = new Controls.MiniMapView(mapProviders);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[StorePage] MiniMap initialization error: {ex}");

            _miniMap = null;
        }

        View mapContent = (View?)_miniMap
            ?? new Label
            {
                Text = "Карта временно недоступна",
                TextColor = Color.FromArgb("#938DA5"),
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            };

        var mapContainer = new Border
        {
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#29253A"),

            StrokeShape = new RoundRectangle
            {
                CornerRadius = 20
            },

            Content = mapContent
        };

        rightGrid.Add(mapContainer, 0, 0);

        // -----------------------------------------------------
        // СПИСОК МАГАЗИНОВ
        // -----------------------------------------------------

        _storesListLayout = new VerticalStackLayout
        {
            Spacing = 2,
            VerticalOptions = LayoutOptions.Fill
        };

        var storesHeaderGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },

            Margin = new Thickness(0, 0, 0, 6)
        };

        var storesHeaderText = new Label
        {
            Text = Loc.T("AvailableStores"),
            FontSize = 13,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.White,
            VerticalOptions = LayoutOptions.Center
        };

        _refreshIcon = new Image
        {
            Source = "icon_sync.png",
            WidthRequest = 18,
            HeightRequest = 18,
            VerticalOptions = LayoutOptions.Center
        };

        try
        {
            _refreshIcon.Behaviors.Add(
                new IconTintColorBehavior
                {
                    TintColor = ThemeManager.AccentColor
                });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[StorePage] Icon tint error: {ex.Message}");
        }

        var refreshBtn = new Border
        {
            Padding = new Thickness(6),

            StrokeShape = new RoundRectangle
            {
                CornerRadius = 8
            },

            StrokeThickness = 0,
            BackgroundColor = Color.FromRgba(255, 255, 255, 0.05f),
            Content = _refreshIcon
        };

        refreshBtn.GestureRecognizers.Add(
            new TapGestureRecognizer
            {
                Command = new Command(async () =>
                    await ForceRefreshStoresAsync())
            });

        storesHeaderGrid.Add(storesHeaderText, 0, 0);
        storesHeaderGrid.Add(refreshBtn, 1, 0);

        var storesContainer = new VerticalStackLayout
        {
            Spacing = 8,
            Padding = new Thickness(12, 10),

            Children =
            {
                storesHeaderGrid,
                CreateNeonLine(),
                _storesListLayout
            }
        };

        var storesPanel = new Border
        {
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#29253A"),

            StrokeShape = new RoundRectangle
            {
                CornerRadius = 20
            },

            BackgroundColor = Color.FromArgb("#151321"),

            Content = new ScrollView
            {
                Content = storesContainer,
                VerticalScrollBarVisibility = ScrollBarVisibility.Never
            }
        };

        rightGrid.Add(storesPanel, 0, 1);

        mainGrid.Add(rightGrid, 1, 0);

        // -----------------------------------------------------
        // ШАБЛОНЫ ПОКУПОК
        // -----------------------------------------------------

        var templateIcon = CreateTintedIcon(
            "icon_box.png", 31);

        var templateTitle = new Label
        {
            Text = Loc.T("TemplateList"),
            FontSize = 16,
            FontAttributes = FontAttributes.Bold,
            TextColor = Colors.White
        };

        var templateDescription = new Label
        {
            Text = "Быстрый выбор товаров",
            FontSize = 12,
            TextColor = Color.FromArgb("#AAA3BD")
        };

        var templateText = new VerticalStackLayout
        {
            Spacing = 3,
            VerticalOptions = LayoutOptions.Center,

            Children =
            {
                templateTitle,
                templateDescription
            }
        };

        var chevron = CreateTintedIcon(
            "icon_chevron_right.png", 20);

        var templateGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },

            ColumnSpacing = 15,
            Padding = new Thickness(15, 16)
        };

        templateGrid.Add(templateIcon, 0, 0);
        templateGrid.Add(templateText, 1, 0);
        templateGrid.Add(chevron, 2, 0);

        var templateCard = new Border
        {
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#29253A"),

            StrokeShape = new RoundRectangle
            {
                CornerRadius = 23
            },

            BackgroundColor = Color.FromArgb("#151321"),

            Content = new VerticalStackLayout
            {
                Spacing = 0,

                Children =
                {
                    CreateNeonLine(),
                    templateGrid
                }
            }
        };

        templateCard.GestureRecognizers.Add(
            new TapGestureRecognizer
            {
                Command = new Command(async () =>
                    await ShowTemplatesPopup())
            });

        // -----------------------------------------------------
        // СОДЕРЖИМОЕ СТРАНИЦЫ
        // -----------------------------------------------------

        var headerBlock = new VerticalStackLayout
        {
            Spacing = 8,

            Children =
            {
                header,
                CreateNeonLine()
            }
        };

        var pageContent = new VerticalStackLayout
        {
            Padding = new Thickness(18, 40, 18, 20),
            Spacing = 14,

            Children =
            {
                headerBlock,
                searchFrame,
                mainGrid,
                templateCard
            }
        };

        var scroll = new ScrollView
        {
            Content = pageContent,
            VerticalScrollBarVisibility = ScrollBarVisibility.Never
        };

        // -----------------------------------------------------
        // КОРНЕВАЯ СЕТКА И НАВИГАЦИЯ
        // -----------------------------------------------------

        _rootGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        _rootGrid.Add(scroll, 0, 0);
        _rootGrid.Add(new BottomNavBar(1, _repo), 0, 1);

        Content = _rootGrid;

        // Горизонтальная навигация.
        AddSwipeNavigation(scroll, SwipeDirection.Left, 3);
        AddSwipeNavigation(scroll, SwipeDirection.Right, 0);

        RenderShoppingList();
        RenderStores();
    }

    // =========================================================
    // ИКОНКИ
    // =========================================================

    private Image CreateTintedIcon(string source, double size)
    {
        var image = new Image
        {
            Source = source,
            WidthRequest = size,
            HeightRequest = size,
            Aspect = Aspect.AspectFit,
            VerticalOptions = LayoutOptions.Center
        };

        try
        {
            image.Behaviors.Add(
                new IconTintColorBehavior
                {
                    TintColor = ThemeManager.AccentColor
                });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[StorePage] Icon tint error: {ex.Message}");
        }

        return image;
    }

    // =========================================================
    // КНОПКИ
    // =========================================================

    private Border CreateOutlineButton(string text, Color color)
    {
        var border = new Border
        {
            Stroke = color.WithAlpha(0.65f),
            StrokeThickness = 1,

            StrokeShape = new RoundRectangle
            {
                CornerRadius = 13
            },

            BackgroundColor = Color.FromArgb("#171522"),
            HeightRequest = 48,
            Padding = new Thickness(3, 0),

            Content = new Label
            {
                Text = text,
                TextColor = color,
                FontSize = 13,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.TailTruncation
            }
        };

        return border;
    }

    // =========================================================
    // ОБНОВЛЕНИЕ МАГАЗИНОВ
    // =========================================================

    private async Task ForceRefreshStoresAsync()
    {
        if (_storeSearch == null)
        {
            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Ошибка",
                    "Сервис поиска магазинов недоступен.",
                    "OK");
            }
            return;
        }

        if (_currentLocation == null)
        {
            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Обновление",
                    "Сначала нужно определить местоположение.",
                    "OK");
            }
            return;
        }

        try
        {
            _refreshIcon.Rotation = 0;

            await _refreshIcon.RotateTo(
                360,
                1000,
                Easing.CubicInOut);

            await _storeSearch.ClearCacheAsync();

            var stores = await _storeSearch.FindAsync(
                _currentLocation.Latitude,
                _currentLocation.Longitude,
                radiusMeters: 3000,
                skipCache: true);

            _nearbyStores = stores ?? Array.Empty<NearbyStore>();

            if (_isPageDisappearing)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (_isPageDisappearing) return;
                RenderStores();
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[StorePage] Refresh error: {ex}");

            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Ошибка обновления",
                    ex.Message,
                    "OK");
            }
        }
        finally
        {
            try { _refreshIcon.Rotation = 0; } catch { /* страница могла быть выгружена */ }
        }
    }

    // =========================================================
    // ЗАГРУЗКА МЕСТОПОЛОЖЕНИЯ
    // =========================================================

    private async Task LoadLocationAndStoresAsync()
    {
        if (_isLoadingLocation)
            return;

        _isLoadingLocation = true;

        try
        {
            if (_storeService == null || _storeSearch == null)
            {
                _nearbyStores = Array.Empty<NearbyStore>();

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (_isPageDisappearing) return;
                    _locText.Text = "Сервисы недоступны";
                    RenderStores();
                });

                return;
            }

            var userLocation =
                await _storeService.GetCurrentLocationAsync();

            if (userLocation == null)
            {
                _currentLocation = null;
                _nearbyStores = Array.Empty<NearbyStore>();

                if (_isPageDisappearing)
                    return;

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (_isPageDisappearing) return;
                    _locText.Text = "GPS отключен";
                    RenderStores();
                });

                return;
            }

            _currentLocation = userLocation;

            var city =
                await _storeService.GetCityNameAsync(userLocation);

            var stores = await _storeSearch.FindAsync(
                userLocation.Latitude,
                userLocation.Longitude,
                radiusMeters: 3000);

            _nearbyStores = stores ?? Array.Empty<NearbyStore>();

            if (_isPageDisappearing)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (_isPageDisappearing) return;

                _locText.Text = string.IsNullOrWhiteSpace(city)
                    ? "Определено по GPS"
                    : city;

                RenderStores();
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[StorePage] Location error: {ex}");

            _nearbyStores = Array.Empty<NearbyStore>();

            if (_isPageDisappearing)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (_isPageDisappearing) return;
                _locText.Text = "Ошибка загрузки";
                RenderStores();
            });
        }
        finally
        {
            _isLoadingLocation = false;
        }
    }

    // =========================================================
    // ВЫБОР ГОРОДА
    // =========================================================

    private async Task ShowCityPicker()
    {
        var cities = new[]
        {
            "Москва",
            "Чита",
            "Санкт-Петербург",
            "Казань",
            "Новосибирск"
        };

        var selected = await DisplayActionSheet(
            "Выберите город",
            "Отмена",
            null,
            cities);

        if (string.IsNullOrWhiteSpace(selected) ||
            selected == "Отмена")
        {
            return;
        }

        var selectedLocation = selected switch
        {
            "Москва" => new Location(55.7558, 37.6173),
            "Чита" => new Location(52.0340, 113.4994),
            "Санкт-Петербург" => new Location(59.9343, 30.3351),
            "Казань" => new Location(55.7963, 49.1088),
            "Новосибирск" => new Location(55.0084, 82.9357),
            _ => null
        };

        if (selectedLocation == null)
            return;

        _currentLocation = selectedLocation;
        _locText.Text = selected;

        if (_storeSearch == null)
        {
            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Ошибка",
                    "Сервис поиска магазинов недоступен.",
                    "OK");
            }
            return;
        }

        try
        {
            var stores = await _storeSearch.FindAsync(
                _currentLocation.Latitude,
                _currentLocation.Longitude,
                radiusMeters: 3000);

            _nearbyStores = stores ?? Array.Empty<NearbyStore>();

            if (_isPageDisappearing)
                return;

            RenderStores();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[StorePage] City search error: {ex}");

            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Ошибка",
                    "Не удалось загрузить магазины для выбранного города.",
                    "OK");
            }
        }
    }

    // =========================================================
    // ОТКРЫТИЕ КАРТЫ
    // =========================================================

    private async Task OpenSelectedMap()
    {
        try
        {
            if (_currentLocation == null)
            {
                if (!_isPageDisappearing)
                {
                    await DisplayAlert(
                        "Карта",
                        "Местоположение недоступно.",
                        "OK");
                }
                return;
            }

            var lat = _currentLocation.Latitude.ToString(
                CultureInfo.InvariantCulture);

            var lon = _currentLocation.Longitude.ToString(
                CultureInfo.InvariantCulture);

            string uri = MapConfig.Preferred switch
            {
                MapProviderType.Yandex =>
                    $"https://yandex.ru/maps/?pt={lon},{lat}&z=15&l=map",

                MapProviderType.TwoGis =>
                    $"https://2gis.ru/geo/{lon},{lat}",

                _ =>
                    $"https://www.google.com/maps/search/?api=1&query={lat},{lon}"
            };

            await Launcher.Default.OpenAsync(uri);
        }
        catch (Exception ex)
        {
            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Карта",
                    $"Ошибка: {ex.Message}",
                    "OK");
            }
        }
    }

    // =========================================================
    // ДОБАВЛЕНИЕ ТОВАРА
    // =========================================================

    private async Task ShowAddItemPopup()
    {
        try
        {
            var name = await DisplayPromptAsync(
                "Добавить товар",
                "Введите название продукта:",
                "Далее",
                "Отмена",
                "Например, Молоко",
                maxLength: 80);

            if (string.IsNullOrWhiteSpace(name))
                return;

            var quantity = await DisplayPromptAsync(
                "Количество",
                "Укажите количество:",
                "Сохранить",
                "Отмена",
                "Например, 2 шт. или 1 кг",
                initialValue: "1 шт.",
                maxLength: 30);

            if (quantity == null)
                return;

            var emojiOptions = new[]
            {
                "🥛", "🍞", "🥩", "🍎", "💧",
                "🧀", "🥚", "🍫", "🛒"
            };

            var emoji = await DisplayActionSheet(
                "Выберите значок товара",
                "Отмена",
                null,
                emojiOptions);

            if (string.IsNullOrWhiteSpace(emoji) ||
                emoji == "Отмена")
            {
                emoji = "🛒";
            }

            var price = _priceService?.GetPrice(name) ?? 0;

            _shoppingItems.Add(
                new ShoppingItem
                {
                    Name = name.Trim(),
                    Quantity = quantity.Trim(),
                    Emoji = emoji,
                    Price = price
                });

            SaveShoppingList();

            if (_isPageDisappearing) return;
            RenderShoppingList();
        }
        catch (Exception ex)
        {
            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Ошибка",
                    ex.Message,
                    "OK");
            }
        }
    }

    // =========================================================
    // УДАЛЕНИЕ ОТМЕЧЕННЫХ ТОВАРОВ
    // =========================================================

    private async Task DeleteCheckedItems()
    {
        var checkedCount =
            _shoppingItems.Count(item => item.IsChecked);

        if (checkedCount == 0)
        {
            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Список покупок",
                    "Отметьте товары для удаления.",
                    "OK");
            }
            return;
        }

        var confirm = await DisplayAlert(
            "Удаление",
            $"Удалить отмеченные ({checkedCount})?",
            "Удалить",
            "Отмена");

        if (!confirm)
            return;

        _shoppingItems.RemoveAll(item => item.IsChecked);

        SaveShoppingList();

        if (_isPageDisappearing) return;
        RenderShoppingList();
    }

    // =========================================================
    // ШАБЛОНЫ ПОКУПОК
    // =========================================================

    private async Task ShowTemplatesPopup()
    {
        var customTemplates = LoadCustomTemplates();

        var options = new List<string>
        {
            "Классический",
            "Для пикника"
        };

        options.AddRange(customTemplates.Select(t => t.Name));

        options.Add("Создать свой шаблон");
        options.Add("Отмена");

        var selected = await DisplayActionSheet(
            "Шаблоны покупок",
            "Отмена",
            null,
            options.ToArray());

        if (string.IsNullOrWhiteSpace(selected) ||
            selected == "Отмена")
        {
            return;
        }

        if (selected == "Создать свой шаблон")
        {
            await CreateCustomTemplate();
            return;
        }

        List<ShoppingItem> templateItems;

        if (selected == "Классический" ||
            selected == "Для пикника")
        {
            if (_storeService == null)
            {
                if (!_isPageDisappearing)
                {
                    await DisplayAlert(
                        "Ошибка",
                        "Сервис шаблонов недоступен.",
                        "OK");
                }
                return;
            }

            templateItems = selected == "Классический"
                ? _storeService.GetTemplate("Базовый")
                : _storeService.GetTemplate("Для пикника");
        }
        else
        {
            templateItems =
                customTemplates.FirstOrDefault(
                    t => t.Name == selected)?.Items
                ?? new List<ShoppingItem>();
        }

        if (templateItems.Count == 0)
            return;

        foreach (var item in templateItems)
        {
            _shoppingItems.Add(
                new ShoppingItem
                {
                    Name = item.Name,
                    Quantity = item.Quantity,
                    Emoji = item.Emoji,
                    Price = _priceService?.GetPrice(item.Name)
                        ?? item.Price
                });
        }

        SaveShoppingList();

        if (_isPageDisappearing) return;
        RenderShoppingList();
    }

    // =========================================================
    // СОЗДАНИЕ СОБСТВЕННОГО ШАБЛОНА
    // =========================================================

    private async Task CreateCustomTemplate()
    {
        var templateName = await DisplayPromptAsync(
            "Новый шаблон",
            "Название шаблона:",
            "Далее",
            "Отмена",
            "Например, Еженедельные",
            maxLength: 50);

        if (string.IsNullOrWhiteSpace(templateName))
            return;

        var templateItems = new List<ShoppingItem>();

        while (true)
        {
            var name = await DisplayPromptAsync(
                "Товары шаблона",
                "Название (пустое поле = закончить):",
                "Добавить",
                "Готово",
                "Название товара",
                maxLength: 80);

            if (string.IsNullOrWhiteSpace(name))
                break;

            var quantity = await DisplayPromptAsync(
                "Количество",
                $"Кол-во для «{name.Trim()}»:",
                "Добавить",
                "Завершить",
                "1 шт.",
                initialValue: "1 шт.",
                maxLength: 30);

            if (quantity == null)
                break;

            templateItems.Add(
                new ShoppingItem
                {
                    Name = name.Trim(),
                    Quantity = quantity.Trim(),
                    Emoji = GuessEmoji(name),
                    Price = _priceService?.GetPrice(name) ?? 0
                });

            var more = await DisplayAlert(
                "Шаблон",
                "Добавить ещё товар?",
                "Да",
                "Нет");

            if (!more)
                break;
        }

        if (templateItems.Count == 0)
        {
            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Шаблон",
                    "Не сохранён: нет товаров.",
                    "OK");
            }
            return;
        }

        var templates = LoadCustomTemplates();

        templates.RemoveAll(
            t => string.Equals(
                t.Name,
                templateName.Trim(),
                StringComparison.OrdinalIgnoreCase));

        templates.Add(
            new SavedTemplate
            {
                Name = templateName.Trim(),
                Items = templateItems
            });

        try
        {
            Preferences.Default.Set(
                CustomTemplatesKey,
                JsonSerializer.Serialize(templates));
        }
        catch (Exception ex)
        {
            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Ошибка",
                    $"Не удалось сохранить шаблон: {ex.Message}",
                    "OK");
            }
            return;
        }

        var addNow = await DisplayAlert(
            "Шаблон сохранён",
            "Добавить товары в список?",
            "Добавить",
            "Позже");

        if (addNow)
        {
            _shoppingItems.AddRange(
                templateItems.Select(i =>
                    new ShoppingItem
                    {
                        Name = i.Name,
                        Quantity = i.Quantity,
                        Emoji = i.Emoji,
                        Price = i.Price
                    }));

            SaveShoppingList();

            if (_isPageDisappearing) return;
            RenderShoppingList();
        }
    }

    // =========================================================
    // ЗАГРУЗКА СОБСТВЕННЫХ ШАБЛОНОВ
    // =========================================================

    private List<SavedTemplate> LoadCustomTemplates()
    {
        try
        {
            var json = Preferences.Default.Get(
                CustomTemplatesKey,
                "");

            return string.IsNullOrWhiteSpace(json)
                ? new List<SavedTemplate>()
                : JsonSerializer.Deserialize<List<SavedTemplate>>(json)
                    ?? new List<SavedTemplate>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[StorePage] Template load error: {ex}");

            return new List<SavedTemplate>();
        }
    }

    // =========================================================
    // АВТОМАТИЧЕСКИЙ ВЫБОР ЭМОДЗИ
    // =========================================================

    private static string GuessEmoji(string name)
    {
        var n = name.ToLowerInvariant();

        if (n.Contains("мол") ||
            n.Contains("сыр") ||
            n.Contains("творог"))
            return "🥛";

        if (n.Contains("хлеб") ||
            n.Contains("бул"))
            return "🍞";

        if (n.Contains("мяс") ||
            n.Contains("кур"))
            return "🥩";

        if (n.Contains("яблок") ||
            n.Contains("фрукт") ||
            n.Contains("овощ"))
            return "🍎";

        if (n.Contains("вод"))
            return "💧";

        if (n.Contains("яйц"))
            return "🥚";

        return "🛒";
    }

    // =========================================================
    // ОТРИСОВКА СПИСКА ПОКУПОК
    // =========================================================

    private void RenderShoppingList()
    {
        if (_shopItemsContainer == null)
            return;

        _shopItemsContainer.Children.Clear();

        var filtered = _shoppingItems
            .Where(item =>
                string.IsNullOrWhiteSpace(_searchText) ||
                (item.Name ?? "").Contains(
                    _searchText,
                    StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (filtered.Count == 0)
        {
            _shopItemsContainer.Children.Add(
                new Label
                {
                    Text = _shoppingItems.Count == 0
                        ? "Список пока пуст"
                        : "Ничего не найдено",

                    TextColor = Color.FromArgb("#938DA5"),
                    FontSize = 12,
                    HorizontalTextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 20)
                });

            return;
        }

        foreach (var item in filtered)
        {
            var icon = new Label
            {
                Text = item.Emoji,
                FontSize = 23,
                VerticalOptions = LayoutOptions.Center
            };

            var title = new Label
            {
                Text = item.Name,
                FontSize = 13,

                TextColor = item.IsChecked
                    ? Color.FromArgb("#858091")
                    : Colors.White,

                TextDecorations = item.IsChecked
                    ? TextDecorations.Strikethrough
                    : TextDecorations.None,

                VerticalOptions = LayoutOptions.Center,
                LineBreakMode = LineBreakMode.TailTruncation
            };

            var quantity = new Label
            {
                Text = item.Quantity,
                FontSize = 11,
                TextColor = Color.FromArgb("#B7B0C8"),
                VerticalOptions = LayoutOptions.Center,
                HorizontalTextAlignment = TextAlignment.End
            };

            var check = new CheckBox
            {
                Color = Color.FromArgb("#A978F5"),
                IsChecked = item.IsChecked,
                VerticalOptions = LayoutOptions.Center,
                Scale = 0.9
            };

            // Не пересоздаём весь список при каждом нажатии.
            check.CheckedChanged += (_, e) =>
            {
                item.IsChecked = e.Value;

                title.TextColor = e.Value
                    ? Color.FromArgb("#858091")
                    : Colors.White;

                title.TextDecorations = e.Value
                    ? TextDecorations.Strikethrough
                    : TextDecorations.None;

                SaveShoppingList();
            };

            var row = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto)
                },

                ColumnSpacing = 5,
                Padding = new Thickness(0, 5)
            };

            row.Add(check, 0, 0);
            row.Add(icon, 1, 0);
            row.Add(title, 2, 0);
            row.Add(quantity, 3, 0);

            _shopItemsContainer.Children.Add(row);
        }
    }

    // =========================================================
    // ОТРИСОВКА МАГАЗИНОВ
    // =========================================================

    private void RenderStores()
    {
        if (_storesListLayout == null)
            return;

        _storesListLayout.Children.Clear();

        // -----------------------------------------------------
        // МАРКЕРЫ КАРТЫ
        // -----------------------------------------------------

        if (_miniMap != null && _currentLocation != null)
        {
            try
            {
                var markers = new List<MapMarker>
                {
                    new MapMarker(
                        _currentLocation.Latitude,
                        _currentLocation.Longitude,
                        "Вы здесь",
                        null,
                        true)
                };

                foreach (var store in _nearbyStores)
                {
                    markers.Add(
                        new MapMarker(
                            store.Lat,
                            store.Lng,
                            store.Name,
                            store.Address));
                }

                _miniMap.Show(
                    _currentLocation.Latitude,
                    _currentLocation.Longitude,
                    15,
                    markers);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[StorePage] Map render error: {ex}");
            }
        }

        // -----------------------------------------------------
        // НЕТ МЕСТОПОЛОЖЕНИЯ
        // -----------------------------------------------------

        if (_currentLocation == null)
        {
            _storesListLayout.Children.Add(
                new Label
                {
                    Text = "Включите GPS, чтобы найти магазины рядом",
                    FontSize = 11,
                    TextColor = Color.FromArgb("#938DA5")
                });

            return;
        }

        // -----------------------------------------------------
        // ФИЛЬТРАЦИЯ
        // -----------------------------------------------------

        var filtered = _nearbyStores
            .Where(s =>
                string.IsNullOrWhiteSpace(_searchText) ||
                (s.Name ?? "").Contains(
                    _searchText,
                    StringComparison.OrdinalIgnoreCase) ||
                (s.Address ?? "").Contains(
                    _searchText,
                    StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (filtered.Count == 0)
        {
            var msg = _nearbyStores.Count == 0
                ? "Магазины не найдены в радиусе 3 км"
                : "Ничего не найдено по запросу";

            _storesListLayout.Children.Add(
                new Label
                {
                    Text = msg,
                    FontSize = 11,
                    TextColor = Color.FromArgb("#938DA5")
                });

            return;
        }

        // -----------------------------------------------------
        // КАРТОЧКИ МАГАЗИНОВ
        // -----------------------------------------------------

        foreach (var store in filtered)
        {
            var logoText = string.IsNullOrWhiteSpace(store.Name)
                ? "?"
                : store.Name[0].ToString().ToUpperInvariant();

            var brand = new Border
            {
                WidthRequest = 31,
                HeightRequest = 31,
                StrokeThickness = 0,

                StrokeShape = new RoundRectangle
                {
                    CornerRadius = 9
                },

                BackgroundColor = Colors.White,

                Content = new Label
                {
                    Text = logoText,
                    TextColor = Color.FromArgb("#D83A43"),
                    FontAttributes = FontAttributes.Bold,
                    FontSize = 14,
                    HorizontalTextAlignment = TextAlignment.Center,
                    VerticalTextAlignment = TextAlignment.Center
                }
            };

            var name = new Label
            {
                Text = store.Name,
                FontSize = 12,
                TextColor = Colors.White,
                VerticalOptions = LayoutOptions.Center,
                LineBreakMode = LineBreakMode.TailTruncation
            };

            var distanceText =
                store.DistanceMeters is { } d
                    ? (d < 1000
                        ? $"{d:F0} м  ›"
                        : $"{d / 1000:F1} км  ›")
                    : "›";

            var distance = new Label
            {
                Text = distanceText,
                FontSize = 11,
                TextColor = Color.FromArgb("#B8A6D6"),
                VerticalOptions = LayoutOptions.Center
            };

            var row = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto)
                },

                ColumnSpacing = 8,
                Padding = new Thickness(0, 7)
            };

            row.Add(brand, 0, 0);
            row.Add(name, 1, 0);
            row.Add(distance, 2, 0);

            var capturedStore = store;

            row.GestureRecognizers.Add(
                new TapGestureRecognizer
                {
                    Command = new Command(async () =>
                        await OpenStoreMap(capturedStore))
                });

            _storesListLayout.Children.Add(row);
        }
    }

    // =========================================================
    // ОТКРЫТИЕ КАРТЫ КОНКРЕТНОГО МАГАЗИНА
    // =========================================================

    private async Task OpenStoreMap(NearbyStore store)
    {
        try
        {
            var lat = store.Lat.ToString(
                CultureInfo.InvariantCulture);

            var lon = store.Lng.ToString(
                CultureInfo.InvariantCulture);

            string uri = MapConfig.Preferred switch
            {
                MapProviderType.Yandex =>
                    $"https://yandex.ru/maps/?pt={lon},{lat}&z=18&l=map",

                MapProviderType.TwoGis =>
                    $"https://2gis.ru/geo/{lon},{lat}",

                _ =>
                    $"https://www.google.com/maps/search/?api=1&query={lat},{lon}"
            };

            await Launcher.Default.OpenAsync(uri);
        }
        catch (Exception ex)
        {
            if (!_isPageDisappearing)
            {
                await DisplayAlert(
                    "Карта",
                    $"Ошибка: {ex.Message}",
                    "OK");
            }
        }
    }

    // =========================================================
    // СВАЙП-НАВИГАЦИЯ
    // =========================================================

    private void AddSwipeNavigation(
        View element,
        SwipeDirection direction,
        int targetTab)
    {
        var swipe = new SwipeGestureRecognizer
        {
            Direction = direction,
            Threshold = 70
        };

        swipe.Swiped += (_, _) =>
        {
            BottomNavBar.SwitchToTab(targetTab, _repo);
        };

        element.GestureRecognizers.Add(swipe);
    }
}
