using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using SimpleFileEncodingViewer.Models;

namespace SimpleFileEncodingViewer.Services;

/// <summary>
/// Flattens a hierarchical tree into rows visible in a DataGrid,
/// respecting each directory node's IsExpanded state with single-notification bulk resets.
/// </summary>
public sealed class TreeFlatView {
	private readonly BulkObservableCollection<FileTreeNode> _rows = [];
	private FileTreeNode? _root;

	public ObservableCollection<FileTreeNode> Rows => _rows;

	public FileTreeNode? Root => _root;

	public void SetRoot(FileTreeNode? root) {
		_root = root;
		if (_root is not null) {
			AssignDepth(_root, 0);
			_root.IsExpanded = true;
		}

		Rebuild();
	}

	public void Rebuild() {
		if (_root is null) {
			_rows.ResetWith([]);
			return;
		}

		List<FileTreeNode> visible = [];
		AppendVisible(_root, visible);
		_rows.ResetWith(visible);
	}

	public void Toggle(FileTreeNode node) {
		if (!node.HasChildren) {
			return;
		}

		node.IsExpanded = !node.IsExpanded;
		Rebuild();
	}

	public void ExpandAll() {
		if (_root is null) {
			return;
		}

		SetExpandedRecursive(_root, true);
		Rebuild();
	}

	public void CollapseAll() {
		if (_root is null) {
			return;
		}

		SetExpandedRecursive(_root, false);
		_root.IsExpanded = true;
		Rebuild();
	}

	private static void AssignDepth(FileTreeNode node, int depth) {
		node.Depth = depth;
		foreach (FileTreeNode child in node.Children) {
			child.Parent = node;
			AssignDepth(child, depth + 1);
		}

		node.NotifyChildrenChanged();
	}

	private static void AppendVisible(FileTreeNode node, List<FileTreeNode> target) {
		target.Add(node);
		if (!node.IsExpanded) {
			return;
		}

		foreach (FileTreeNode child in node.Children) {
			AppendVisible(child, target);
		}
	}

	private static void SetExpandedRecursive(FileTreeNode node, bool expanded) {
		if (node.HasChildren) {
			node.IsExpanded = expanded;
		}

		foreach (FileTreeNode child in node.Children) {
			SetExpandedRecursive(child, expanded);
		}
	}

	private sealed class BulkObservableCollection<T> : ObservableCollection<T> {
		private static readonly PropertyChangedEventArgs CountChangedArgs = new(nameof(Count));
		private static readonly PropertyChangedEventArgs IndexerChangedArgs = new("Item[]");
		private static readonly NotifyCollectionChangedEventArgs ResetArgs = new(NotifyCollectionChangedAction.Reset);

		public void ResetWith(List<T> items) {
			CheckReentrancy();
			Items.Clear();
			foreach (T item in items) {
				Items.Add(item);
			}

			OnPropertyChanged(CountChangedArgs);
			OnPropertyChanged(IndexerChangedArgs);
			OnCollectionChanged(ResetArgs);
		}
	}
}
