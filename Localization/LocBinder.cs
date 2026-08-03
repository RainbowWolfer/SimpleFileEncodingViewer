using System.ComponentModel;

namespace SimpleFileEncodingViewer.Localization;

/// <summary>
/// Binding source for XAML localization. Raises a blanket PropertyChanged
/// when the UI culture changes so all {loc:Loc Key=...} bindings refresh.
/// </summary>
public sealed class LocBinder : INotifyPropertyChanged
{
    public static LocBinder Instance { get; } = new();

    private LocBinder()
    {
    }

    public string this[string key] =>
        Strings.ResourceManager.GetString(key, Strings.Culture) ?? key;

    public string this[LocKey key] =>
        key == LocKey.None ? "" : this[key.ToString()];

    public event PropertyChangedEventHandler? PropertyChanged;

    public void NotifyLanguageChanged() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
