using SQLite;

namespace FoodExpiryApp.Models;

public class Product
{
    [PrimaryKey, AutoIncrement] public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Variant { get; set; } = "";
    public string Category { get; set; } = "Другое";
    public string Volume { get; set; } = "";
    public string Barcode { get; set; } = "";
    public DateTime ExpiryDate { get; set; } = DateTime.Today.AddDays(7);
    
    // ЦЕНА ИЗ КАРТОЧКИ (Вводится вручную или через скан)
    public double Price { get; set; } = 0;  

    // БУДУЩАЯ ЦЕНА ИЗ МАГАЗИНОВ (Сюда будет парсер записывать среднюю цену)
    public double CatalogPrice { get; set; } = 0; 

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public string? Gtin { get; set; }
    public string? Serial { get; set; }
    public string? RemoteImageUrl { get; set; }
    public string? LocalImagePath { get; set; }
    public string? SourcesCsv { get; set; }

    [Ignore] public string GroupKey => $"{Name.Trim().ToLowerInvariant()}|{Brand.Trim().ToLowerInvariant()}|{Variant.Trim().ToLowerInvariant()}|{Category}|{Volume.Trim().ToLowerInvariant()}";
    [Ignore] public bool HasLocalImage => !string.IsNullOrEmpty(LocalImagePath) && File.Exists(LocalImagePath);

    /// <summary>
    /// ЕДИНАЯ ПЕРЕМЕННАЯ ДЛЯ ГРАФИКОВ
    /// Логика: Если парсер нашел цену в магазине, берем её. Если нет — берем ту, что ввел пользователь.
    /// </summary>
    [Ignore]
    public double EffectivePrice => CatalogPrice > 0 ? CatalogPrice : Price;
}
