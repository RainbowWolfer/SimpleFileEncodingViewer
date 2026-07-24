using System.Globalization;

namespace SimpleFileEncodingViewer.Localization;

/// <summary>
/// Runtime UI culture switcher on top of standard .resx satellite assemblies.
/// Changing culture + refreshing bound UI text does not require an app restart.
/// </summary>
public static class Loc
{
    public const string English = "en";
    public const string Chinese = "zh-Hans";

    public static string CurrentLanguage { get; private set; } = English;

    public static event Action? LanguageChanged;

    public static void Initialize(string language = English) => SetLanguage(language, force: true);

    public static void SetLanguage(string language, bool force = false)
    {
        language = Normalize(language);
        if (!force && language == CurrentLanguage)
        {
            return;
        }

        var culture = CultureInfo.GetCultureInfo(language);

        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;

        // Strongly-typed Strings.* and ResourceManager lookups honor this override.
        Strings.Culture = culture;

        CurrentLanguage = language;
        LanguageChanged?.Invoke();
    }

    public static void ToggleLanguage() =>
        SetLanguage(CurrentLanguage == Chinese ? English : Chinese);

    public static string T(string key) =>
        Strings.ResourceManager.GetString(key, Strings.Culture) ?? key;

    public static string Tf(string key, params object[] args)
    {
        var format = T(key);
        try
        {
            return string.Format(CultureInfo.CurrentCulture, format, args);
        }
        catch (FormatException)
        {
            return format;
        }
    }

    private static string Normalize(string language)
    {
        if (language.Equals(Chinese, StringComparison.OrdinalIgnoreCase) ||
            language.Equals("zh", StringComparison.OrdinalIgnoreCase) ||
            language.StartsWith("zh-", StringComparison.OrdinalIgnoreCase))
        {
            return Chinese;
        }

        return English;
    }
}
