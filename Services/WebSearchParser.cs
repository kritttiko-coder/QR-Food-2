using System.Text.RegularExpressions;
using System.Net;

namespace FoodExpiryApp.Services;

public sealed class WebSearchParser
{
    private readonly HttpClient _http;

    private readonly string[] _allowedDomains = 
    { 
        "ozon.ru", "wildberries.ru", "market.yandex.ru", "magnit.ru", 
        "lenta.com", "perekrestok.ru", "auchan.ru", "metro-cc.ru", 
        "utkonos.ru", "vkusvill.ru", "samokat.ru", "dns-shop.ru",
        "mvideo.ru", "citilink.ru", "eldorado.ru"
    };

    public WebSearchParser(HttpClient http)
    {
        _http = http;
        _http.DefaultRequestHeaders.Add("User-Agent", 
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
        _http.DefaultRequestHeaders.Add("Accept-Language", "ru-RU,ru;q=0.9,en;q=0.8");
    }

    public async Task<ProductInfo?> SearchAsync(string gtin, CancellationToken ct = default)
    {
        // Пробуем сначала DuckDuckGo, потом Bing
        var result = await TryDuckDuckGoAsync(gtin, ct);
        if (result != null) return result;

        result = await TryBingAsync(gtin, ct);
        return result;
    }

    private async Task<ProductInfo?> TryDuckDuckGoAsync(string gtin, CancellationToken ct)
    {
        try
        {
            var html = await _http.GetStringAsync($"https://html.duckduckgo.com/html/?q={gtin}", ct);
            var links = ExtractLinks(html, @"<a rel=""nofollow"" class=""result__a"" href=""(.*?)""");
            return await ParseFirstAllowedPageAsync(links, ct);
        }
        catch { return null; }
    }

    private async Task<ProductInfo?> TryBingAsync(string gtin, CancellationToken ct)
    {
        try
        {
            var html = await _http.GetStringAsync($"https://www.bing.com/search?q={gtin}", ct);
            // Bing прячет ссылки в <h2><a href="...">
            var links = ExtractLinks(html, @"<h2><a href=""(.*?)""");
            return await ParseFirstAllowedPageAsync(links, ct);
        }
        catch { return null; }
    }

    private List<string> ExtractLinks(string html, string pattern)
    {
        var result = new List<string>();
        foreach (Match m in Regex.Matches(html, pattern))
        {
            var url = WebUtility.HtmlDecode(m.Groups[1].Value);
            
            // Расшифровываем редиректы Bing (бывают через bing.com/ck/a)
            if (url.Contains("bing.com/ck/a"))
            {
                var match = Regex.Match(url, @"u=a1([^&]+)");
                if (match.Success)
                {
                    try { url = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(match.Groups[1].Value)); }
                    catch { continue; }
                }
            }

            if (_allowedDomains.Any(d => url.Contains(d)))
                result.Add(url);
        }
        return result;
    }

    private async Task<ProductInfo?> ParseFirstAllowedPageAsync(List<string> urls, CancellationToken ct)
    {
        foreach (var url in urls.Take(3)) // Пробуем первые 3 магазина, если первый не отдаст данные
        {
            try
            {
                var pageHtml = await _http.GetStringAsync(url, ct);
                string? title = ExtractOgTag(pageHtml, "og:title") ?? ExtractTitleTag(pageHtml);
                string? image = ExtractOgTag(pageHtml, "og:image");

                if (title != null)
                {
                    title = Regex.Replace(title, @"(купить|в Ozon|Wildberries|Магнит|Лента|Яндекс Маркет|–|—|\|).*$", "", RegexOptions.IgnoreCase).Trim();
                    if (!string.IsNullOrWhiteSpace(title) && !title.All(char.IsDigit))
                        return new ProductInfo(title, null, null, image);
                }
            }
            catch { }
        }
        return null;
    }

    private string? ExtractOgTag(string html, string property)
    {
        var match = Regex.Match(html, $@"<meta\s+property=""{property}""\s+content=""(.*?)""", RegexOptions.IgnoreCase);
        if (!match.Success) 
            match = Regex.Match(html, $@"<meta\s+content=""(.*?)""\s+property=""{property}""", RegexOptions.IgnoreCase);
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;
    }

    private string? ExtractTitleTag(string html)
    {
        var match = Regex.Match(html, @"<title>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value).Trim() : null;
    }
}
