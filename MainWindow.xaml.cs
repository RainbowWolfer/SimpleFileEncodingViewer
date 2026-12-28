using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.Win32;
using SimpleFileEncodingViewer.Helpers;
using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;
using SimpleFileEncodingViewer.Services;

namespace SimpleFileEncodingViewer;

public partial class MainWindow : Window {
	private readonly TreeFlatView _flatView = new();
	private readonly string? _initialDirectory;
	private CancellationTokenSource? _cts;
	private SummaryWindow? _summaryWindow;
	private Func<string> _statusText = () => Strings.StatusReady;
	private Func<string> _emptyText = () => Strings.EmptyNotLoaded;
	private int _totalFileCount;
	private bool _suppressUiEvents;
	private bool _isScanning;
	private bool _isExporting;

	public MainWindow(string? initialDirectory = null) {
		InitializeComponent();
		WindowIconHelper.ApplyCrispIcon(this);
		ThemeManager.ApplyWindowTitleBarTheme(this);

		_initialDirectory = initialDirectory;
		FileGrid.ItemsSource = _flatView.Rows;

		RestoreSettings();
		InitLanguageCombo();
		InitThemeCombo();
		RebuildFilterOptions(null);

		Loc.LanguageChanged += OnLanguageChanged;
		Loaded += OnLoaded;
		Closing += OnClosing;
		Closed += OnClosed;

		RefreshDynamicText();
		UpdateActionButtons();
	}

	public void ApplyQuickFilter(SummaryFilterKind kind, string value) {
		if (_flatView.Root is null || string.IsNullOrWhiteSpace(value)) {
			return;
		}

		_suppressUiEvents = true;
		FilterBox.Text = "";

		if (kind == SummaryFilterKind.Encoding) {
			if (LineEndingFilterCombo.Items.Count > 0) {
				LineEndingFilterCombo.SelectedIndex = 0;
			}

			FilterOption? target = EncodingFilterCombo.Items.OfType<FilterOption>()
				.FirstOrDefault(o => string.Equals(o.Value, value, StringComparison.OrdinalIgnoreCase));
			if (target is not null) {
				EncodingFilterCombo.SelectedItem = target;
			}
		} else if (kind == SummaryFilterKind.LineEnding) {
			if (EncodingFilterCombo.Items.Count > 0) {
				EncodingFilterCombo.SelectedIndex = 0;
			}

			FilterOption? target = LineEndingFilterCombo.Items.OfType<FilterOption>()
				.FirstOrDefault(o => string.Equals(o.Value, value, StringComparison.OrdinalIgnoreCase));
			if (target is not null) {
				LineEndingFilterCombo.SelectedItem = target;
			}
		}

		_suppressUiEvents = false;
		ApplyFilters();

		if (WindowState == WindowState.Minimized) {
			WindowState = WindowState.Normal;
		}

		_ = Activate();
	}

	private void RestoreSettings() {
		AppSettings settings = AppSettingsService.Current;
		Width = Math.Clamp(settings.WindowWidth, MinWidth, SystemParameters.VirtualScreenWidth);
		Height = Math.Clamp(settings.WindowHeight, MinHeight, SystemParameters.VirtualScreenHeight);
		if (settings.IsMaximized) {
			WindowState = WindowState.Maximized;
		}

		_suppressUiEvents = true;
		IncludeIgnoredCheckBox.IsChecked = settings.IncludeIgnoredDirectories;
		if (string.IsNullOrWhiteSpace(_initialDirectory) && !string.IsNullOrWhiteSpace(settings.LastDirectory)) {
			PathBox.Text = settings.LastDirectory;
		}

		_suppressUiEvents = false;
	}

	private void PersistSettings() {
		AppSettings settings = AppSettingsService.Current;
		settings.Language = Loc.CurrentLanguage;
		settings.ThemeMode = ThemeManager.CurrentMode;
		settings.IncludeIgnoredDirectories = IncludeIgnoredCheckBox.IsChecked == true;
		settings.IsMaximized = WindowState == WindowState.Maximized;

		Rect bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
		if (bounds.Width >= MinWidth && bounds.Height >= MinHeight) {
			settings.WindowWidth = bounds.Width;
			settings.WindowHeight = bounds.Height;
		}

		string path = PathBox.Text.Trim().Trim('"');
		if (!string.IsNullOrWhiteSpace(path)) {
			settings.LastDirectory = path;
		}

		AppSettingsService.Save();
	}

