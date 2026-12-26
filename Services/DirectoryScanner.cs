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
		CancellationToken cancellationToken = default,
		bool includeIgnoredDirectories = false) {
		if (!Directory.Exists(rootPath)) {
			return null;
		}

		return await Task.Run(() => {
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

			List<MutableNode> pendingFiles = [];
			CollectTreeStructure(root, includeIgnoredDirectories, pendingFiles, cancellationToken);

			int scanned = 0;
			long lastReportTick = 0;
			ParallelOptions parallelOptions = new() {
				CancellationToken = cancellationToken,
				MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 2, 8)
			};

			Parallel.ForEach(pendingFiles, parallelOptions, fileNode => {
				parallelOptions.CancellationToken.ThrowIfCancellationRequested();

				EncodingResult result = EncodingDetector.Detect(fileNode.FullPath, parallelOptions.CancellationToken);
				fileNode.IsBinary = result.IsBinary && !EncodingDetector.IsKnownTextExtensionOrName(fileNode.FullPath);
				fileNode.EncodingDisplay = result.DisplayName;
				fileNode.LineEndingDisplay = result.LineEnding;
				fileNode.EncodingKind = result.EncodingKind;
				fileNode.LineEndingKind = result.LineEndingKind;
				fileNode.ConfidenceDisplay = result.Confidence <= 0
					? ""
					: result.HasBom
						? "BOM"
						: $"{result.Confidence:P0}";
				fileNode.Detail = result.Detail;

				int currentCount = Interlocked.Increment(ref scanned);
				if (progress is not null) {
					long now = Environment.TickCount64;
					long previous = Interlocked.Read(ref lastReportTick);
					if (currentCount == 1 || (now - previous) >= ProgressThrottleMs) {
						if (Interlocked.CompareExchange(ref lastReportTick, now, previous) == previous) {
							progress.Report((currentCount, fileNode.FullPath));
						}
					}
				}
			});

			PruneAndCount(root);
			return ToObservable(root);
		}, cancellationToken).ConfigureAwait(false);
	}

	private static void CollectTreeStructure(
		MutableNode node,
		bool includeIgnoredDirectories,
		List<MutableNode> pendingFiles,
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
			node.HasErrorDetail = true;
			return;
		} catch (IOException ex) {
			Debug.WriteLine(ex);
			node.Detail = LocText.Literal(ex.Message);
			node.HasErrorDetail = true;
			return;
		}

		foreach (string dir in directories) {
			cancellationToken.ThrowIfCancellationRequested();

			string name = Path.GetFileName(dir);
			if (!includeIgnoredDirectories && ShouldSkipDirectory(name)) {
				continue;
			}

			MutableNode child = new() {
				Name = name,
				FullPath = dir,
				IsDirectory = true
			};

			CollectTreeStructure(child, includeIgnoredDirectories, pendingFiles, cancellationToken);
			if (child.Children.Count > 0 || child.HasErrorDetail) {
				node.Children.Add(child);
			}
		}

		foreach (string file in files) {
			cancellationToken.ThrowIfCancellationRequested();

			if (!EncodingDetector.IsLikelyTextFile(file)) {
				continue;
			}

			MutableNode fileNode = new() {
				Name = Path.GetFileName(file),
				FullPath = file,
				IsDirectory = false
			};
			node.Children.Add(fileNode);
			pendingFiles.Add(fileNode);
		}
	}

	private static int PruneAndCount(MutableNode node) {
		if (!node.IsDirectory) {
			return node.IsBinary ? 0 : 1;
		}

		int totalFiles = 0;
		for (int i = node.Children.Count - 1; i >= 0; i--) {
			MutableNode child = node.Children[i];
			if (!child.IsDirectory) {
				if (child.IsBinary) {
					node.Children.RemoveAt(i);
				} else {
					totalFiles++;
				}
			} else {
				int subFiles = PruneAndCount(child);
				if (subFiles == 0 && !child.HasErrorDetail) {
					node.Children.RemoveAt(i);
				} else {
					totalFiles += subFiles;
				}
			}
		}

		node.FileCount = totalFiles;
		if (!node.HasErrorDetail && totalFiles > 0) {
			int count = totalFiles;
			node.Detail = LocText.Res(() => Loc.Format(Strings.SummaryTotalFiles, count));
		}

		return totalFiles;
	}

	private static FileTreeNode ToObservable(MutableNode source) {
		FileTreeNode node = new() {
			Name = source.Name,
			FullPath = source.FullPath,
			IsDirectory = source.IsDirectory,
			FileCount = source.FileCount,
			EncodingKind = source.IsDirectory ? EncodingCategory.Folder : source.EncodingKind,
			LineEndingKind = source.IsDirectory ? LineEndingCategory.None : source.LineEndingKind,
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
		public bool IsBinary { get; set; }
		public bool HasErrorDetail { get; set; }
		public int FileCount { get; set; }
		public EncodingCategory EncodingKind { get; set; }
		public LineEndingCategory LineEndingKind { get; set; }
		public LocText EncodingDisplay { get; set; } = LocText.Empty;
		public LocText LineEndingDisplay { get; set; } = LocText.Empty;
		public string ConfidenceDisplay { get; set; } = "";
		public LocText Detail { get; set; } = LocText.Empty;
		public List<MutableNode> Children { get; } = [];
	}
}
