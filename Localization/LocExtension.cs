using System.Windows.Data;
using System.Windows.Markup;

namespace SimpleFileEncodingViewer.Localization;

/// <summary>
/// XAML markup: Content="{loc:Loc Key=Browse}" — live-updates when language changes.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class LocExtension : MarkupExtension {
	public LocExtension() {
	}

	public LocExtension(LocKey key) => Key = key;

	[ConstructorArgument("key")]
	public LocKey Key { get; set; }

	public override object ProvideValue(IServiceProvider serviceProvider) {
		if (Key == LocKey.None) {
			return "";
		}

		Binding binding = new($"[{Key}]") {
			Source = LocBinder.Instance,
			Mode = BindingMode.OneWay
		};

		return binding.ProvideValue(serviceProvider);
	}
}
