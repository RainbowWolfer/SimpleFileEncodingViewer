using System.IO;
using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;

namespace SimpleFileEncodingViewer.Services;

public static class DirectoryScanner
{
    public static async Task<FileTreeNode?> ScanAsync(
        string rootPath,
        IProgress<(int scanned, string current)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(rootPath))
        {
            return null;
        }

        return await Task.Run(() =>
        {
            var scanned = 0;
            var trimmed = rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var rootName = Path.GetFileName(trimmed);
            if (string.IsNullOrWhiteSpace(rootName))
            {
                rootName = rootPath;
            }

            var root = new MutableNode
            {
                Name = rootName,
                FullPath = rootPath,
                IsDirectory = true
            };

            BuildTree(root, progress, ref scanned, cancellationToken);
            return ToObservable(root);
        }, cancellationToken).ConfigureAwait(false);
    }

    private static void BuildTree(
        MutableNode node,
        IProgress<(int scanned, string current)>? progress,
        ref int scanned,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IEnumerable<string> directories;
        IEnumerable<string> files;

        try
        {
            directories = Directory.EnumerateDirectories(node.FullPath)
                .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
            files = Directory.EnumerateFiles(node.FullPath)
                .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
        }
        catch (UnauthorizedAccessException)
        {
            node.Detail = LocText.Res(static () => Strings.DetNoAccess);
            return;
        }
        catch (IOException ex)
        {
            node.Detail = LocText.Literal(ex.Message);
            return;
        }

        foreach (var dir in directories)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var name = Path.GetFileName(dir);
            if (ShouldSkipDirectory(name))
            {
                continue;
            }

            var child = new MutableNode
            {
                Name = name,
                FullPath = dir,
                IsDirectory = true
            };

            BuildTree(child, progress, ref scanned, cancellationToken);

            if (child.Children.Count > 0)
            {
                node.Children.Add(child);
            }
        }

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!EncodingDetector.IsLikelyTextFile(file))
            {
                continue;
            }

            scanned++;
            progress?.Report((scanned, file));

            var result = EncodingDetector.Detect(file);
            node.Children.Add(new MutableNode
            {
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

    private static FileTreeNode ToObservable(MutableNode source)
    {
        var node = new FileTreeNode
        {
            Name = source.Name,
            FullPath = source.FullPath,
            IsDirectory = source.IsDirectory,
            EncodingDisplayText = source.EncodingDisplay,
            LineEndingDisplayText = source.LineEndingDisplay,
            ConfidenceDisplay = source.ConfidenceDisplay,
            DetailText = source.Detail
        };

        foreach (var child in source.Children)
        {
            node.Children.Add(ToObservable(child));
        }

        return node;
    }

    private static bool ShouldSkipDirectory(string name) =>
        name is "bin" or "obj" or "node_modules" or ".git" or ".vs" or ".idea"
            or "packages" or "dist" or "build" or ".svn" or "__pycache__";

    private sealed class MutableNode
    {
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
