using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;
using SimpleFileEncodingViewer.Services;

namespace SimpleFileEncodingViewer;

public partial class MainWindow : Window
{
    private readonly TreeFlatView _flatView = new();
    private CancellationTokenSource? _cts;
    private Func<string> _statusText = () => Strings.StatusReady;
    private Func<string> _emptyText = () => Strings.EmptyNotLoaded;
    private int _lastFileCount;
    private bool _suppressLanguageComboEvent;

    public MainWindow()
    {
        InitializeComponent();
        FileGrid.ItemsSource = _flatView.Rows;
        InitLanguageCombo();
        Loc.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => Loc.LanguageChanged -= OnLanguageChanged;
        RefreshDynamicText();
    }

    private void InitLanguageCombo()
    {
        _suppressLanguageComboEvent = true;
        LanguageCombo.ItemsSource = Loc.SupportedLanguages;
        LanguageCombo.DisplayMemberPath = nameof(LanguageOption.NativeName);
        LanguageCombo.SelectedItem = Loc.CurrentOption;
        _suppressLanguageComboEvent = false;
    }

    private void OnLanguageChanged() => Dispatcher.Invoke(() =>
    {
        SyncLanguageComboSelection();
        RefreshDynamicText();
        if (_flatView.Root is { } root)
        {
            FileTreeNode.NotifyCultureChangedRecursive(root);
        }
    });

    private void SyncLanguageComboSelection()
    {
        if (Equals(LanguageCombo.SelectedItem, Loc.CurrentOption))
        {
            return;
        }

        _suppressLanguageComboEvent = true;
        LanguageCombo.SelectedItem = Loc.CurrentOption;
        _suppressLanguageComboEvent = false;
    }

    private void SetStatus(Func<string> text)
    {
        _statusText = text;
        StatusText.Text = text();
    }

    private void SetEmpty(Func<string> text)
    {
        _emptyText = text;
        EmptyHint.Text = text();
    }

    private void RefreshDynamicText()
    {
        StatusText.Text = _statusText();
        EmptyHint.Text = _emptyText();
    }

