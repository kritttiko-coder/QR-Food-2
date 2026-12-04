using FoodExpiryApp.Services.Maps;
using Microsoft.Maui.Controls.Shapes;

namespace FoodExpiryApp.Controls;

public sealed class MiniMapView : ContentView
{
    private WebView? _web;
    private readonly IReadOnlyList<IMapProvider> _providers;
    private readonly Border _container;
    
    // Запоминаем последний запрос, чтобы не перезагружать WebView без надобности
    private string _lastHtml = "";

    public MiniMapView(IReadOnlyList<IMapProvider> providers)
    {
        _providers = providers;
        _container = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            Padding = 0,
            BackgroundColor = Color.FromArgb("#111116")
        };
        
        try { _container.SetDynamicResource(Border.StrokeProperty, ThemeManager.Border); } catch { }
        Content = _container;
    }

    public void Show(double lat, double lng, int zoom, IReadOnlyList<MapMarker> markers)
    {
        try
        {
            var preferred = MapConfig.Preferred;
            var p = _providers.FirstOrDefault(x => x.Type == preferred && x.IsConfigured)
                 ?? _providers.FirstOrDefault(x => x.Type == MapProviderType.Osm && x.IsConfigured)
                 ?? _providers.FirstOrDefault(x => x.IsConfigured);
                 
            if (p == null)
            {
                _container.Content = new Label 
                { 
                    Text = "Нет доступных карт (проверьте API-ключи)", 
                    TextColor = Colors.Gray, 
                    HorizontalOptions = LayoutOptions.Center, 
                    VerticalOptions = LayoutOptions.Center 
                };
                return;
            }

            var newHtml = p.BuildMapHtml(lat, lng, zoom, markers);

            // Если HTML не изменился (те же координаты и метки), ничего не делаем — предотвращаем краш
            if (newHtml == _lastHtml && _web != null) return;
            _lastHtml = newHtml;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (_web == null)
                {
                    _web = new WebView();
                    _container.Content = _web;
                }
                _web.Source = new HtmlWebViewSource { Html = newHtml };
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MiniMapView] Error: {ex.Message}");
            MainThread.BeginInvokeOnMainThread(() =>
            {
                _container.Content = new Label 
                { 
                    Text = "Ошибка загрузки карты", 
                    TextColor = Colors.Gray, 
                    HorizontalOptions = LayoutOptions.Center, 
                    VerticalOptions = LayoutOptions.Center 
                };
            });
        }
    }
}
