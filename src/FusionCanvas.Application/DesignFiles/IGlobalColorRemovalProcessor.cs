namespace FusionCanvas.Application.DesignFiles;

public interface IGlobalColorRemovalProcessor
{
    Task ValidateAsync(
        Stream source,
        CancellationToken cancellationToken = default);

    Task<GlobalColorRemovalRasterPreview> PreviewAsync(
        Stream source,
        IReadOnlyList<GlobalColorRemovalParameters> stagedParameters,
        GlobalColorRemovalParameters parameters,
        CancellationToken cancellationToken = default);

    Task<byte[]> RenderDraftAsync(
        Stream source,
        IReadOnlyList<GlobalColorRemovalParameters> stagedParameters,
        CancellationToken cancellationToken = default);

    Task<GlobalColorRemovalRasterResult> ApplyAsync(
        Stream source,
        IReadOnlyList<GlobalColorRemovalParameters> parameters,
        CancellationToken cancellationToken = default);

    Task<GlobalColorRemovalColor?> SampleAsync(
        Stream source,
        int x,
        int y,
        IReadOnlyList<GlobalColorRemovalParameters> stagedParameters,
        CancellationToken cancellationToken = default);
}
