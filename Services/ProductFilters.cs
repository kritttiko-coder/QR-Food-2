using FoodExpiryApp.Models;

namespace FoodExpiryApp.Services;

public static class ProductFilters
{
    public const string Dairy = "CatDairy";
    public const string Meat = "CatMeat";
    public const string Fish = "CatFish";
    public const string FruitsVeg = "CatVeg";
    public const string Drinks = "CatDrinks";
    public const string Frozen = "CatFreezer";
    public const string Bakery = "CatBakery";
    public const string Pasta = "CatPasta";
    public const string Grains = "CatGrains";
    public const string Fats = "CatFats";
    public const string Spices = "CatSpices";
    public const string Sweets = "CatSweets";
    public const string Other = "CatOther";

    public static readonly string[] Order =
    {
        Dairy, Meat, Fish, FruitsVeg, Bakery, Pasta, Grains, Fats, Spices, Sweets, Drinks, Frozen, Other
    };

    private static readonly Dictionary<string, string[]> _keywords = new()
    {
        [Dairy] = new[] { "молок", "кефир", "сыр", "творог", "йогурт", "сметан", "масло", "ряжен", "простокваш", "сливк", "milk", "cheese", "yogurt", "kefir", "cream", "butter", "curd" },
        [Meat] = new[] { "мясо", "куриц", "свинин", "говядин", "фарш", "колбас", "сосиск", "бекон", "индейк", "ветчин", "meat", "chicken", "beef", "pork", "sausage", "ham", "bacon" },
        [Fish] = new[] { "рыб", "лосос", "тунец", "селедк", "сардин", "скумбри", "морепродукт", "креветк", "fish", "salmon", "tuna", "seafood", "shrimp" },
        [FruitsVeg] = new[] { "яблок", "банан", "апельсин", "картош", "морков", "капуст", "помидор", "огурц", "лук", "чеснок", "брокколи", "виноград", "груш", "лимон", "ягод", "клубник", "apple", "banana", "orange", "potato", "tomato", "carrot", "onion", "lemon", "grape", "pear", "cucumber", "cabbage" },
        [Bakery] = new[] { "хлеб", "батон", "булк", "булоч", "пирог", "лаваш", "bread", "bun", "loaf", "baguette", "pie" },
        [Pasta] = new[] { "макарон", "спагетти", "паста", "вермишель", "лапша", "pasta", "spaghetti", "noodle" },
        [Grains] = new[] { "круп", "рис", "гречк", "овсянк", "пшено", "перлов", "rice", "buckwheat", "oatmeal", "grain" },
        [Fats] = new[] { "масло растит", "оливков", "подсолнечн", "маргарин", "жир", "oil", "margarine", "lard" },
        [Spices] = new[] { "специ", "перец", "соль", "приправ", "корица", "spice", "pepper", "salt", "cinnamon" },
        [Sweets] = new[] { "торт", "пирож", "печен", "конфет", "шоколад", "сахар", "мед", "варенье", "cake", "cookie", "chocolate", "candy", "sweet", "dessert", "sugar", "honey" },
        [Drinks] = new[] { "вода", "сок", "кола", "чай", "кофе", "квас", "лимонад", "энергетик", "пиво", "вино", "морс", "компот", "water", "juice", "cola", "tea", "coffee", "beer", "wine" },
        [Frozen] = new[] { "морожен", "пельмен", "заморож", "наггетс", "вареник", "frozen", "ice cream", "dumpling" }
    };

    public static string GetCategory(Product p)
    {
        var cat = p.Category;
        if (!string.IsNullOrWhiteSpace(cat) && cat != Other && cat != "Другое" && cat != "Other")
            return NormalizeKey(cat);
        return DetectCategoryByName(p.Name);
    }

    public static int SortIndex(string cat)
    {
        var idx = Array.IndexOf(Order, cat);
        return idx < 0 ? Order.Length : idx;
    }

    private static string NormalizeKey(string cat)
    {
        // Простая проверка на старое название (Мясо и рыба)
        if (cat == "Мясо и рыба" || cat == "Meat & Fish") return Meat; 
        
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