	private void OnLoaded(object sender, RoutedEventArgs e) {
		if (!string.IsNullOrWhiteSpace(_initialDirectory) && Directory.Exists(_initialDirectory)) {
			PathBox.Text = _initialDirectory;
			_ = ScanAsync(_initialDirectory);
		}
	}

	private void OnClosing(object? sender, CancelEventArgs e) => PersistSettings();

	private void OnClosed(object? sender, EventArgs e) {
		Loc.LanguageChanged -= OnLanguageChanged;
		_cts?.Cancel();
		_cts?.Dispose();
		_cts = null;
	}

	private void InitLanguageCombo() {
		_suppressUiEvents = true;
		LanguageCombo.ItemsSource = Loc.SupportedLanguages;
		LanguageCombo.DisplayMemberPath = nameof(LanguageOption.NativeName);
		LanguageCombo.SelectedItem = Loc.CurrentOption;
		_suppressUiEvents = false;
	}

	private void InitThemeCombo() {
		_suppressUiEvents = true;
		ThemeOption[] options = [
			new(AppThemeMode.System, Strings.ThemeAuto),
			new(AppThemeMode.Light, Strings.ThemeLight),
			new(AppThemeMode.Dark, Strings.ThemeDark)
		];
		ThemeCombo.ItemsSource = options;
		ThemeCombo.DisplayMemberPath = nameof(ThemeOption.Label);
		ThemeCombo.SelectedItem = options.FirstOrDefault(o => o.Mode == ThemeManager.CurrentMode) ?? options[0];
		_suppressUiEvents = false;
	}

	private void OnLanguageChanged() {
		if (Dispatcher.CheckAccess()) {
			ApplyLanguageChanged();
		} else {
			_ = Dispatcher.BeginInvoke(ApplyLanguageChanged);
		}
	}

	private void ApplyLanguageChanged() {
		SyncLanguageComboSelection();
		InitThemeCombo();
		if (_flatView.Root is FileTreeNode root) {
			FileTreeNode.NotifyCultureChangedRecursive(root);
			RebuildFilterOptions(root, preserveSelection: true);
			ApplyFilters();
		} else {
			RebuildFilterOptions(null);
		}

		RefreshDynamicText();
	}

	private void SyncLanguageComboSelection() {
		if (Equals(LanguageCombo.SelectedItem, Loc.CurrentOption)) {
			return;
		}

		_suppressUiEvents = true;
		LanguageCombo.SelectedItem = Loc.CurrentOption;
		_suppressUiEvents = false;
	}

	private void SetStatus(Func<string> text) {
		_statusText = text;
		StatusText.Text = text();
	}

	private void SetEmpty(Func<string> text, bool showClearFilterButton = false) {
		_emptyText = text;
		EmptyHint.Text = text();
		EmptyClearFilterButton.Visibility = showClearFilterButton ? Visibility.Visible : Visibility.Collapsed;
	}

	private void RefreshDynamicText() {
		StatusText.Text = _statusText();
		EmptyHint.Text = _emptyText();
	}

	private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (_suppressUiEvents) {
			return;
		}

