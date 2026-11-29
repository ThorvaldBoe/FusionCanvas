namespace FusionCanvas.App.Versioning;

internal static class BuildIdentity
{
#if FUSIONCANVAS_RELEASE_BUILD
    public const bool IsDevelopmentBuild = false;
#else
    public const bool IsDevelopmentBuild = true;
#endif
}
