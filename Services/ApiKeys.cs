namespace FoodExpiryApp.Services;

public static class ApiKeys
{
    // Ключ Яндекса (только для карты)
    public static string YandexJs => Environment.GetEnvironmentVariable("YANDEX_JS_KEY") ?? "";
    
    // Ключ Яндекса для поиска организаций (нет)
    public static string YandexGeo => ""; 

    // Один ключ 2ГИС для карты и для поиска
    public static string TwoGisMap => Environment.GetEnvironmentVariable("TWO_GIS_KEY") ?? "";
    public static string TwoGisCatalog => TwoGisMap; 
}
