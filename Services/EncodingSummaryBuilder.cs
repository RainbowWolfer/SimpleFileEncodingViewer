using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;

namespace SimpleFileEncodingViewer.Services;

public static class EncodingSummaryBuilder
{
    public static FileTreeNode Build(FileTreeNode scanRoot)
    {
        var filesByEncoding = new Dictionary<string, List<FileTreeNode>>(StringComparer.OrdinalIgnoreCase);
        var filesByLineEnding = new Dictionary<string, List<FileTreeNode>>(StringComparer.OrdinalIgnoreCase);
        CollectFiles(scanRoot, filesByEncoding, filesByLineEnding);

        var encodingOrdered = OrderGroups(filesByEncoding);
        var lineEndingOrdered = OrderGroups(filesByLineEnding, PreferLineEndingOrder);

        var total = encodingOrdered.Sum(kv => kv.Value.Count);
        var root = new FileTreeNode
        {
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
            LocText.Res(static () => Strings.UnknownEncoding)));

        root.Children.Add(BuildSection(
            LocText.Res(static () => Strings.SummarySectionLineEnding),
            LocText.Res(() => Loc.Format(Strings.SummarySectionLineEndingDetail, lineEndingOrdered.Count, total)),
            lineEndingOrdered,
            LocText.Res(static () => Strings.UnknownLineEnding)));

        root.NotifyChildrenChanged();
        root.IsExpanded = true;
        return root;
    }

    private static FileTreeNode BuildSection(
        LocText sectionName,
        LocText sectionDetail,
        List<KeyValuePair<string, List<FileTreeNode>>> groups,
        LocText unknownKey)
    {
        var total = groups.Sum(kv => kv.Value.Count);
        var section = new FileTreeNode
        {
            Name = sectionName.Resolve(),
            FullPath = "",
            IsDirectory = true,
            EncodingDisplayText = LocText.Res(() => Loc.Format(Strings.SummaryGroupCount, total)),
            DetailText = sectionDetail,
            IsExpanded = true
        };

        foreach (var (key, files) in groups)
        {
            var labelText = string.IsNullOrWhiteSpace(key) ? unknownKey : LocText.Literal(key);
            var label = labelText.Resolve();
            var count = files.Count;
            var group = new FileTreeNode
            {
                Name = label,
                FullPath = "",
                IsDirectory = true,
                EncodingDisplayText = LocText.Res(() => Loc.Format(Strings.SummaryGroupCount, count)),
                DetailText = LocText.Res(() => Loc.Format(Strings.SummaryGroupDetail, label, count)),
                IsExpanded = false
            };

            foreach (var file in files.OrderBy(f => f.FullPath, StringComparer.OrdinalIgnoreCase))
            {
                group.Children.Add(new FileTreeNode
                {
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
        Comparison<string>? keyOrder = null)
    {
        var list = map.ToList();
        list.Sort((a, b) =>
        {
            var byCount = b.Value.Count.CompareTo(a.Value.Count);
            if (byCount != 0)
            {
                return byCount;
            }

            if (keyOrder is not null)
            {
                var custom = keyOrder(a.Key, b.Key);
                if (custom != 0)
                {
                    return custom;
                }
            }

            return StringComparer.OrdinalIgnoreCase.Compare(a.Key, b.Key);
        });
        return list;
    }

    private static int PreferLineEndingOrder(string a, string b) =>
        LineEndingRank(a).CompareTo(LineEndingRank(b));

    private static int LineEndingRank(string key)
    {
        if (key.Equals("CRLF", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (key.Equals("LF", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if (key.Equals("CR", StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        if (key.Equals(Strings.LineEndingMixed, StringComparison.Ordinal) ||
            key.Equals("Mixed", StringComparison.OrdinalIgnoreCase))
        {
            return 3;
        }

        return 4;
    }

    private static void CollectFiles(
        FileTreeNode node,
        Dictionary<string, List<FileTreeNode>> filesByEncoding,
        Dictionary<string, List<FileTreeNode>> filesByLineEnding)
    {
        if (!node.IsDirectory)
        {
            Add(filesByEncoding, node.EncodingDisplay, Strings.UnknownEncoding, node);
            Add(filesByLineEnding, node.LineEndingDisplay, Strings.UnknownLineEnding, node);
            return;
        }

        foreach (var child in node.Children)
        {
            CollectFiles(child, filesByEncoding, filesByLineEnding);
        }
    }

    private static void Add(
        Dictionary<string, List<FileTreeNode>> map,
        string? key,
        string fallback,
        FileTreeNode node)
    {
        var resolved = string.IsNullOrWhiteSpace(key) ? fallback : key;
        if (!map.TryGetValue(resolved, out var list))
        {
            list = [];
            map[resolved] = list;
        }

        list.Add(node);
    }
}
