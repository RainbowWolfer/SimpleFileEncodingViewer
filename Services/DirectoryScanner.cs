using System.Collections.Frozen;
using System.Diagnostics;
using System.IO;
using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;

namespace SimpleFileEncodingViewer.Services;

public static class DirectoryScanner {
	private const long ProgressThrottleMs = 60;

	private static readonly FrozenSet<string> SkippedDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
		"bin",
		"obj",
		"node_modules",
		".git",
		".vs",
		".idea",
		"packages",
		"dist",
		"build",
		".svn",
		"__pycache__"
	}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

	public static async Task<FileTreeNode?> ScanAsync(
		string rootPath,
		IProgress<(int scanned, string current)>? progress = null,
		CancellationToken cancellationToken = default) {
		if (!Directory.Exists(rootPath)) {
			return null;
		}

		return await Task.Run(() => {
			int scanned = 0;
			long lastReportTick = 0;
			string trimmed = rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			string rootName = Path.GetFileName(trimmed);
			if (string.IsNullOrWhiteSpace(rootName)) {
				rootName = rootPath;
			}

			MutableNode root = new() {
				Name = rootName,
				FullPath = rootPath,
				IsDirectory = true
			};

			BuildTree(root, progress, ref scanned, ref lastReportTick, cancellationToken);
			return ToObservable(root);
		}, cancellationToken).ConfigureAwait(false);
	}

	private static void BuildTree(
		MutableNode node,
		IProgress<(int scanned, string current)>? progress,
		ref int scanned,
		ref long lastReportTick,
		CancellationToken cancellationToken) {
		cancellationToken.ThrowIfCancellationRequested();

		List<string> directories;
		List<string> files;

		try {
			directories = [.. Directory.EnumerateDirectories(node.FullPath).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)];
			files = [.. Directory.EnumerateFiles(node.FullPath).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)];
		} catch (UnauthorizedAccessException ex) {
			Debug.WriteLine(ex);
			node.Detail = LocText.Res(static () => Strings.DetNoAccess);
			return;
		} catch (IOException ex) {
			Debug.WriteLine(ex);
			node.Detail = LocText.Literal(ex.Message);
			return;
		}

		foreach (string dir in directories) {
			cancellationToken.ThrowIfCancellationRequested();

			string name = Path.GetFileName(dir);
			if (ShouldSkipDirectory(name)) {
				continue;
			}

			MutableNode child = new() {
				Name = name,
				FullPath = dir,
				IsDirectory = true
			};

			BuildTree(child, progress, ref scanned, ref lastReportTick, cancellationToken);

			if (child.Children.Count > 0) {
				node.Children.Add(child);
			}
		}

		foreach (string file in files) {
			cancellationToken.ThrowIfCancellationRequested();

			if (!EncodingDetector.IsLikelyTextFile(file)) {
				continue;
			}

			scanned++;
			if (progress is not null) {
				long now = Environment.TickCount64;
				if (scanned == 1 || (now - lastReportTick) >= ProgressThrottleMs) {
					lastReportTick = now;
					progress.Report((scanned, file));
				}
			}

			EncodingResult result = EncodingDetector.Detect(file);
			node.Children.Add(new MutableNode {
				Name = Path.GetFileName(file),
				FullPath = file,
				IsDirectory = false,
				EncodingDisplay = result.DisplayName,
				LineEndingDisplay = result.LineEnding,
				ConfidenceDisplay = result.Confidence <= 0
					? ""
					: result.HasBom
						? "BOM"
						: $"{result.Confidence:P0}",
				Detail = result.Detail
			});
		}
	}

	private static FileTreeNode ToObservable(MutableNode source) {
		FileTreeNode node = new() {
			Name = source.Name,
			FullPath = source.FullPath,
			IsDirectory = source.IsDirectory,
			EncodingDisplayText = source.EncodingDisplay,
			LineEndingDisplayText = source.LineEndingDisplay,
			ConfidenceDisplay = source.ConfidenceDisplay,
			DetailText = source.Detail
		};

		foreach (MutableNode child in source.Children) {
			node.Children.Add(ToObservable(child));
		}

		return node;
	}

	internal static bool ShouldSkipDirectory(string name) => SkippedDirectories.Contains(name);

	private sealed class MutableNode {
		public string Name { get; init; } = "";
		public string FullPath { get; init; } = "";
		public bool IsDirectory { get; init; }
		public LocText EncodingDisplay { get; set; } = LocText.Empty;
		public LocText LineEndingDisplay { get; set; } = LocText.Empty;
		public string ConfidenceDisplay { get; set; } = "";
		public LocText Detail { get; set; } = LocText.Empty;
		public List<MutableNode> Children { get; } = [];
	}
}
