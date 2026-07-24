using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;

namespace SimpleFileEncodingViewer.Services;

public static class EncodingSummaryBuilder
{
    public static FileTreeNode Build(FileTreeNode scanRoot)
    {
        var filesByEncoding = new Dictionary<string, List<FileTreeNode>>(StringComparer.OrdinalIgnoreCase);
        CollectFiles(scanRoot, filesByEncoding);

        var ordered = filesByEncoding
            .OrderByDescending(kv => kv.Value.Count)
            .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var total = ordered.Sum(kv => kv.Value.Count);
        var root = new FileTreeNode
        {
            Name = Loc.T("SummaryRootName"),
            FullPath = scanRoot.FullPath,
            IsDirectory = true,
            EncodingDisplay = Loc.Tf("SummaryTotalFiles", total),
            Detail = Loc.Tf("SummarySourceDir", scanRoot.FullPath)
        };

        foreach (var (encoding, files) in ordered)
        {
            var group = new FileTreeNode
            {
                Name = encoding,
                FullPath = "",
                IsDirectory = true,
                EncodingDisplay = Loc.Tf("SummaryGroupCount", files.Count),
                Detail = Loc.Tf("SummaryGroupDetail", encoding, files.Count),
                IsExpanded = false
            };

            foreach (var file in files.OrderBy(f => f.FullPath, StringComparer.OrdinalIgnoreCase))
            {
                group.Children.Add(new FileTreeNode
                {
                    Name = file.Name,
                    FullPath = file.FullPath,
                    IsDirectory = false,
                    EncodingDisplay = "",
                    ConfidenceDisplay = file.ConfidenceDisplay,
                    Detail = file.Detail
                });
            }

            group.NotifyChildrenChanged();
            root.Children.Add(group);
        }

        root.NotifyChildrenChanged();
        root.IsExpanded = true;
        return root;
    }

    private static void CollectFiles(
        FileTreeNode node,
        Dictionary<string, List<FileTreeNode>> filesByEncoding)
    {
        if (!node.IsDirectory)
        {
            var key = string.IsNullOrWhiteSpace(node.EncodingDisplay)
                ? Loc.T("UnknownEncoding")
                : node.EncodingDisplay;

            if (!filesByEncoding.TryGetValue(key, out var list))
            {
                list = [];
                filesByEncoding[key] = list;
            }

            list.Add(node);
            return;
        }

        foreach (var child in node.Children)
        {
            CollectFiles(child, filesByEncoding);
        }
    }
}
