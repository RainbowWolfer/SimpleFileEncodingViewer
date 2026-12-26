using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using SimpleFileEncodingViewer.Models;

namespace SimpleFileEncodingViewer.Services;

/// <summary>
/// Flattens a hierarchical tree into rows visible in a DataGrid,
/// supporting filtering and single-notification bulk resets.
/// </summary>
public sealed class TreeFlatView {
	private readonly BulkObservableCollection<FileTreeNode> _rows = [];
	private FileTreeNode? _root;
	private string? _searchText;
	private string? _encodingFilter;
	private string? _lineEndingFilter;

	public ObservableCollection<FileTreeNode> Rows => _rows;

	public FileTreeNode? Root => _root;

	public int MatchedFileCount { get; private set; }

	public bool HasActiveFilter =>
		!string.IsNullOrWhiteSpace(_searchText)
		|| !string.IsNullOrWhiteSpace(_encodingFilter)
		|| !string.IsNullOrWhiteSpace(_lineEndingFilter);

	public void SetRoot(FileTreeNode? root) {
		_root = root;
		if (_root is not null) {
			AssignDepth(_root, 0);
			_root.IsExpanded = true;
		}

		Rebuild();
	}

	public void SetFilter(string? searchText, string? encodingFilter, string? lineEndingFilter) {
		_searchText = string.IsNullOrWhiteSpace(searchText) ? null : searchText.Trim();
		_encodingFilter = string.IsNullOrWhiteSpace(encodingFilter) ? null : encodingFilter;
		_lineEndingFilter = string.IsNullOrWhiteSpace(lineEndingFilter) ? null : lineEndingFilter;
		Rebuild();
	}

	public void ClearFilter() {
		_searchText = null;
		_encodingFilter = null;
		_lineEndingFilter = null;
		Rebuild();
	}

	public void Rebuild() {
		if (_root is null) {
			MatchedFileCount = 0;
			_rows.ResetWith([]);
			return;
		}

		List<FileTreeNode> visible = [];
		if (HasActiveFilter) {
			int matched = 0;
			AppendFiltered(_root, visible, ref matched);
			MatchedFileCount = matched;
		} else {
			AppendVisible(_root, visible);
			MatchedFileCount = _root.CountFiles();
		}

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

	private bool AppendFiltered(FileTreeNode node, List<FileTreeNode> target, ref int matchedFiles) {
		if (!node.IsDirectory) {
			if (!MatchesFile(node)) {
				return false;
			}

			target.Add(node);
			matchedFiles++;
			return true;
		}

		int insertIndex = target.Count;
		bool anyMatched = false;
		foreach (FileTreeNode child in node.Children) {
			if (AppendFiltered(child, target, ref matchedFiles)) {
				anyMatched = true;
			}
		}

		if (anyMatched) {
			target.Insert(insertIndex, node);
		}

		return anyMatched;
	}

	private bool MatchesFile(FileTreeNode file) {
		if (_encodingFilter is not null &&
			!string.Equals(file.EncodingDisplay, _encodingFilter, StringComparison.OrdinalIgnoreCase)) {
			return false;
		}

		if (_lineEndingFilter is not null &&
			!string.Equals(file.LineEndingDisplay, _lineEndingFilter, StringComparison.OrdinalIgnoreCase)) {
			return false;
		}

		if (_searchText is not null &&
			!file.Name.Contains(_searchText, StringComparison.OrdinalIgnoreCase) &&
			!file.FullPath.Contains(_searchText, StringComparison.OrdinalIgnoreCase)) {
			return false;
		}

		return true;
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
