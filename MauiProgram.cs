using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Plugin.Maui.OCR;
using BarcodeScanning;

namespace FoodExpiryApp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        // === MAUI + библиотеки ===
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseBarcodeScanning()
            .UseOcr();

        // === Базовые сервисы ===
        builder.Services.AddSingleton<HttpClient>();
        builder.Services.AddSingleton<ProductRepository>();
        builder.Services.AddSingleton<Services.ProductImageService>();
        builder.Services.AddSingleton<Services.DataMatrixCaptureService>();
        builder.Services.AddSingleton<Services.ExpiryOcrService>();
        builder.Services.AddSingleton<Services.OpenFactsClient>();
        builder.Services.AddSingleton<Services.WebSearchParser>();
        builder.Services.AddSingleton<Services.PriceService>();
        builder.Services.AddSingleton<Services.StoreService>();

        // === Карты: кеш и оркестратор ===
        builder.Services.AddSingleton<Services.Maps.PlacesCache>();
        builder.Services.AddSingleton<Services.Maps.StoreSearchService>();

        // === Получаем ключи (из GitHub Secrets через переменные окружения) ===
        string yandexJs = Services.ApiKeys.YandexJs;
        string twoGis = Services.ApiKeys.TwoGisMap;

        // === Map-провайдеры ===
        builder.Services.AddSingleton<Services.Maps.IMapProvider, Services.Maps.Providers.OsmMapProvider>();
        builder.Services.AddSingleton<Services.Maps.IMapProvider>(sp => new Services.Maps.Providers.YandexMapProvider(yandexJs));
        builder.Services.AddSingleton<Services.Maps.IMapProvider>(sp => new Services.Maps.Providers.TwoGisMapProvider(twoGis));
        builder.Services.AddSingleton<Services.Maps.IMapProvider, Services.Maps.Providers.MapboxMapProvider>();
        builder.Services.AddSingleton<Services.Maps.IMapProvider, Services.Maps.Providers.GoogleMapProvider>();

        // === Places-провайдеры ===
        builder.Services.AddSingleton<Services.Maps.IPlacesProvider>(sp => new Services.Maps.Providers.OsmPlacesProvider(sp.GetRequiredService<HttpClient>()));
        builder.Services.AddSingleton<Services.Maps.IPlacesProvider>(sp => new Services.Maps.Providers.YandexPlacesProvider(sp.GetRequiredService<HttpClient>(), ""));
        builder.Services.AddSingleton<Services.Maps.IPlacesProvider>(sp => new Services.Maps.Providers.TwoGisPlacesProvider(sp.GetRequiredService<HttpClient>(), twoGis));
        
        builder.Services.AddSingleton<Services.Maps.IPlacesProvider, Services.Maps.Providers.MapboxPlacesProvider>();
        builder.Services.AddSingleton<Services.Maps.IPlacesProvider, Services.Maps.Providers.GooglePlacesProvider>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
