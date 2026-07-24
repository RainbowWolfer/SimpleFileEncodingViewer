using System.Windows;

namespace SimpleFileEncodingViewer.Localization;

public static class Loc
{
    public const string English = "en";
    public const string Chinese = "zh";

    private static ResourceDictionary? _currentDict;

    public static string CurrentLanguage { get; private set; } = English;

    public static event Action? LanguageChanged;

    public static void Initialize(string language = English) => SetLanguage(language, force: true);

    public static void SetLanguage(string language, bool force = false)
    {
        language = language.Equals(Chinese, StringComparison.OrdinalIgnoreCase) ? Chinese : English;
        if (!force && language == CurrentLanguage)
        {
            return;
        }

        var dict = new ResourceDictionary
        {
            Source = new Uri(
                language == Chinese
                    ? "pack://application:,,,/Localization/Strings.zh.xaml"
                    : "pack://application:,,,/Localization/Strings.en.xaml",
                UriKind.Absolute)
        };

        var appResources = Application.Current.Resources.MergedDictionaries;
        if (_currentDict is not null)
        {
            appResources.Remove(_currentDict);
        }

        appResources.Add(dict);
        _currentDict = dict;
        CurrentLanguage = language;
        LanguageChanged?.Invoke();
    }

    public static void ToggleLanguage() =>
        SetLanguage(CurrentLanguage == Chinese ? English : Chinese);

    public static string T(string key)
    {
        if (Application.Current?.TryFindResource(key) is string value)
        {
            return value;
        }

        return key;
    }

    public static string Tf(string key, params object[] args)
    {
        var format = T(key);
        try
        {
            return string.Format(format, args);
        }
        catch (FormatException)
        {
            return format;
        }
    }
}
