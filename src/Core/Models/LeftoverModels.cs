using System;
using System.ComponentModel;

namespace WinCarePro.Models;

public enum LeftoverType
{
    File,
    Directory,
    RegistryKey,
    RegistryValue
}

public class LeftoverItem : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public string Path { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public LeftoverType Type { get; set; }
    public long SizeBytes { get; set; }
    public string SizeFormatted
    {
        get
        {
            if (Type == LeftoverType.RegistryKey || Type == LeftoverType.RegistryValue) return "N/A";
            return WinCarePro.Core.Helpers.FormatHelper.FormatBytes(SizeBytes);
        }
    }

    private bool _isSelected = true;
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
            }
        }
    }

    public string IconGlyph => Type switch
    {
        LeftoverType.Directory => "\uE8B7", // Folder icon
        LeftoverType.File => "\uE7C3",      // File icon
        _ => "\uE945"                       // Registry Key icon
    };

    public string IconBackgroundHex => Type switch
    {
        LeftoverType.Directory => "#19F59E0B",
        LeftoverType.File => "#193B82F6",
        _ => "#198B5CF6"
    };

    public string IconForegroundHex => Type switch
    {
        LeftoverType.Directory => "#FFF59E0B",
        LeftoverType.File => "#FF3B82F6",
        _ => "#FF8B5CF6"
    };
}
