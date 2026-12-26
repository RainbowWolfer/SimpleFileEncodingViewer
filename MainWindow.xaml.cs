using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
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
	private Func<string> _statusText = () => Strings.StatusReady;
	private Func<string> _emptyText = () => Strings.EmptyNotLoaded;
	private bool _suppressLanguageComboEvent;
	private bool _isScanning;
	private bool _isExporting;

	public MainWindow(string? initialDirectory = null) {
		InitializeComponent();
		WindowIconHelper.ApplyCrispIcon(this);

		_initialDirectory = initialDirectory;
		FileGrid.ItemsSource = _flatView.Rows;
		InitLanguageCombo();
		Loc.LanguageChanged += OnLanguageChanged;
		Loaded += OnLoaded;
		Closed += OnClosed;

		RefreshDynamicText();
		UpdateActionButtons();
	}

	private void OnLoaded(object sender, RoutedEventArgs e) {
		if (!string.IsNullOrWhiteSpace(_initialDirectory) && Directory.Exists(_initialDirectory)) {
			PathBox.Text = _initialDirectory;
			_ = ScanAsync(_initialDirectory);
		}
	}

	private void OnClosed(object? sender, EventArgs e) {
		Loc.LanguageChanged -= OnLanguageChanged;
		_cts?.Cancel();
		_cts?.Dispose();
		_cts = null;
	}

	private void InitLanguageCombo() {
		_suppressLanguageComboEvent = true;
		LanguageCombo.ItemsSource = Loc.SupportedLanguages;
		LanguageCombo.DisplayMemberPath = nameof(LanguageOption.NativeName);
		LanguageCombo.SelectedItem = Loc.CurrentOption;
		_suppressLanguageComboEvent = false;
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
		RefreshDynamicText();
		if (_flatView.Root is FileTreeNode root) {
			FileTreeNode.NotifyCultureChangedRecursive(root);
		}
	}

	private void SyncLanguageComboSelection() {
		if (Equals(LanguageCombo.SelectedItem, Loc.CurrentOption)) {
			return;
		}

		_suppressLanguageComboEvent = true;
		LanguageCombo.SelectedItem = Loc.CurrentOption;
		_suppressLanguageComboEvent = false;
	}

	private void SetStatus(Func<string> text) {
		_statusText = text;
		StatusText.Text = text();
	}

	private void SetEmpty(Func<string> text) {
		_emptyText = text;
		EmptyHint.Text = text();
	}

	private void RefreshDynamicText() {
		StatusText.Text = _statusText();
		EmptyHint.Text = _emptyText();
	}

	private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (_suppressLanguageComboEvent) {
			return;
		}

		if (LanguageCombo.SelectedItem is LanguageOption option) {
			Loc.SetLanguage(option.Code);
		}
	}

	private void Browse_Click(object sender, RoutedEventArgs e) {
		OpenFolderDialog dialog = new() {
			Title = Strings.BrowseDialogTitle
		};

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

	private void Summary_Click(object sender, RoutedEventArgs e) {
		if (_flatView.Root is null) {
			MessageBox.Show(this, Strings.MsgScanFirst, Strings.MsgInfo,
				MessageBoxButton.OK, MessageBoxImage.Information);
			return;
		}

		SummaryWindow window = new(_flatView.Root) {
			Owner = this
		};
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

		_isExporting = true;
		UpdateActionButtons();
		try {
			await ExcelExportService.ExportAsync(dialog.FileName, root).ConfigureAwait(true);
			MessageBox.Show(this, Loc.Format(Strings.ExportSuccess, dialog.FileName), Strings.MsgInfo,
				MessageBoxButton.OK, MessageBoxImage.Information);
		} catch (Exception ex) {
			Debug.WriteLine(ex);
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

		_isScanning = true;
		_flatView.SetRoot(null);
		UpdateActionButtons();
		EmptyHint.Visibility = Visibility.Collapsed;
		SetStatus(() => Strings.StatusScanning);

		Progress<(int scanned, string current)> progress = new(p => {
			if (!token.IsCancellationRequested) {
				SetStatus(() => Loc.Format(Strings.StatusProgress, p.scanned, p.current));
			}
		});

		try {
			FileTreeNode? root = await DirectoryScanner.ScanAsync(rootPath, progress, token).ConfigureAwait(true);
			if (token.IsCancellationRequested) {
				SetStatus(() => Strings.StatusCancelled);
				SetEmpty(() => Strings.EmptyCancelled);
				EmptyHint.Visibility = Visibility.Visible;
				return;
			}

			if (root is null) {
				SetStatus(() => Strings.StatusDirMissing);
				SetEmpty(() => Strings.EmptyDirMissing);
				EmptyHint.Visibility = Visibility.Visible;
				return;
			}

			_flatView.SetRoot(root);
			int fileCount = root.CountFiles();
			if (fileCount == 0) {
				SetStatus(() => Strings.StatusNoneFound);
				SetEmpty(() => Strings.EmptyNoneFound);
				EmptyHint.Visibility = Visibility.Visible;
			} else {
				SetStatus(() => Loc.Format(Strings.StatusDone, fileCount));
				EmptyHint.Visibility = Visibility.Collapsed;
			}
		} catch (OperationCanceledException) {
			SetStatus(() => Strings.StatusCancelled);
			SetEmpty(() => Strings.EmptyCancelled);
			EmptyHint.Visibility = Visibility.Visible;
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
		bool hasResult = _flatView.Root is not null;

		BrowseButton.IsEnabled = !busy;
		ScanButton.IsEnabled = !busy;
		CancelButton.IsEnabled = _isScanning;
		PathBox.IsEnabled = !busy;
		LanguageCombo.IsEnabled = !busy;

		ExpandAllButton.IsEnabled = !busy && hasResult;
		CollapseAllButton.IsEnabled = !busy && hasResult;
		SummaryButton.IsEnabled = !busy && hasResult;
		ExportButton.IsEnabled = !busy && hasResult;
	}
}
