using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;
using SimpleFileEncodingViewer.Services;

namespace SimpleFileEncodingViewer;

public partial class SummaryWindow : Window
{
    private readonly TreeFlatView _flatView = new();
    private readonly FileTreeNode _scanRoot;
    private int _encodingGroupCount;
    private int _lineEndingGroupCount;
    private int _fileCount;

    public SummaryWindow(FileTreeNode scanRoot)
    {
        InitializeComponent();
        _scanRoot = scanRoot;
        RebuildTree();
        Loc.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => Loc.LanguageChanged -= OnLanguageChanged;
        ApplyLanguage();
    }

    private void OnLanguageChanged() => Dispatcher.Invoke(() =>
    {
        RebuildTree();
        ApplyLanguage();
    });

    private void RebuildTree()
    {
        var summaryRoot = EncodingSummaryBuilder.Build(_scanRoot);
        var encodingSection = summaryRoot.Children.ElementAtOrDefault(0);
        var lineEndingSection = summaryRoot.Children.ElementAtOrDefault(1);

        _encodingGroupCount = encodingSection?.Children.Count ?? 0;
        _lineEndingGroupCount = lineEndingSection?.Children.Count ?? 0;
        _fileCount = encodingSection?.Children.Sum(g => g.Children.Count) ?? 0;

        _flatView.SetRoot(summaryRoot);
        SummaryGrid.ItemsSource = _flatView.Rows;
    }

    private void ApplyLanguage()
    {
        Title = Loc.Tf("SummaryTitleWithCount", _fileCount);
        HeaderText.Text = Loc.Tf("SummaryHeader", _encodingGroupCount, _lineEndingGroupCount, _fileCount);
        StatusText.Text = Loc.T("SummaryStatus");
        ExpandAllButton.Content = Loc.T("ExpandAll");
        CollapseAllButton.Content = Loc.T("CollapseAll");
        ColEncodingOrFile.Header = Loc.T("ColEncodingOrFile");
        ColCount.Header = Loc.T("ColCount");
        ColPath.Header = Loc.T("ColPath");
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
            MessageBox.Show(this, ex.Message, Loc.T("MsgOpenFailed"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
