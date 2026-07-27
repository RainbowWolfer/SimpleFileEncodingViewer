using System.Windows.Data;
using System.Windows.Markup;

namespace SimpleFileEncodingViewer.Localization;

/// <summary>
/// XAML markup: Content="{loc:Loc Browse}" — live-updates when language changes.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public LocExtension()
    {
    }

    public LocExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (string.IsNullOrWhiteSpace(Key))
        {
            return "";
        }

        var binding = new Binding($"[{Key}]")
        {
            Source = LocBinder.Instance,
            Mode = BindingMode.OneWay
        };

        return binding.ProvideValue(serviceProvider);
    }
}
