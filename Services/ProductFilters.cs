using FoodExpiryApp.Models;

namespace FoodExpiryApp.Services;

public static class ProductFilters
{
    public const string Dairy    = "Молочные";
    public const string MeatFish = "Мясо и рыба";
    public const string FruitsVeg = "Овощи и фрукты";
    public const string Drinks   = "Напитки";
    public const string Frozen   = "Заморозка";
    public const string Other    = "Другое";

    /// <summary>Порядок чипов в UI.</summary>
    public static readonly string[] Order =
    {
        Dairy, MeatFish, FruitsVeg, Drinks, Frozen, Other
    };

    private static readonly Dictionary<string, string[]> _keywords = new()
    {
        [Dairy] = new[]
        {
            "молок", "кефир", "сыр", "творог", "йогурт", "сметан", "масло", "ряжен",
            "простокваш", "сливк", "milk", "cheese", "yogurt", "kefir", "cream", "butter", "curd"
        },
        [MeatFish] = new[]
        {
            "мясо", "куриц", "свинин", "говядин", "фарш", "колбас", "сосиск", "рыб", "лосос",
            "тунец", "селедк", "сардин", "скумбри", "meat", "chicken", "beef", "pork", "fish",
            "salmon", "tuna", "sausage", "ham", "bacon"
        },
        [FruitsVeg] = new[]
        {
            "яблок", "банан", "апельсин", "картош", "морков", "капуст", "помидор", "огурц",
            "лук", "чеснок", "брокколи", "виноград", "груш", "лимон", "ягод", "клубник",
            "apple", "banana", "orange", "potato", "tomato", "carrot", "onion", "lemon",
            "grape", "pear", "cucumber", "cabbage"
        },
        [Drinks] = new[]
        {
            "вода", "сок", "кола", "чай", "кофе", "квас", "лимонад", "энергетик", "пиво",
            "вино", "морс", "компот", "water", "juice", "cola", "tea", "coffee", "beer", "wine"
        },
        [Frozen] = new[]
        {
            "морожен", "пельмен", "заморож", "наггетс", "вареник", "frozen", "ice cream", "dumpling"
        }
    };

    /// <summary>Категория товара с учётом поля Category. Если пусто/Другое — авто-детект по имени.</summary>
    public static string GetCategory(Product p)
    {
        var cat = p.Category;
        if (!string.IsNullOrWhiteSpace(cat) && cat != Other && cat != "Other" && cat != "другое")
            return NormalizeKey(cat);
        return DetectCategoryByName(p.Name);
    }

    /// <summary>Индекс для стабильной сортировки чипов. Неизвестные — перед Other.</summary>
    public static int SortIndex(string cat)
    {
        var idx = Array.IndexOf(Order, cat);
        return idx < 0 ? Order.Length : idx;
    }

    private static string NormalizeKey(string cat)
    {
        foreach (var key in Order)
            if (string.Equals(cat, key, StringComparison.OrdinalIgnoreCase))
                return key;
        return cat;
    }

    public static string DetectCategoryByName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Other;
        var lower = name.ToLowerInvariant();

        foreach (var kv in _keywords)
            if (kv.Value.Any(k => lower.Contains(k)))
                return kv.Key;

        return Other;
    }
}
