using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimpleFileEncodingViewer.Services;

public enum AppThemeMode {
	System = 0,
	Light = 1,
	Dark = 2
}

public sealed class AppSettings {
	public string? Language { get; set; }
	public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
	public double WindowWidth { get; set; } = 1120;
	public double WindowHeight { get; set; } = 640;
	public bool IsMaximized { get; set; }
	public string? LastDirectory { get; set; }
	public bool IncludeIgnoredDirectories { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class AppSettingsJsonContext : JsonSerializerContext;

public static class AppSettingsService {
	public static string SettingsDirectory { get; } = Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
		"RainbowWolfer",
		"SimpleFileEncodingViewer");

	public static string SettingsFilePath { get; } = Path.Combine(SettingsDirectory, "settings.json");

	public static AppSettings Current { get; private set; } = new();

	public static AppSettings Load() => LoadFrom(SettingsFilePath);

	internal static AppSettings LoadFrom(string filePath) {
		try {
			if (File.Exists(filePath)) {
				string json = File.ReadAllText(filePath);
				AppSettings? parsed = JsonSerializer.Deserialize(json, AppSettingsJsonContext.Default.AppSettings);
				if (parsed is not null) {
					Current = Sanitize(parsed);
					return Current;
				}
			}
		} catch (Exception ex) {
			Debug.WriteLine(ex);
		}

		Current = new AppSettings();
		return Current;
	}

	public static void Save() => SaveTo(SettingsFilePath, Current);

	internal static void SaveTo(string filePath, AppSettings settings) {
		try {
			string? dir = Path.GetDirectoryName(filePath);
			if (!string.IsNullOrEmpty(dir)) {
				Directory.CreateDirectory(dir);
			}

			string json = JsonSerializer.Serialize(Sanitize(settings), AppSettingsJsonContext.Default.AppSettings);
			string tempPath = filePath + ".tmp";
			File.WriteAllText(tempPath, json);
			File.Move(tempPath, filePath, overwrite: true);
		} catch (Exception ex) {
			Debug.WriteLine(ex);
		}
	}

	private static AppSettings Sanitize(AppSettings settings) {
		if (double.IsNaN(settings.WindowWidth) || settings.WindowWidth < 900 || settings.WindowWidth > 7680) {
			settings.WindowWidth = 1120;
		}

		if (double.IsNaN(settings.WindowHeight) || settings.WindowHeight < 420 || settings.WindowHeight > 4320) {
			settings.WindowHeight = 640;
		}

		if (!Enum.IsDefined(settings.ThemeMode)) {
			settings.ThemeMode = AppThemeMode.System;
		}

		return settings;
	}
}
