using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using SimpleFileEncodingViewer.Models;
using SimpleFileEncodingViewer.Services;

namespace SimpleFileEncodingViewer;

public partial class SummaryWindow : Window
{
    private readonly TreeFlatView _flatView = new();

    public SummaryWindow(FileTreeNode scanRoot)
    {
        InitializeComponent();

        var summaryRoot = EncodingSummaryBuilder.Build(scanRoot);
        _flatView.SetRoot(summaryRoot);
        SummaryGrid.ItemsSource = _flatView.Rows;

        var groupCount = summaryRoot.Children.Count;
        var fileCount = summaryRoot.Children.Sum(g => g.Children.Count);
        HeaderText.Text = $"按编码汇总 — {groupCount} 种编码，共 {fileCount} 个文件";
        Title = $"编码统计 — {fileCount} 个文件";
    }

    private void ExpandAll_Click(object sender, RoutedEventArgs e) => _flatView.ExpandAll();

    private void CollapseAll_Click(object sender, RoutedEventArgs e) => _flatView.CollapseAll();

    private void Expander_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: FileTreeNode node })
        {
            _flatView.Toggle(node);
            e.Handled = true;
        }
    }

    private void SummaryGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SummaryGrid.SelectedItem is not FileTreeNode node)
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
            MessageBox.Show(this, ex.Message, "打开文件失败", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
