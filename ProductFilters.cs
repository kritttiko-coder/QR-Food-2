using FoodExpiryApp.Models;

namespace FoodExpiryApp;

/// <summary>
/// Общая логика фильтров и определения категорий.
/// Используется в MainPage (фильтр-чипы) и в ScanPage/ProductEditPage
/// (авто-определение категории при создании карточки).
/// </summary>
public static class ProductFilters
{
    /// <summary>Ключи категорий. Должны совпадать с ключами Loc.T("Dairy") и т.п.</summary>
    public const string Dairy      = "Dairy";
    public const string Meat       = "Meat";
    public const string Fish       = "Fish";
    public const string Fruits     = "Fruits";
    public const string Vegetables = "Vegetables";
    public const string Bread      = "Bread";
    public const string Sweets     = "Sweets";
    public const string Drinks     = "Drinks";
    public const string Eggs       = "Eggs";
    public const string Sauces     = "Sauces";
    public const string Other      = "Other";

    /// <summary>Порядок отображения чипов. "Other" всегда в конце.</summary>
    public static readonly string[] Order =
    {
        Dairy, Meat, Fish, Fruits, Vegetables, Bread, Sweets, Drinks, Eggs, Sauces, Other
    };

    /// <summary>Возвращает ключ категории товара. Если в модели пусто/"Other" — авто-детект по имени.</summary>
    public static string GetCategory(Product p)
    {
        var cat = p.Category;
        if (!string.IsNullOrWhiteSpace(cat)
            && cat != Other
            && cat != "Другое"
            && cat != "другое"
            && cat != "Other")
        {
            return NormalizeKey(cat);
        }
        return DetectCategoryByName(p.Name);
    }

    /// <summary>Приводит произвольную строку категории к одному из ключей.</summary>
    private static string NormalizeKey(string cat)
    {
        foreach (var key in Order)
            if (string.Equals(cat, key, StringComparison.OrdinalIgnoreCase))
                return key;
        // Если пользователь ввёл что-то своё — оставляем как есть (попадёт в фильтр как есть)
        return cat;
    }

    /// <summary>Авто-определение категории по названию продукта. Возвращает ключ из Order.</summary>
    public static string DetectCategoryByName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Other;
        var n = name.ToLowerInvariant();

        if (n.Contains("молок") || n.Contains("кефир") || n.Contains("сыр") || n.Contains("йогурт") ||
            n.Contains("творог") || n.Contains("сметан") || n.Contains("ряженк") || n.Contains("простокваш") ||
            n.Contains("milk") || n.Contains("kefir") || n.Contains("yogurt") || n.Contains("cheese") ||
            n.Contains("cream") || n.Contains("butter"))
            return Dairy;

        if (n.Contains("мяс") || n.Contains("куриц") || n.Contains("говяд") || n.Contains("свин") ||
            n.Contains("фарш") || n.Contains("колбас") || n.Contains("сосиск") || n.Contains("бекон") ||
            n.Contains("индейк") || n.Contains("ветчин") || n.Contains("meat") || n.Contains("chicken") ||
            n.Contains("beef") || n.Contains("pork") || n.Contains("sausage"))
            return Meat;

        if (n.Contains("рыб") || n.Contains("лосос") || n.Contains("тунец") || n.Contains("сельд") ||
            n.Contains("форель") || n.Contains("fish") || n.Contains("salmon") || n.Contains("tuna"))
            return Fish;

        if (n.Contains("яблок") || n.Contains("банан") || n.Contains("апельсин") || n.Contains("груш") ||
            n.Contains("виноград") || n.Contains("клубник") || n.Contains("малин") || n.Contains("лимон") ||
            n.Contains("ягод") || n.Contains("apple") || n.Contains("banana") || n.Contains("orange"))
            return Fruits;

        if (n.Contains("морков") || n.Contains("картош") || n.Contains("картофел") || n.Contains("помидор") ||
            n.Contains("огурц") || n.Contains("капуст") || n.Contains("свекл") || n.Contains("чеснок") ||
            n.Contains("перец") || n.Contains("onion") || n.Contains("potato") || n.Contains("tomato"))
            return Vegetables;

        if (n.Contains("хлеб") || n.Contains("батон") || n.Contains("булк") || n.Contains("булоч") ||
            n.Contains("bread") || n.Contains("bun"))
            return Bread;

        if (n.Contains("торт") || n.Contains("пирож") || n.Contains("печен") || n.Contains("конфет") ||
            n.Contains("шоколад") || n.Contains("cake") || n.Contains("cookie") || n.Contains("chocolate"))
            return Sweets;

        if (n.Contains("вода") || n.Contains("сок") || n.Contains("чай") || n.Contains("кофе") ||
            n.Contains("напиток") || n.Contains("лимонад") || n.Contains("кола") ||
            n.Contains("water") || n.Contains("juice") || n.Contains("coffee") || n.Contains("tea"))
            return Drinks;

        if (n.Contains("яйц") || n.Contains("egg")) return Eggs;

        if (n.Contains("соус") || n.Contains("кетчуп") || n.Contains("майонез") || n.Contains("горчиц") ||
            n.Contains("sauce") || n.Contains("ketchup") || n.Contains("mayo"))
            return Sauces;

        return Other;
    }
}