		if (LanguageCombo.SelectedItem is LanguageOption option) {
			Loc.SetLanguage(option.Code);
			AppSettingsService.Current.Language = option.Code;
			AppSettingsService.Save();
		}
	}

	private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (_suppressUiEvents) {
			return;
		}

		if (ThemeCombo.SelectedItem is ThemeOption option) {
			ThemeManager.Apply(option.Mode);
			AppSettingsService.Current.ThemeMode = option.Mode;
			AppSettingsService.Save();
		}
	}

	private void IncludeIgnoredCheckBox_Changed(object sender, RoutedEventArgs e) {
		if (_suppressUiEvents) {
			return;
		}

		AppSettingsService.Current.IncludeIgnoredDirectories = IncludeIgnoredCheckBox.IsChecked == true;
		AppSettingsService.Save();
	}

	private void Window_PreviewKeyDown(object sender, KeyEventArgs e) {
		if (e.Key == Key.F5 && !_isScanning && !_isExporting) {
			string path = PathBox.Text.Trim().Trim('"');
			if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path)) {
				e.Handled = true;
				_ = ScanAsync(path);
			}

			return;
		}

		if (e.Key == Key.Escape) {
			if (_isScanning) {
				e.Handled = true;
				_cts?.Cancel();
			} else if (_flatView.HasActiveFilter) {
				e.Handled = true;
				ResetFilters();
			}

			return;
		}

		if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control) {
			switch (e.Key) {
				case Key.F:
					e.Handled = true;
					_ = FilterBox.Focus();
					FilterBox.SelectAll();
					break;
				case Key.O when !_isScanning && !_isExporting:
					e.Handled = true;
					Browse_Click(sender, e);
					break;
				case Key.E when !_isScanning && !_isExporting && _flatView.Root is not null:
					e.Handled = true;
					Export_Click(sender, e);
					break;
				case Key.C when Keyboard.FocusedElement is not TextBoxBase && FileGrid.SelectedItem is FileTreeNode selectedNode:
					e.Handled = true;
					FileNodeActions.CopyPath(selectedNode);
					break;
			}
		}
	}

	private void Browse_Click(object sender, RoutedEventArgs e) {
		OpenFolderDialog dialog = new() {
			Title = Strings.BrowseDialogTitle
		};

		string current = PathBox.Text.Trim().Trim('"');
		if (!string.IsNullOrWhiteSpace(current) && Directory.Exists(current)) {
			dialog.InitialDirectory = current;
		}

		if (dialog.ShowDialog(this) == true) {
			PathBox.Text = dialog.FolderName;
			_ = ScanAsync(dialog.FolderName);
		}
	}

	private void Scan_Click(object sender, RoutedEventArgs e) => StartScanFromPathBox();

	private void PathBox_KeyDown(object sender, KeyEventArgs e) {
		if (e.Key == Key.Enter && !_isScanning && !_isExporting) {
			e.Handled = true;
			StartScanFromPathBox();
		}
	}

	private void StartScanFromPathBox() {
		string path = PathBox.Text.Trim().Trim('"');
		if (string.IsNullOrWhiteSpace(path)) {
			MessageBox.Show(this, Strings.MsgSelectFolder, Strings.MsgInfo,
				MessageBoxButton.OK, MessageBoxImage.Information);
			return;
		}

		if (!Directory.Exists(path)) {
			MessageBox.Show(this, Strings.MsgDirMissing, Strings.MsgError,
				MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}

		_ = ScanAsync(path);
	}

	private void Window_DragOver(object sender, DragEventArgs e) {
		if (_isScanning || _isExporting) {
			e.Effects = DragDropEffects.None;
			e.Handled = true;
			return;
		}

		e.Effects = TryGetDroppedDirectory(e.Data) is not null
			? DragDropEffects.Copy
			: DragDropEffects.None;
		e.Handled = true;
	}

	private void Window_Drop(object sender, DragEventArgs e) {
		if (_isScanning || _isExporting) {
			return;
		}

		string? directory = TryGetDroppedDirectory(e.Data);
		if (directory is null) {
			return;
		}

		e.Handled = true;
		PathBox.Text = directory;
		_ = ScanAsync(directory);
	}

	private static string? TryGetDroppedDirectory(IDataObject data) {
		if (!data.GetDataPresent(DataFormats.FileDrop)) {
			return null;
		}

		if (data.GetData(DataFormats.FileDrop) is not string[] items || items.Length == 0) {
			return null;
		}

		string first = items[0];
		if (Directory.Exists(first)) {
			return first;
		}

		return File.Exists(first) ? Path.GetDirectoryName(first) : null;
	}

	private void Cancel_Click(object sender, RoutedEventArgs e) => _cts?.Cancel();

	private void ExpandAll_Click(object sender, RoutedEventArgs e) => _flatView.ExpandAll();

	private void CollapseAll_Click(object sender, RoutedEventArgs e) => _flatView.CollapseAll();

	private void Filter_Changed(object sender, TextChangedEventArgs e) {
		if (!_suppressUiEvents) {
			ApplyFilters();
		}
	}

	private void FilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (!_suppressUiEvents) {
			ApplyFilters();
		}
	}

	private void ClearFilter_Click(object sender, RoutedEventArgs e) => ResetFilters();

	private void ResetFilters() {
		_suppressUiEvents = true;
		FilterBox.Text = "";
		if (EncodingFilterCombo.Items.Count > 0) {
			EncodingFilterCombo.SelectedIndex = 0;
		}

		if (LineEndingFilterCombo.Items.Count > 0) {
			LineEndingFilterCombo.SelectedIndex = 0;
		}

		_suppressUiEvents = false;
		ApplyFilters();
	}

	private void ApplyFilters() {
		string? encoding = (EncodingFilterCombo.SelectedItem as FilterOption)?.Value;
		string? lineEnding = (LineEndingFilterCombo.SelectedItem as FilterOption)?.Value;
		_flatView.SetFilter(FilterBox.Text, encoding, lineEnding);

		ClearFilterButton.Visibility = _flatView.HasActiveFilter ? Visibility.Visible : Visibility.Collapsed;

		if (_flatView.Root is null || _totalFileCount == 0) {
			return;
		}

		if (_flatView.HasActiveFilter) {
			int matched = _flatView.MatchedFileCount;
			int total = _totalFileCount;
			SetStatus(() => Loc.Format(Strings.StatusFiltered, matched, total));
			if (matched == 0) {
				SetEmpty(() => Strings.EmptyNoFilterMatch, showClearFilterButton: true);
				EmptyStatePanel.Visibility = Visibility.Visible;
			} else {
				EmptyClearFilterButton.Visibility = Visibility.Collapsed;
				EmptyStatePanel.Visibility = Visibility.Collapsed;
			}
		} else {
			int total = _totalFileCount;
			SetStatus(() => Loc.Format(Strings.StatusDone, total));
			EmptyClearFilterButton.Visibility = Visibility.Collapsed;
			EmptyStatePanel.Visibility = Visibility.Collapsed;
		}
	}

	private void RebuildFilterOptions(FileTreeNode? root, bool preserveSelection = false) {
		string? prevEncoding = preserveSelection ? (EncodingFilterCombo.SelectedItem as FilterOption)?.Value : null;
		string? prevLineEnding = preserveSelection ? (LineEndingFilterCombo.SelectedItem as FilterOption)?.Value : null;

		HashSet<string> encodings = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> lineEndings = new(StringComparer.OrdinalIgnoreCase);
		if (root is not null) {
			CollectDistinctValues(root, encodings, lineEndings);
		}

		List<FilterOption> encodingOptions = [new(null, Strings.FilterEncodingAll)];
		foreach (string enc in encodings.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase)) {
			encodingOptions.Add(new(enc, enc));
		}

		List<FilterOption> lineEndingOptions = [new(null, Strings.FilterLineEndingAll)];
		foreach (string le in lineEndings.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase)) {
			lineEndingOptions.Add(new(le, le));
		}

		_suppressUiEvents = true;
		EncodingFilterCombo.ItemsSource = encodingOptions;
		EncodingFilterCombo.DisplayMemberPath = nameof(FilterOption.Label);
		EncodingFilterCombo.SelectedItem = encodingOptions.FirstOrDefault(o => string.Equals(o.Value, prevEncoding, StringComparison.OrdinalIgnoreCase))
			?? encodingOptions[0];

		LineEndingFilterCombo.ItemsSource = lineEndingOptions;
		LineEndingFilterCombo.DisplayMemberPath = nameof(FilterOption.Label);
		LineEndingFilterCombo.SelectedItem = lineEndingOptions.FirstOrDefault(o => string.Equals(o.Value, prevLineEnding, StringComparison.OrdinalIgnoreCase))
			?? lineEndingOptions[0];
		_suppressUiEvents = false;
	}

	private static void CollectDistinctValues(FileTreeNode node, HashSet<string> encodings, HashSet<string> lineEndings) {
		if (!node.IsDirectory) {
			if (!string.IsNullOrWhiteSpace(node.EncodingDisplay)) {
				encodings.Add(node.EncodingDisplay);
			}

			if (!string.IsNullOrWhiteSpace(node.LineEndingDisplay)) {
				lineEndings.Add(node.LineEndingDisplay);
			}

			return;
		}

		foreach (FileTreeNode child in node.Children) {
			CollectDistinctValues(child, encodings, lineEndings);
		}
	}

	private void Summary_Click(object sender, RoutedEventArgs e) {
		if (_flatView.Root is null) {
			MessageBox.Show(this, Strings.MsgScanFirst, Strings.MsgInfo,
				MessageBoxButton.OK, MessageBoxImage.Information);
			return;
		}

		if (_summaryWindow is not null) {
			_summaryWindow.UpdateRoot(_flatView.Root);
			if (_summaryWindow.WindowState == WindowState.Minimized) {
				_summaryWindow.WindowState = WindowState.Normal;
			}

			_ = _summaryWindow.Activate();
			return;
		}

		SummaryWindow window = new(_flatView.Root, this) {
			Owner = this
		};
		window.Closed += (_, _) => _summaryWindow = null;
		_summaryWindow = window;
		window.Show();
	}

	private async void Export_Click(object sender, RoutedEventArgs e) {
		if (_isScanning || _isExporting) {
			return;
		}

		if (_flatView.Root is not FileTreeNode root) {
			MessageBox.Show(this, Strings.MsgScanFirst, Strings.MsgInfo,
				MessageBoxButton.OK, MessageBoxImage.Information);
			return;
		}

		SaveFileDialog dialog = new() {
			Title = Strings.ExportDialogTitle,
			Filter = Strings.ExportFilter,
			FileName = Strings.ExportDefaultName,
			AddExtension = true,
			DefaultExt = ".xlsx"
		};

		if (dialog.ShowDialog(this) != true) {
			return;
		}

		Func<string> previousStatus = _statusText;
		_isExporting = true;
		SetStatus(() => Strings.StatusExporting);
		UpdateActionButtons();
		try {
			await ExcelExportService.ExportAsync(dialog.FileName, root).ConfigureAwait(true);
			SetStatus(previousStatus);
			MessageBox.Show(this, Loc.Format(Strings.ExportSuccess, dialog.FileName), Strings.MsgInfo,
				MessageBoxButton.OK, MessageBoxImage.Information);
		} catch (Exception ex) {
			Debug.WriteLine(ex);
			SetStatus(previousStatus);
			MessageBox.Show(this, ex.Message, Strings.ExportFailed,
				MessageBoxButton.OK, MessageBoxImage.Error);
		} finally {
			_isExporting = false;
			UpdateActionButtons();
		}
	}

	private void Expander_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { DataContext: FileTreeNode node }) {
			_flatView.Toggle(node);
			e.Handled = true;
		}
	}

	private void FileGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e) =>
		TreeGridInteractions.SelectRowOnRightClick(FileGrid, e);

	private void FileRowContextMenu_Opened(object sender, RoutedEventArgs e) =>
		TreeGridInteractions.UpdateContextMenuState(FileGrid, CtxOpen, CtxReveal, CtxCopyPath, CtxCopyName);

	private void CtxOpen_Click(object sender, RoutedEventArgs e) {
		if (FileGrid.SelectedItem is FileTreeNode node) {
			FileNodeActions.Open(node, this);
		}
	}

	private void CtxReveal_Click(object sender, RoutedEventArgs e) {
		if (FileGrid.SelectedItem is FileTreeNode node) {
			FileNodeActions.RevealInExplorer(node, this);
		}
	}

	private void CtxCopyPath_Click(object sender, RoutedEventArgs e) {
		if (FileGrid.SelectedItem is FileTreeNode node) {
			FileNodeActions.CopyPath(node);
		}
	}

	private void CtxCopyName_Click(object sender, RoutedEventArgs e) {
		if (FileGrid.SelectedItem is FileTreeNode node) {
			FileNodeActions.CopyName(node);
		}
	}

	private void FileGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e) =>
		TreeGridInteractions.HandleRowDoubleClick(FileGrid, _flatView, this, e);

	private async Task ScanAsync(string rootPath) {
		_cts?.Cancel();
		_cts?.Dispose();
		_cts = new CancellationTokenSource();
		CancellationToken token = _cts.Token;

		bool includeIgnored = IncludeIgnoredCheckBox.IsChecked == true;
		AppSettingsService.Current.LastDirectory = rootPath;
		AppSettingsService.Save();

		_isScanning = true;
		_totalFileCount = 0;
		_flatView.ClearFilter();
		_flatView.SetRoot(null);
		RebuildFilterOptions(null);
		ClearFilterButton.Visibility = Visibility.Collapsed;
		EmptyClearFilterButton.Visibility = Visibility.Collapsed;
		_suppressUiEvents = true;
		FilterBox.Text = "";
		_suppressUiEvents = false;
		UpdateActionButtons();

		EmptyStatePanel.Visibility = Visibility.Collapsed;
		SetStatus(() => Strings.StatusScanning);

		Progress<(int scanned, string current)> progress = new(p => {
			if (!token.IsCancellationRequested) {
				SetStatus(() => Loc.Format(Strings.StatusProgress, p.scanned, p.current));
			}
		});

		try {
			FileTreeNode? root = await DirectoryScanner.ScanAsync(rootPath, progress, token, includeIgnored).ConfigureAwait(true);
			if (token.IsCancellationRequested) {
				SetStatus(() => Strings.StatusCancelled);
				SetEmpty(() => Strings.EmptyCancelled);
				EmptyStatePanel.Visibility = Visibility.Visible;
				return;
			}

			if (root is null) {
				SetStatus(() => Strings.StatusDirMissing);
				SetEmpty(() => Strings.EmptyDirMissing);
				EmptyStatePanel.Visibility = Visibility.Visible;
				return;
			}

			_flatView.SetRoot(root);
			_totalFileCount = root.CountFiles();
			RebuildFilterOptions(root);

			if (_summaryWindow is not null) {
				_summaryWindow.UpdateRoot(root);
			}

			if (_totalFileCount == 0) {
				SetStatus(() => Strings.StatusNoneFound);
				SetEmpty(() => Strings.EmptyNoneFound);
				EmptyStatePanel.Visibility = Visibility.Visible;
			} else {
				int count = _totalFileCount;
				SetStatus(() => Loc.Format(Strings.StatusDone, count));
				EmptyStatePanel.Visibility = Visibility.Collapsed;
			}
		} catch (OperationCanceledException) {
			SetStatus(() => Strings.StatusCancelled);
			SetEmpty(() => Strings.EmptyCancelled);
			EmptyStatePanel.Visibility = Visibility.Visible;
		} catch (Exception ex) {
			Debug.WriteLine(ex);
			SetStatus(() => Strings.StatusFailed);
			MessageBox.Show(this, ex.Message, Strings.MsgScanFailed, MessageBoxButton.OK, MessageBoxImage.Error);
		} finally {
			_isScanning = false;
			UpdateActionButtons();
		}
	}

	private void UpdateActionButtons() {
		bool busy = _isScanning || _isExporting;
		bool hasResult = _flatView.Root is not null && _totalFileCount > 0;

		BrowseButton.IsEnabled = !busy;
		ScanButton.Visibility = _isScanning ? Visibility.Collapsed : Visibility.Visible;
		ScanButton.IsEnabled = !busy;
		CancelButton.Visibility = _isScanning ? Visibility.Visible : Visibility.Collapsed;
		CancelButton.IsEnabled = _isScanning;

		PathBox.IsEnabled = !busy;
		ThemeCombo.IsEnabled = !busy;
		LanguageCombo.IsEnabled = !busy;
		IncludeIgnoredCheckBox.IsEnabled = !busy;

		FilterBox.IsEnabled = !busy && hasResult;
		EncodingFilterCombo.IsEnabled = !busy && hasResult;
		LineEndingFilterCombo.IsEnabled = !busy && hasResult;
		ExpandAllButton.IsEnabled = !busy && hasResult;
		CollapseAllButton.IsEnabled = !busy && hasResult;
		SummaryButton.IsEnabled = !busy && hasResult;
		ExportButton.IsEnabled = !busy && hasResult;
	}

	private sealed record ThemeOption(AppThemeMode Mode, string Label) {
		public override string ToString() => Label;
	}

	private sealed record FilterOption(string? Value, string Label) {
		public override string ToString() => Label;
	}
}
