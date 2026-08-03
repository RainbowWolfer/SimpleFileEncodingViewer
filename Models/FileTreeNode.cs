using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using SimpleFileEncodingViewer.Localization;

namespace SimpleFileEncodingViewer.Models;

public sealed class FileTreeNode : INotifyPropertyChanged
{
    private LocText _encodingDisplay = LocText.Empty;
    private LocText _lineEndingDisplay = LocText.Empty;
    private string _confidenceDisplay = "";
    private LocText _detail = LocText.Empty;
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
        get => _encodingDisplay.Resolve();
        set => SetLocText(ref _encodingDisplay, value, nameof(EncodingDisplay));
    }

    public LocText EncodingDisplayText
    {
        get => _encodingDisplay;
        set => SetLocText(ref _encodingDisplay, value, nameof(EncodingDisplay));
    }

    public string LineEndingDisplay
    {
        get => _lineEndingDisplay.Resolve();
        set => SetLocText(ref _lineEndingDisplay, value, nameof(LineEndingDisplay));
    }

    public LocText LineEndingDisplayText
    {
        get => _lineEndingDisplay;
        set => SetLocText(ref _lineEndingDisplay, value, nameof(LineEndingDisplay));
    }

    public string ConfidenceDisplay
    {
        get => _confidenceDisplay;
        set => SetField(ref _confidenceDisplay, value);
    }

    public string Detail
    {
        get => _detail.Resolve();
        set => SetLocText(ref _detail, value, nameof(Detail));
    }

    public LocText DetailText
    {
        get => _detail;
        set => SetLocText(ref _detail, value, nameof(Detail));
    }

    public ObservableCollection<FileTreeNode> Children { get; } = [];

    public event PropertyChangedEventHandler? PropertyChanged;

    public void NotifyChildrenChanged()
    {
        OnPropertyChanged(nameof(HasChildren));
        OnPropertyChanged(nameof(ExpanderGlyph));
    }

    /// <summary>
    /// Re-raises display properties so bindings pick up the new UI culture.
    /// </summary>
    public void NotifyCultureChanged()
    {
        OnPropertyChanged(nameof(EncodingDisplay));
        OnPropertyChanged(nameof(LineEndingDisplay));
        OnPropertyChanged(nameof(Detail));
    }

    public static void NotifyCultureChangedRecursive(FileTreeNode node)
    {
        node.NotifyCultureChanged();
        foreach (var child in node.Children)
        {
            NotifyCultureChangedRecursive(child);
        }
    }

    private void SetLocText(ref LocText field, LocText value, string propertyName)
    {
        field = value;
        OnPropertyChanged(propertyName);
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
