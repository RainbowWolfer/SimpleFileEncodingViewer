using System.IO;
using System.Windows;
using Microsoft.Win32;
using SimpleFileEncodingViewer.Models;
using SimpleFileEncodingViewer.Services;

namespace SimpleFileEncodingViewer;

public partial class MainWindow : Window
{
    private CancellationTokenSource? _cts;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "选择要扫描的目录"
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
            MessageBox.Show(this, "请先选择或输入一个目录路径。", "提示",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!Directory.Exists(path))
        {
            MessageBox.Show(this, "目录不存在。", "错误",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _ = ScanAsync(path);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        _cts?.Cancel();
    }

    private async Task ScanAsync(string rootPath)
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        SetScanningUi(true);
        FileTree.ItemsSource = null;
        EmptyHint.Visibility = Visibility.Collapsed;
        StatusText.Text = "正在扫描…";

        var progress = new Progress<(int scanned, string current)>(p =>
        {
            StatusText.Text = $"已检测 {p.scanned} 个文本文件 — {p.current}";
        });

        try
        {
            var root = await DirectoryScanner.ScanAsync(rootPath, progress, token).ConfigureAwait(true);
            if (token.IsCancellationRequested)
            {
                StatusText.Text = "已取消扫描。";
                EmptyHint.Text = "扫描已取消";
                EmptyHint.Visibility = Visibility.Visible;
                return;
            }

            if (root is null)
            {
                StatusText.Text = "目录不存在。";
                EmptyHint.Text = "目录不存在";
                EmptyHint.Visibility = Visibility.Visible;
                return;
            }

            FileTree.ItemsSource = new[] { root };
            var fileCount = CountFiles(root);
            StatusText.Text = fileCount == 0
                ? "未找到代码/文本文件（已跳过 bin、obj、node_modules、.git 等）。"
                : $"完成：共 {fileCount} 个文本文件。鼠标悬停可查看检测说明。";
            EmptyHint.Visibility = fileCount == 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyHint.Text = "未找到代码/文本文件";
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "已取消扫描。";
            EmptyHint.Text = "扫描已取消";
            EmptyHint.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            StatusText.Text = "扫描失败。";
            MessageBox.Show(this, ex.Message, "扫描失败", MessageBoxButton.OK, MessageBoxImage.Error);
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
