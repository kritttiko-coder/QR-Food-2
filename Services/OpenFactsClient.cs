using System.Text.Json;

namespace FoodExpiryApp.Services;

public record ProductInfo(string? Name, string? Brand, string? Volume, string? ImageUrl);

public sealed class OpenFactsClient
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    
    // 4 базы данных
    private readonly string[] _domains = 
    {
        "world.openfoodfacts.org",
        "world.openbeautyfacts.org",
        "world.openproductsfacts.org",
        "world.openpetfoodfacts.org"
    };

    public OpenFactsClient()
    {
        _http.DefaultRequestHeaders.Add("User-Agent", "FoodExpiryApp/0.2");
    }

    public async Task<ProductInfo?> TryGetByGtinAsync(string gtin, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(gtin)) return null;
        var ean = gtin.Length == 14 && gtin.StartsWith("0") ? gtin[1..] : gtin;

        // Запускаем все 4 запроса параллельно
        var tasks = _domains.Select(domain => FetchFromDomainAsync(domain, ean, ct)).ToList();
        
        while (tasks.Count > 0)
        {
            var finishedTask = await Task.WhenAny(tasks);
            tasks.Remove(finishedTask);
            
            var result = await finishedTask;
            if (result != null) 
            {
                // Возвращаем первый успешный результат, остальные запросы отменяются
                return result;
            }
        }

        return null;
    }

    private async Task<ProductInfo?> FetchFromDomainAsync(string domain, string ean, CancellationToken ct)
    {
        try
        {
            var url = $"https://{domain}/api/v2/product/{ean}.json?fields=product_name,brands,quantity,image_url";
            var json = await _http.GetStringAsync(url, ct);
            using var doc = JsonDocument.Parse(json);
            
            if (doc.RootElement.GetProperty("status").GetInt32() != 1) return null;
            
            var p = doc.RootElement.GetProperty("product");
            string? Get(string k) => p.TryGetProperty(k, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() : null;

            var name = Get("product_name");
            
            // Фильтруем мусор (если имя состоит только из цифр или пустое)
            if (string.IsNullOrWhiteSpace(name) || name.All(char.IsDigit))
                name = null;

            // Если имени нет, но есть бренд - возвращаем хотя бы бренд
            if (name == null && string.IsNullOrWhiteSpace(Get("brands"))) 
                return null;

            return new ProductInfo(name, Get("brands"), Get("quantity"), Get("image_url"));
        }
        catch 
        { 
            return null; 
        }
    }
}
