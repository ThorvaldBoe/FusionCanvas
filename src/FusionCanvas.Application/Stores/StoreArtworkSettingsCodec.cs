using FusionCanvas.Application.AI;
using FusionCanvas.Application.Metadata;

namespace FusionCanvas.Application.Stores;

/// <summary>Reads and updates typed Store settings stored in the extensible Store metadata document.</summary>
public static class StoreArtworkSettingsCodec
{
    public const string DefaultArtworkContrastKey = "design.defaultArtworkContrast";

    public static ArtworkContrast GetDefaultArtworkContrast(string? metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson))
            return ArtworkContrast.DarkOnLight;

        var metadata = StringMetadataCodec.Parse(metadataJson);
        return metadata.TryGetValue(DefaultArtworkContrastKey, out var value)
            && Enum.TryParse<ArtworkContrast>(value, out var contrast)
            && Enum.IsDefined(contrast)
                ? contrast
                : ArtworkContrast.DarkOnLight;
    }

    public static string SetDefaultArtworkContrast(string? metadataJson, ArtworkContrast contrast)
    {
        var metadata = StringMetadataCodec.Parse(metadataJson);
        metadata[DefaultArtworkContrastKey] = (Enum.IsDefined(contrast) ? contrast : ArtworkContrast.DarkOnLight).ToString();
        return StringMetadataCodec.Serialize(metadata);
    }
}