    private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressLanguageComboEvent)
        {
            return;
        }

        if (LanguageCombo.SelectedItem is LanguageOption option)
        {
            Loc.SetLanguage(option.Code);
        }
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = Strings.BrowseDialogTitle
        };

        if (dialog.ShowDialog(this) == true)
        {
            PathBox.Text = dialog.FolderName;
            _ = ScanAsync(dialog.FolderName);
        }
    }

    private void Scan_Click(object sender, RoutedEventArgs e)
    {
        var path = PathBox.Text.Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(path))
        {
            MessageBox.Show(this, Strings.MsgSelectFolder, Strings.MsgInfo,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!Directory.Exists(path))
        {
            MessageBox.Show(this, Strings.MsgDirMissing, Strings.MsgError,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _ = ScanAsync(path);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _cts?.Cancel();

    private void ExpandAll_Click(object sender, RoutedEventArgs e) => _flatView.ExpandAll();

    private void CollapseAll_Click(object sender, RoutedEventArgs e) => _flatView.CollapseAll();

    private void Summary_Click(object sender, RoutedEventArgs e)
    {
        if (_flatView.Root is null)
        {
            MessageBox.Show(this, Strings.MsgScanFirst, Strings.MsgInfo,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var window = new SummaryWindow(_flatView.Root)
        {
            Owner = this
        };
        window.Show();
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_flatView.Root is null)
        {
            MessageBox.Show(this, Strings.MsgScanFirst, Strings.MsgInfo,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = Strings.ExportDialogTitle,
            Filter = Strings.ExportFilter,
            FileName = Strings.ExportDefaultName,
            AddExtension = true,
            DefaultExt = ".xlsx"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            ExcelExportService.Export(dialog.FileName, _flatView.Root);
            MessageBox.Show(this, Loc.Format(Strings.ExportSuccess, dialog.FileName), Strings.MsgInfo,
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Strings.ExportFailed,
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Expander_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: FileTreeNode node })
        {
            _flatView.Toggle(node);
            e.Handled = true;
        }
    }

    private void FileGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (FindRowDataContext(e.OriginalSource as DependencyObject) is FileTreeNode node)
        {
            FileGrid.SelectedItem = node;
        }
    }

    private void FileRowContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        var node = FileGrid.SelectedItem as FileTreeNode;
        var hasPath = FileNodeActions.HasUsablePath(node);
        CtxOpen.IsEnabled = hasPath;
        CtxReveal.IsEnabled = hasPath;
        CtxCopyPath.IsEnabled = hasPath;
        CtxCopyName.IsEnabled = node is not null && !string.IsNullOrEmpty(node.Name);
    }

    private void CtxOpen_Click(object sender, RoutedEventArgs e)
    {
        if (FileGrid.SelectedItem is FileTreeNode node)
        {
            FileNodeActions.Open(node, this);
        }
    }

    private void CtxReveal_Click(object sender, RoutedEventArgs e)
    {
        if (FileGrid.SelectedItem is FileTreeNode node)
        {
            FileNodeActions.RevealInExplorer(node, this);
        }
    }

    private void CtxCopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (FileGrid.SelectedItem is FileTreeNode node)
        {
            FileNodeActions.CopyPath(node);
        }
    }

    private void CtxCopyName_Click(object sender, RoutedEventArgs e)
    {
        if (FileGrid.SelectedItem is FileTreeNode node)
        {
            FileNodeActions.CopyName(node);
        }
    }

    private void FileGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (FileGrid.SelectedItem is not FileTreeNode node)
        {
            return;
        }

        if (node.IsDirectory)
        {
            _flatView.Toggle(node);
            return;
        }

        FileNodeActions.Open(node, this);
    }

    private static FileTreeNode? FindRowDataContext(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is FrameworkElement { DataContext: FileTreeNode node })
            {
                return node;
            }

            source = System.Windows.Media.VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private async Task ScanAsync(string rootPath)
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        SetScanningUi(true);
        _flatView.SetRoot(null);
        EmptyHint.Visibility = Visibility.Collapsed;
        SetStatus(() => Strings.StatusScanning);
        _lastFileCount = 0;

        var progress = new Progress<(int scanned, string current)>(p =>
        {
            SetStatus(() => Loc.Format(Strings.StatusProgress, p.scanned, p.current));
        });

        try
        {
            var root = await DirectoryScanner.ScanAsync(rootPath, progress, token).ConfigureAwait(true);
            if (token.IsCancellationRequested)
            {
                SetStatus(() => Strings.StatusCancelled);
                SetEmpty(() => Strings.EmptyCancelled);
                EmptyHint.Visibility = Visibility.Visible;
                return;
            }

            if (root is null)
            {
                SetStatus(() => Strings.StatusDirMissing);
                SetEmpty(() => Strings.EmptyDirMissing);
                EmptyHint.Visibility = Visibility.Visible;
                return;
            }

            _flatView.SetRoot(root);
            _lastFileCount = CountFiles(root);
            if (_lastFileCount == 0)
            {
                SetStatus(() => Strings.StatusNoneFound);
                SetEmpty(() => Strings.EmptyNoneFound);
                EmptyHint.Visibility = Visibility.Visible;
            }
            else
            {
                var count = _lastFileCount;
                SetStatus(() => Loc.Format(Strings.StatusDone, count));
                EmptyHint.Visibility = Visibility.Collapsed;
            }
        }
        catch (OperationCanceledException)
        {
            SetStatus(() => Strings.StatusCancelled);
            SetEmpty(() => Strings.EmptyCancelled);
            EmptyHint.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            SetStatus(() => Strings.StatusFailed);
            MessageBox.Show(this, ex.Message, Strings.MsgScanFailed, MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetScanningUi(false);
        }
    }

    private void SetScanningUi(bool scanning)
    {
        ScanButton.IsEnabled = !scanning;
        CancelButton.IsEnabled = scanning;
        PathBox.IsEnabled = !scanning;
        ExportButton.IsEnabled = !scanning;
        SummaryButton.IsEnabled = !scanning;
        LanguageCombo.IsEnabled = !scanning;
    }

    private static int CountFiles(FileTreeNode node)
    {
        var count = node.IsDirectory ? 0 : 1;
        foreach (var child in node.Children)
        {
            count += CountFiles(child);
        }

        return count;
    }
}
