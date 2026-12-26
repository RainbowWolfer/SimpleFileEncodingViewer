using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace SimpleFileEncodingViewer.Services;

public static partial class ThemeManager {
	private const int DwmwaUseImmersiveDarkMode = 20;
	private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;

	private static readonly Uri LightThemeUri = new("Themes/Light.xaml", UriKind.Relative);
	private static readonly Uri DarkThemeUri = new("Themes/Dark.xaml", UriKind.Relative);

	private static ResourceDictionary? _activeThemeDictionary;
	private static bool _listeningSystemPreference;

	public static AppThemeMode CurrentMode { get; private set; } = AppThemeMode.System;
	public static bool IsDark { get; private set; }

	public static event Action<bool>? ThemeChanged;

	public static void Initialize(AppThemeMode mode) {
		if (!_listeningSystemPreference) {
			SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
			_listeningSystemPreference = true;
		}

		Apply(mode);
	}

	public static void Shutdown() {
		if (_listeningSystemPreference) {
			SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
			_listeningSystemPreference = false;
		}
	}

	public static void Apply(AppThemeMode mode) {
		CurrentMode = mode;
		bool dark = mode switch {
			AppThemeMode.Dark => true,
			AppThemeMode.Light => false,
			_ => IsSystemDarkMode()
		};

		ApplyEffectiveTheme(dark);
	}

	public static void ApplyWindowTitleBarTheme(Window window) {
		void UpdateTitleBar() {
			nint hwnd = new WindowInteropHelper(window).Handle;
			if (hwnd == 0) {
				return;
			}

			int value = IsDark ? 1 : 0;
			try {
				if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref value, sizeof(int)) != 0) {
					_ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeBefore20H1, ref value, sizeof(int));
				}
			} catch (Exception ex) {
				Debug.WriteLine(ex);
			}
		}

		window.SourceInitialized += (_, _) => UpdateTitleBar();
		Action<bool> handler = isDark => {
			_ = isDark;
			if (window.Dispatcher.CheckAccess()) {
				UpdateTitleBar();
			} else {
				_ = window.Dispatcher.BeginInvoke(UpdateTitleBar);
			}
		};

		ThemeChanged += handler;
		window.Closed += (_, _) => ThemeChanged -= handler;

		if (new WindowInteropHelper(window).Handle != 0) {
			UpdateTitleBar();
		}
	}

	private static void ApplyEffectiveTheme(bool dark) {
		Application? app = Application.Current;
		if (app is null) {
			IsDark = dark;
			return;
		}

		Uri targetUri = dark ? DarkThemeUri : LightThemeUri;
		ResourceDictionary nextDictionary = new() { Source = targetUri };

		Collection<ResourceDictionary> merged = app.Resources.MergedDictionaries;
		int replaceIndex = -1;
		if (_activeThemeDictionary is not null) {
			replaceIndex = merged.IndexOf(_activeThemeDictionary);
		}

		if (replaceIndex < 0) {
			for (int i = 0; i < merged.Count; i++) {
				string? src = merged[i].Source?.OriginalString;
				if (src is not null &&
					(src.EndsWith("Themes/Light.xaml", StringComparison.OrdinalIgnoreCase) ||
					 src.EndsWith("Themes/Dark.xaml", StringComparison.OrdinalIgnoreCase))) {
					replaceIndex = i;
					break;
				}
			}
		}

		if (replaceIndex >= 0) {
			merged[replaceIndex] = nextDictionary;
		} else {
			merged.Add(nextDictionary);
		}

		_activeThemeDictionary = nextDictionary;
		IsDark = dark;
		ThemeChanged?.Invoke(dark);
	}

	private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) {
		if (CurrentMode != AppThemeMode.System) {
			return;
		}

		if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color)) {
			return;
		}

		Application? app = Application.Current;
		if (app is null) {
			return;
		}

		bool dark = IsSystemDarkMode();
		if (dark == IsDark) {
			return;
		}

		if (app.Dispatcher.CheckAccess()) {
			ApplyEffectiveTheme(dark);
		} else {
			_ = app.Dispatcher.BeginInvoke(() => ApplyEffectiveTheme(dark));
		}
	}

	private static bool IsSystemDarkMode() {
		try {
			using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
				@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
			object? value = key?.GetValue("AppsUseLightTheme");
			return value is int intValue && intValue == 0;
		} catch (Exception ex) {
			Debug.WriteLine(ex);
			return false;
		}
	}

	[LibraryImport("dwmapi.dll")]
	private static partial int DwmSetWindowAttribute(nint hwnd, int attribute, ref int pvAttribute, int cbAttribute);
}
