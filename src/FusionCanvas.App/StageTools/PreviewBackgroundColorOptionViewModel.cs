using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using FusionCanvas.Application.DesignFiles;

namespace FusionCanvas.App.StageTools;

public sealed class PreviewBackgroundColorOptionViewModel(DesignPreviewColorOption option) : INotifyPropertyChanged
{
    public PreviewBackgroundColorOptionViewModel(string name, string hex)
        : this(new DesignPreviewColorOption(Guid.Empty, name, hex, 0))
    {
    }

    private bool _isSelected;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid OptionValueId => option.OptionValueId;
    public string Name => option.Name;
    public string? Hex => option.ApproximateHex;
    public bool IsAvailable
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Hex)) return false;
            try { _ = Color.Parse(Hex); return true; }
            catch (FormatException) { return false; }
        }
    }
    public string ToolTip => IsAvailable ? Name : $"{Name} — display RGB unavailable";
    public IBrush SwatchBrush
    {
        get
        {
            try { return new SolidColorBrush(Color.Parse(Hex ?? "#808080")); }
            catch (FormatException) { return new SolidColorBrush(Color.Parse("#808080")); }
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        private set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public void SetSelected(bool selected) => IsSelected = selected;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
