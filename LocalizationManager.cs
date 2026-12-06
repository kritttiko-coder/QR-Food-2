using Microsoft.Maui.Storage;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace FoodExpiryApp;

public class LocalizationManager : INotifyPropertyChanged
{
    public static LocalizationManager Instance { get; } = new();
    private string _currentLanguageCode;
    public static readonly string[] SupportedLanguages = { "ru", "en" };
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? LanguageChanged;

    private LocalizationManager()
    {
        _currentLanguageCode = Preferences.Default.Get("app_language", "ru");
        ApplyLanguage(_currentLanguageCode);
    }

    public string CurrentLanguageCode => _currentLanguageCode;

    public void SetLanguage(string langCode)
    {
        if (_currentLanguageCode == langCode) return;
        _currentLanguageCode = langCode;
        Preferences.Default.Set("app_language", langCode);
        ApplyLanguage(langCode);
        LanguageChanged?.Invoke();
        OnPropertyChanged(nameof(CurrentLanguageCode));
    }

    private void ApplyLanguage(string langCode)
    {
        var culture = new CultureInfo(langCode);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
    }

    public string this[string key] => _currentLanguageCode switch
    {
        "en" => GetEnglish(key),
        _ => GetRussian(key)
    };

    private string GetRussian(string key) => key switch
    {
        "MyProducts" => "Мои продукты", "FridgeCount" => "Ваш холодильник", "ProductsCount" => "продуктов",
        "SearchPlaceholder" => "Поиск продуктов...", "Scan" => "Сканировать", "Add" => "Добавить",
        "EmptyFridge" => "Здесь пока нет продуктов.\nНажми «Добавить», чтобы начать.", "NothingFound" => "Ничего не найдено.",
        "Edit" => "Изменить", "DeleteOne" => "Удалить один", "DeleteAll" => "Удалить все", "DeleteProduct" => "Удалить", "Cancel" => "Отмена",
        "Days" => "дней", "Day" => "день", "Expired" => "Просрочен", "Today" => "Сегодня",
        "Settings" => "Настройки", "Personalize" => "Персонализируйте и изменяйте приложение под себя",
        "Language" => "Язык", "ChooseLanguage" => "Выберите язык интерфейса", "Appearance" => "Внешний вид", "AppearanceDesc" => "Тема, акцентный цвет и иконка",
        "DateTime" => "Дата и время", "DateTimeDesc" => "Дата, часы и настройки региона",
        "Info" => "Информация", "InfoDesc" => "Цвета сроков годности и категорий", "Support" => "Поддержать автора", "SupportDesc" => "Помочь развитию FoodExpiryApp",
        "Help" => "Помощь и поддержка", "HelpDesc" => "Сообщить о проблеме или ошибке", "Version" => "версия 0.2.0",
        
        // Категории
        "CatDairy" => "Молочные", "CatDrinks" => "Напитки", "CatMeat" => "Мясо и птица", "CatFish" => "Рыба и морепродукты",
        "CatVeg" => "Овощи и фрукты", "CatFreezer" => "Заморозка", "CatBakery" => "Хлебобулочные", "CatPasta" => "Макаронные",
        "CatGrains" => "Крупы и каши", "CatFats" => "Жиры и масло", "CatSpices" => "Специи", "CatSweets" => "Сахар и сладости", "CatOther" => "Другое",

        // Профиль
        "Profile" => "Профиль", "UserRole" => "Пользователь", "ChangeName" => "Изменить имя", "EditProfile" => "Редактировать профиль",
        "ChangeAvatar" => "Сменить аватарку", "ChooseAvatar" => "Выберите аватарку", "More" => "Дополнительно", "LogOut" => "Выйти из аккаунта",
        "SupportDev" => "Поддержать разработчика", "AboutApp" => "О приложении",

        // Иконки Customization
        "IconClassic" => "Базовая", "IconWinter" => "Зимняя", "IconHalloween" => "Хэллоуин", "IconMono" => "Ч/Б", "IconNeon" => "Неон",
        "ThemeBlack" => "Чёрная", "ThemeDark" => "Тёмная", "ThemeLight" => "Светлая", "AccentColor" => "Акцентный цвет", "AppIcon" => "Иконка приложения", "Preview" => "Предпросмотр",
        
        _ => key
    };

    private string GetEnglish(string key) => key switch
    {
        "MyProducts" => "My Products", "FridgeCount" => "Your fridge", "ProductsCount" => "products",
        "SearchPlaceholder" => "Search products...", "Scan" => "Scan", "Add" => "Add",
        "EmptyFridge" => "No products yet.\nTap 'Add' to start.", "NothingFound" => "Nothing found.",
        "Edit" => "Edit", "DeleteOne" => "Delete one", "DeleteAll" => "Delete all", "DeleteProduct" => "Delete", "Cancel" => "Cancel",
        "Days" => "days", "Day" => "day", "Expired" => "Expired", "Today" => "Today",
        "Settings" => "Settings", "Personalize" => "Personalize and customize the app",
        "Language" => "Language", "ChooseLanguage" => "Choose interface language", "Appearance" => "Appearance", "AppearanceDesc" => "Theme, accent color and icon",
        "DateTime" => "Date & Time", "DateTimeDesc" => "Date, clock and region settings",
        "Info" => "Information", "InfoDesc" => "Expiry and category colors", "Support" => "Support the author", "SupportDesc" => "Help develop FoodExpiryApp",
        "Help" => "Help & Support", "HelpDesc" => "Report a problem or error", "Version" => "version 0.2.0",

        // Categories
        "CatDairy" => "Dairy", "CatDrinks" => "Drinks", "CatMeat" => "Meat & Poultry", "CatFish" => "Fish & Seafood",
        "CatVeg" => "Fruits & Vegetables", "CatFreezer" => "Frozen", "CatBakery" => "Bakery", "CatPasta" => "Pasta",
        "CatGrains" => "Grains", "CatFats" => "Fats & Oils", "CatSpices" => "Spices", "CatSweets" => "Sweets", "CatOther" => "Other",

        // Profile
        "Profile" => "Profile", "UserRole" => "User", "ChangeName" => "Change name", "EditProfile" => "Edit Profile",
        "ChangeAvatar" => "Change avatar", "ChooseAvatar" => "Choose avatar", "More" => "More", "LogOut" => "Log out",
        "SupportDev" => "Support developer", "AboutApp" => "About app",

        // Customization Icons
        "IconClassic" => "Classic", "IconWinter" => "Winter", "IconHalloween" => "Halloween", "IconMono" => "B&W", "IconNeon" => "Neon",
        "ThemeBlack" => "Black", "ThemeDark" => "Dark", "ThemeLight" => "Light", "AccentColor" => "Accent color", "AppIcon" => "App icon", "Preview" => "Preview",

        _ => key
    };

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public static class Loc
{
    public static string T(string key) => LocalizationManager.Instance[key];
}
