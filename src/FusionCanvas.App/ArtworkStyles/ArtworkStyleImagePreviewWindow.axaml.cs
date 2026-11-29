using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;

namespace FusionCanvas.App.ArtworkStyles;

public partial class ArtworkStyleImagePreviewWindow : Window
{
    public ArtworkStyleImagePreviewWindow() => InitializeComponent();

    public ArtworkStyleImagePreviewWindow(Bitmap image) : this()
    {
        DataContext = new ArtworkStyleImagePreviewViewModel(image);
        Closed += (_, _) => image.Dispose();
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}

public sealed record ArtworkStyleImagePreviewViewModel(Bitmap Image);
