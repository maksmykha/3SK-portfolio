using System.ComponentModel;

namespace _3SK.UI;

public sealed class FolderPath : INotifyPropertyChanged
{
    private static readonly FolderPath instance = new();
    private string _currentPath = string.Empty;

    private FolderPath()
    {
    }

    public static FolderPath Instance => instance;

    public string CurrentPath
    {
        get => _currentPath;
        set
        {
            if (_currentPath == value)
                return;

            _currentPath = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentPath)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
