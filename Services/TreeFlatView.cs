using System.Collections.ObjectModel;
using SimpleFileEncodingViewer.Models;

namespace SimpleFileEncodingViewer.Services;

/// <summary>
/// Flattens a hierarchical tree into rows visible in a DataGrid,
/// respecting each directory node's IsExpanded state.
/// </summary>
public sealed class TreeFlatView
{
    private FileTreeNode? _root;
    public ObservableCollection<FileTreeNode> Rows { get; } = [];

    public FileTreeNode? Root => _root;

    public void SetRoot(FileTreeNode? root)
    {
        _root = root;
        if (_root is not null)
        {
            AssignDepth(_root, 0);
            _root.IsExpanded = true;
        }

        Rebuild();
    }

    public void Rebuild()
    {
        Rows.Clear();
        if (_root is null)
        {
            return;
        }

        AppendVisible(_root);
    }

    public void Toggle(FileTreeNode node)
    {
        if (!node.HasChildren)
        {
            return;
        }

        node.IsExpanded = !node.IsExpanded;
        Rebuild();
    }

    public void ExpandAll()
    {
        if (_root is null)
        {
            return;
        }

        SetExpandedRecursive(_root, true);
        Rebuild();
    }

    public void CollapseAll()
    {
        if (_root is null)
        {
            return;
        }

        SetExpandedRecursive(_root, false);
        _root.IsExpanded = true;
        Rebuild();
    }

    private static void AssignDepth(FileTreeNode node, int depth)
    {
        node.Depth = depth;
        foreach (var child in node.Children)
        {
            child.Parent = node;
            AssignDepth(child, depth + 1);
        }

        node.NotifyChildrenChanged();
    }

    private void AppendVisible(FileTreeNode node)
    {
        Rows.Add(node);
        if (!node.IsExpanded)
        {
            return;
        }

        foreach (var child in node.Children)
        {
            AppendVisible(child);
        }
    }

    private static void SetExpandedRecursive(FileTreeNode node, bool expanded)
    {
        if (node.HasChildren)
        {
            node.IsExpanded = expanded;
        }

        foreach (var child in node.Children)
        {
            SetExpandedRecursive(child, expanded);
        }
    }
}
