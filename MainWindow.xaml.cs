using System.Diagnostics;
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
    private string _statusKey = "StatusReady";
    private object[] _statusArgs = [];
    private string _emptyKey = "EmptyNotLoaded";
    private int _lastFileCount;

    public MainWindow()
    {
        InitializeComponent();
        FileGrid.ItemsSource = _flatView.Rows;
        Loc.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => Loc.LanguageChanged -= OnLanguageChanged;
        ApplyLanguage();
    }

    private void OnLanguageChanged() => Dispatcher.Invoke(ApplyLanguage);

    private void ApplyLanguage()
    {
        Title = Loc.T("AppTitle");
        BrowseButton.Content = Loc.T("Browse");
        ScanButton.Content = Loc.T("Scan");
        CancelButton.Content = Loc.T("Cancel");
        ExpandAllButton.Content = Loc.T("ExpandAll");
        CollapseAllButton.Content = Loc.T("CollapseAll");
        SummaryButton.Content = Loc.T("Summary");
        ExportButton.Content = Loc.T("Export");
        LanguageButton.Content = Loc.CurrentLanguage == Loc.Chinese ? "EN" : "中文";
        PathBox.ToolTip = Loc.T("PathTooltip");
        ColName.Header = Loc.T("ColName");
        ColEncoding.Header = Loc.T("ColEncoding");
        ColLineEnding.Header = Loc.T("ColLineEnding");
        ColConfidence.Header = Loc.T("ColConfidence");
        ColDetail.Header = Loc.T("ColDetail");
        RefreshStatusText();
        EmptyHint.Text = Loc.T(_emptyKey);
    }

    private void SetStatus(string key, params object[] args)
    {
        _statusKey = key;
        _statusArgs = args;
        RefreshStatusText();
    }

    private void RefreshStatusText() =>
        StatusText.Text = _statusArgs.Length == 0 ? Loc.T(_statusKey) : Loc.Tf(_statusKey, _statusArgs);

    private void SetEmpty(string key)
    {
        _emptyKey = key;
        EmptyHint.Text = Loc.T(key);
    }

    private void Language_Click(object sender, RoutedEventArgs e) => Loc.ToggleLanguage();

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = Loc.T("BrowseDialogTitle")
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
            MessageBox.Show(this, Loc.T("MsgSelectFolder"), Loc.T("MsgInfo"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!Directory.Exists(path))
        {
            MessageBox.Show(this, Loc.T("MsgDirMissing"), Loc.T("MsgError"),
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
            MessageBox.Show(this, Loc.T("MsgScanFirst"), Loc.T("MsgInfo"),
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
            MessageBox.Show(this, Loc.T("MsgScanFirst"), Loc.T("MsgInfo"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = Loc.T("ExportDialogTitle"),
            Filter = Loc.T("ExportFilter"),
            FileName = Loc.T("ExportDefaultName"),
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
            MessageBox.Show(this, Loc.Tf("ExportSuccess", dialog.FileName), Loc.T("MsgInfo"),
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Loc.T("ExportFailed"),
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

        try
        {
            if (File.Exists(node.FullPath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = node.FullPath,
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Loc.T("MsgOpenFailed"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task ScanAsync(string rootPath)
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        SetScanningUi(true);
        _flatView.SetRoot(null);
        EmptyHint.Visibility = Visibility.Collapsed;
        SetStatus("StatusScanning");
        _lastFileCount = 0;

        var progress = new Progress<(int scanned, string current)>(p =>
        {
            SetStatus("StatusProgress", p.scanned, p.current);
        });

        try
        {
            var root = await DirectoryScanner.ScanAsync(rootPath, progress, token).ConfigureAwait(true);
            if (token.IsCancellationRequested)
            {
                SetStatus("StatusCancelled");
                SetEmpty("EmptyCancelled");
                EmptyHint.Visibility = Visibility.Visible;
                return;
            }

            if (root is null)
            {
                SetStatus("StatusDirMissing");
                SetEmpty("EmptyDirMissing");
                EmptyHint.Visibility = Visibility.Visible;
                return;
            }

            _flatView.SetRoot(root);
            _lastFileCount = CountFiles(root);
            if (_lastFileCount == 0)
            {
                SetStatus("StatusNoneFound");
                SetEmpty("EmptyNoneFound");
                EmptyHint.Visibility = Visibility.Visible;
            }
            else
            {
                SetStatus("StatusDone", _lastFileCount);
                EmptyHint.Visibility = Visibility.Collapsed;
            }
        }
        catch (OperationCanceledException)
        {
            SetStatus("StatusCancelled");
            SetEmpty("EmptyCancelled");
            EmptyHint.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            SetStatus("StatusFailed");
            MessageBox.Show(this, ex.Message, Loc.T("MsgScanFailed"), MessageBoxButton.OK, MessageBoxImage.Error);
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
        LanguageButton.IsEnabled = !scanning;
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
