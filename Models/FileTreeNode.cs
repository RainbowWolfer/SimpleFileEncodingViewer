using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace SimpleFileEncodingViewer.Models;

public sealed class FileTreeNode : INotifyPropertyChanged
{
    private string _encodingDisplay = "";
    private string _lineEndingDisplay = "";
    private string _confidenceDisplay = "";
    private string _detail = "";
    private bool _isExpanded = true;
    private int _depth;

    public string Name { get; init; } = "";
    public string FullPath { get; init; } = "";
    public bool IsDirectory { get; init; }
    public FileTreeNode? Parent { get; set; }

    public int Depth
    {
        get => _depth;
        set
        {
            if (SetField(ref _depth, value))
            {
                OnPropertyChanged(nameof(IndentMargin));
            }
        }
    }

    public Thickness IndentMargin => new(Depth * 16, 0, 0, 0);

    public bool HasChildren => Children.Count > 0;

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (SetField(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ExpanderGlyph));
            }
        }
    }

    public string ExpanderGlyph =>
        !HasChildren ? "  " :
        IsExpanded ? "▼" : "▶";

    public string EncodingDisplay
    {
        get => _encodingDisplay;
        set => SetField(ref _encodingDisplay, value);
    }

    public string LineEndingDisplay
    {
        get => _lineEndingDisplay;
        set => SetField(ref _lineEndingDisplay, value);
    }

    public string ConfidenceDisplay
    {
        get => _confidenceDisplay;
        set => SetField(ref _confidenceDisplay, value);
    }

    public string Detail
    {
        get => _detail;
        set => SetField(ref _detail, value);
    }

    public ObservableCollection<FileTreeNode> Children { get; } = [];

    public event PropertyChangedEventHandler? PropertyChanged;

    public void NotifyChildrenChanged()
    {
        OnPropertyChanged(nameof(HasChildren));
        OnPropertyChanged(nameof(ExpanderGlyph));
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
