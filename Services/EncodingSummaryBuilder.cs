using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;

namespace SimpleFileEncodingViewer.Services;

public static class EncodingSummaryBuilder {
	public static FileTreeNode Build(FileTreeNode scanRoot) {
		Dictionary<string, List<FileTreeNode>> filesByEncoding = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, List<FileTreeNode>> filesByLineEnding = new(StringComparer.OrdinalIgnoreCase);
		CollectFiles(scanRoot, filesByEncoding, filesByLineEnding);

		List<KeyValuePair<string, List<FileTreeNode>>> encodingOrdered = OrderGroups(filesByEncoding);
		List<KeyValuePair<string, List<FileTreeNode>>> lineEndingOrdered = OrderGroups(filesByLineEnding, PreferLineEndingOrder);

		int total = encodingOrdered.Sum(kv => kv.Value.Count);
		FileTreeNode root = new() {
			Name = Strings.SummaryRootName,
			FullPath = scanRoot.FullPath,
			IsDirectory = true,
			EncodingDisplayText = LocText.Res(() => Loc.Format(Strings.SummaryTotalFiles, total)),
			DetailText = LocText.Res(() => Loc.Format(Strings.SummarySourceDir, scanRoot.FullPath))
		};

		root.Children.Add(BuildSection(
			LocText.Res(static () => Strings.SummarySectionEncoding),
			LocText.Res(() => Loc.Format(Strings.SummarySectionEncodingDetail, encodingOrdered.Count, total)),
			encodingOrdered,
			LocText.Res(static () => Strings.UnknownEncoding),
			SummaryFilterKind.Encoding));

		root.Children.Add(BuildSection(
			LocText.Res(static () => Strings.SummarySectionLineEnding),
			LocText.Res(() => Loc.Format(Strings.SummarySectionLineEndingDetail, lineEndingOrdered.Count, total)),
			lineEndingOrdered,
			LocText.Res(static () => Strings.UnknownLineEnding),
			SummaryFilterKind.LineEnding));

		root.NotifyChildrenChanged();
		root.IsExpanded = true;
		return root;
	}

	private static FileTreeNode BuildSection(
		LocText sectionName,
		LocText sectionDetail,
		List<KeyValuePair<string, List<FileTreeNode>>> groups,
		LocText unknownKey,
		SummaryFilterKind filterKind) {
		int total = groups.Sum(kv => kv.Value.Count);
		FileTreeNode section = new() {
			Name = sectionName.Resolve(),
			FullPath = "",
			IsDirectory = true,
			EncodingDisplayText = LocText.Res(() => Loc.Format(Strings.SummaryGroupCount, total)),
			DetailText = sectionDetail,
			IsExpanded = true
		};

		foreach ((string key, List<FileTreeNode> files) in groups) {
			LocText labelText = string.IsNullOrWhiteSpace(key) ? unknownKey : LocText.Literal(key);
			string label = labelText.Resolve();
			int count = files.Count;
			FileTreeNode group = new() {
				Name = label,
				FullPath = "",
				IsDirectory = true,
				FilterKind = filterKind,
				FilterValue = label,
				EncodingDisplayText = LocText.Res(() => Loc.Format(Strings.SummaryGroupCount, count)),
				DetailText = LocText.Res(() => Loc.Format(Strings.SummaryGroupDetail, label, count)),
				IsExpanded = false
			};

			foreach (FileTreeNode file in files.OrderBy(f => f.FullPath, StringComparer.OrdinalIgnoreCase)) {
				group.Children.Add(new FileTreeNode {
					Name = file.Name,
					FullPath = file.FullPath,
					IsDirectory = false,
					EncodingDisplayText = LocText.Empty,
					LineEndingDisplayText = file.LineEndingDisplayText,
					ConfidenceDisplay = file.ConfidenceDisplay,
					DetailText = file.DetailText
				});
			}

			group.NotifyChildrenChanged();
			section.Children.Add(group);
		}

		section.NotifyChildrenChanged();
		return section;
	}

	private static List<KeyValuePair<string, List<FileTreeNode>>> OrderGroups(
		Dictionary<string, List<FileTreeNode>> map,
		Comparison<string>? keyOrder = null) {
		List<KeyValuePair<string, List<FileTreeNode>>> list = [.. map];
		list.Sort((a, b) => {
			int byCount = b.Value.Count.CompareTo(a.Value.Count);
			if (byCount != 0) {
				return byCount;
			}

			if (keyOrder is not null) {
				int custom = keyOrder(a.Key, b.Key);
				if (custom != 0) {
					return custom;
				}
			}

			return StringComparer.OrdinalIgnoreCase.Compare(a.Key, b.Key);
		});

		return list;
	}

	private static int PreferLineEndingOrder(string a, string b) =>
		LineEndingRank(a).CompareTo(LineEndingRank(b));

	private static int LineEndingRank(string key) {
		if (key.Equals("CRLF", StringComparison.OrdinalIgnoreCase)) {
			return 0;
		}

		if (key.Equals("LF", StringComparison.OrdinalIgnoreCase)) {
			return 1;
		}

		if (key.Equals("CR", StringComparison.OrdinalIgnoreCase)) {
			return 2;
		}

		if (key.Equals(Strings.LineEndingMixed, StringComparison.Ordinal) ||
			key.Equals("Mixed", StringComparison.OrdinalIgnoreCase)) {
			return 3;
		}

		return 4;
	}

	private static void CollectFiles(
		FileTreeNode node,
		Dictionary<string, List<FileTreeNode>> filesByEncoding,
		Dictionary<string, List<FileTreeNode>> filesByLineEnding) {
		if (!node.IsDirectory) {
			Add(filesByEncoding, node.EncodingDisplay, Strings.UnknownEncoding, node);
			Add(filesByLineEnding, node.LineEndingDisplay, Strings.UnknownLineEnding, node);
			return;
		}

		foreach (FileTreeNode child in node.Children) {
			CollectFiles(child, filesByEncoding, filesByLineEnding);
		}
	}

	private static void Add(
		Dictionary<string, List<FileTreeNode>> map,
		string? key,
		string fallback,
		FileTreeNode node) {
		string resolved = string.IsNullOrWhiteSpace(key) ? fallback : key;
		if (!map.TryGetValue(resolved, out List<FileTreeNode>? list)) {
			list = [];
			map[resolved] = list;
		}

		list.Add(node);
	}
}
