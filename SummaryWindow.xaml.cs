using System.Windows;
using System.Windows.Input;
using SimpleFileEncodingViewer.Helpers;
using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;
using SimpleFileEncodingViewer.Services;

namespace SimpleFileEncodingViewer;

public partial class SummaryWindow : Window {
	private readonly TreeFlatView _flatView = new();
	private readonly MainWindow? _mainWindow;
	private FileTreeNode _scanRoot;
	private int _encodingGroupCount;
	private int _lineEndingGroupCount;
	private int _fileCount;

	public SummaryWindow(FileTreeNode scanRoot, MainWindow? mainWindow = null) {
		InitializeComponent();
		WindowIconHelper.ApplyCrispIcon(this);
		ThemeManager.ApplyWindowTitleBarTheme(this);

		_scanRoot = scanRoot;
		_mainWindow = mainWindow;
		SummaryGrid.ItemsSource = _flatView.Rows;
		RebuildTree();
		Loc.LanguageChanged += OnLanguageChanged;
		Closed += (_, _) => Loc.LanguageChanged -= OnLanguageChanged;
		RefreshDynamicText();
	}

	public void UpdateRoot(FileTreeNode scanRoot) {
		_scanRoot = scanRoot;
		RebuildTree();
		RefreshDynamicText();
	}

	private void Window_PreviewKeyDown(object sender, KeyEventArgs e) {
		if (e.Key == Key.Escape) {
			e.Handled = true;
			Close();
		}
	}

	private void OnLanguageChanged() {
		if (Dispatcher.CheckAccess()) {
			ApplyLanguageChanged();
		} else {
			_ = Dispatcher.BeginInvoke(ApplyLanguageChanged);
		}
	}

	private void ApplyLanguageChanged() {
		RebuildTree();
		RefreshDynamicText();
	}

	private void RebuildTree() {
		FileTreeNode summaryRoot = EncodingSummaryBuilder.Build(_scanRoot);
		FileTreeNode? encodingSection = summaryRoot.Children.ElementAtOrDefault(0);
		FileTreeNode? lineEndingSection = summaryRoot.Children.ElementAtOrDefault(1);

		_encodingGroupCount = encodingSection?.Children.Count ?? 0;
		_lineEndingGroupCount = lineEndingSection?.Children.Count ?? 0;
		_fileCount = encodingSection?.Children.Sum(g => g.Children.Count) ?? 0;

		_flatView.SetRoot(summaryRoot);
	}

	private void RefreshDynamicText() {
		Title = Loc.Format(Strings.SummaryTitleWithCount, _fileCount);
		HeaderText.Text = Loc.Format(
			Strings.SummaryHeader,
			_encodingGroupCount,
			_lineEndingGroupCount,
			_fileCount);
	}

	private void ExpandAll_Click(object sender, RoutedEventArgs e) => _flatView.ExpandAll();

	private void CollapseAll_Click(object sender, RoutedEventArgs e) => _flatView.CollapseAll();

	private void Expander_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { DataContext: FileTreeNode node }) {
			_flatView.Toggle(node);
			e.Handled = true;
		}
	}

	private void SummaryGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e) =>
		TreeGridInteractions.SelectRowOnRightClick(SummaryGrid, e);

	private void SummaryRowContextMenu_Opened(object sender, RoutedEventArgs e) {
		TreeGridInteractions.UpdateContextMenuState(SummaryGrid, CtxOpen, CtxReveal, CtxCopyPath, CtxCopyName);

		FileTreeNode? node = SummaryGrid.SelectedItem as FileTreeNode;
		bool canFilter = _mainWindow is not null
			&& node is not null
			&& node.FilterKind != SummaryFilterKind.None
			&& !string.IsNullOrWhiteSpace(node.FilterValue);

		CtxFilterInMain.Visibility = canFilter ? Visibility.Visible : Visibility.Collapsed;
		CtxFilterSeparator.Visibility = canFilter ? Visibility.Visible : Visibility.Collapsed;
	}

	private void CtxFilterInMain_Click(object sender, RoutedEventArgs e) {
		if (_mainWindow is not null
			&& SummaryGrid.SelectedItem is FileTreeNode node
			&& node.FilterKind != SummaryFilterKind.None
			&& !string.IsNullOrWhiteSpace(node.FilterValue)) {
			_mainWindow.ApplyQuickFilter(node.FilterKind, node.FilterValue);
		}
	}

	private void CtxOpen_Click(object sender, RoutedEventArgs e) {
		if (SummaryGrid.SelectedItem is FileTreeNode node) {
			FileNodeActions.Open(node, this);
		}
	}

	private void CtxReveal_Click(object sender, RoutedEventArgs e) {
		if (SummaryGrid.SelectedItem is FileTreeNode node) {
			FileNodeActions.RevealInExplorer(node, this);
		}
	}

	private void CtxCopyPath_Click(object sender, RoutedEventArgs e) {
		if (SummaryGrid.SelectedItem is FileTreeNode node) {
			FileNodeActions.CopyPath(node);
		}
	}

	private void CtxCopyName_Click(object sender, RoutedEventArgs e) {
		if (SummaryGrid.SelectedItem is FileTreeNode node) {
			FileNodeActions.CopyName(node);
		}
	}

	private void SummaryGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e) =>
		TreeGridInteractions.HandleRowDoubleClick(SummaryGrid, _flatView, this, e);
}
