namespace FusionCanvas.App.StageTools;

public sealed class ArtworkPixelPointEventArgs(int x, int y) : EventArgs
{
    public int X { get; } = x;
    public int Y { get; } = y;
}
