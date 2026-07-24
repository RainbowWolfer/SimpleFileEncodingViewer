using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SimpleFileEncodingViewer.Models;

public sealed class FileTreeNode : INotifyPropertyChanged
{
    private string _encodingDisplay = "";
    private string _confidenceDisplay = "";
    private string _detail = "";

    public string Name { get; init; } = "";
    public string FullPath { get; init; } = "";
    public bool IsDirectory { get; init; }

    public string EncodingDisplay
    {
        get => _encodingDisplay;
        set => SetField(ref _encodingDisplay, value);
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

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
