using System.Text.RegularExpressions;
using System.Net;

namespace FoodExpiryApp.Services;

public sealed class WebSearchParser
{
    private readonly HttpClient _http;

    public WebSearchParser(HttpClient http)
    {
        _http = http;
        _http.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
    }

    public async Task<ProductInfo?> SearchAsync(string gtin, CancellationToken ct = default)
    {
        try
        {
            // 1. Ищем в DuckDuckGo HTML версии (она отдает чистый HTML без JS)
            var searchUrl = $"https://html.duckduckgo.com/html/?q={gtin}";
            var html = await _http.GetStringAsync(searchUrl, ct);

            // 2. Достаем первую ссылку из результатов
            var linkMatch = Regex.Match(html, @"<a rel=""nofollow"" class=""result__a"" href=""(.*?)""");
            if (!linkMatch.Success) return null;

            var targetUrl = WebUtility.HtmlDecode(linkMatch.Groups[1].Value);
            
            // Если ссылка редиректит через DuckDuckGo - вытаскиваем реальный URL
            var uddgMatch = Regex.Match(targetUrl, @"uddg=(.*?)&");
            if (uddgMatch.Success)
                targetUrl = Uri.UnescapeDataString(uddgMatch.Groups[1].Value);

            // 3. Заходим на страницу магазина (Ozon, WB, Магнит и т.д.)
            var pageHtml = await _http.GetStringAsync(targetUrl, ct);

            // 4. Парсим OpenGraph теги
            string? title = ExtractOgTag(pageHtml, "og:title") ?? ExtractTitleTag(pageHtml);
            string? image = ExtractOgTag(pageHtml, "og:image");

            // Чистим название от мусора (например "купить в Ozon")
            if (title != null)
            {
                title = Regex.Replace(title, @"(купить|в Ozon|Wildberries|Магнит|Лента|Яндекс Маркет|–|—|\|).*$", "", RegexOptions.IgnoreCase).Trim();
                if (string.IsNullOrWhiteSpace(title) || title.All(char.IsDigit)) title = null;
            }

            if (title == null) return null;

            return new ProductInfo(title, null, null, image);
        }
        catch 
        {
            return null;
        }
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
