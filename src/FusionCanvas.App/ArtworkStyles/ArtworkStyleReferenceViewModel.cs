using Avalonia.Media.Imaging;

namespace FusionCanvas.App.ArtworkStyles;

public sealed class ArtworkStyleReferenceViewModel : IDisposable
{
    public ArtworkStyleReferenceViewModel(string name, string? imagePath)
    {
        Name = name;
        ImagePath = imagePath;
        Thumbnail = TryCreateThumbnail(imagePath);
    }

    public string Name { get; }
    public string? ImagePath { get; }
    public Bitmap? Thumbnail { get; }
    public bool CanPreview => Thumbnail is not null && ImagePath is not null;
    public string AvailabilityLabel => CanPreview ? Name : $"{Name} — preview unavailable";
    public string PreviewAutomationName => $"Preview reference image: {Name}";

    public void Dispose() => Thumbnail?.Dispose();

    private static Bitmap? TryCreateThumbnail(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath)) return null;
        try
        {
            using var stream = File.OpenRead(imagePath);
            return Bitmap.DecodeToWidth(stream, 96, BitmapInterpolationMode.HighQuality);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
