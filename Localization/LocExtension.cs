using System.Windows.Data;
using System.Windows.Markup;

namespace SimpleFileEncodingViewer.Localization;

/// <summary>
/// XAML markup: Content="{loc:Loc Key=Browse}" — live-updates when language changes.
/// Pass a <see cref="LocKey"/> member for design-time IntelliSense and compile-time checking.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public LocExtension()
    {
    }

    public LocExtension(LocKey key) => Key = key;

    [ConstructorArgument("key")]
    public LocKey Key { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (Key == LocKey.None)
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
