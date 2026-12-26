using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Services;

namespace SimpleFileEncodingViewer;

public partial class App : Application {
	protected override void OnStartup(StartupEventArgs e) {
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

		AppSettings settings = AppSettingsService.Load();
		string initialLanguage = string.IsNullOrWhiteSpace(settings.Language)
			? CultureInfo.InstalledUICulture.Name
			: settings.Language;
		Loc.Initialize(initialLanguage);
		ThemeManager.Initialize(settings.ThemeMode);

#if DEBUG
		StartMcpProbes();
#endif

		base.OnStartup(e);

		string? initialDirectory = ResolveStartupDirectory(e.Args);
		MainWindow window = new(initialDirectory);
		MainWindow = window;
		window.Show();
	}

	protected override void OnExit(ExitEventArgs e) {
		ThemeManager.Shutdown();
#if DEBUG
		StopMcpProbes();
#endif
		base.OnExit(e);
	}

	internal static string? ResolveStartupDirectory(string[] args) {
		if (args.Length == 0) {
			return null;
		}

		string raw = args[0].Trim().Trim('"');
		if (string.IsNullOrWhiteSpace(raw)) {
			return null;
		}

		// Explorer passes drive roots like "C:\"" which loses the trailing slash after unquoting.
		if (raw.Length == 2 && raw[1] == ':') {
			raw += Path.DirectorySeparatorChar;
		}

		if (Directory.Exists(raw)) {
			return raw;
		}

		if (File.Exists(raw)) {
			return Path.GetDirectoryName(raw);
		}

		return null;
	}
}
