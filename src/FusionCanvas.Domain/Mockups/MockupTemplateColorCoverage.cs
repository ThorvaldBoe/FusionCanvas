namespace FusionCanvas.Domain.Mockups;

public sealed record MockupTemplateColorCoverage(
    Guid? ColorOptionValueId,
    string ColorValue,
    MockupTemplateColorCoverageStatus Status,
    IReadOnlyList<Guid> VariantIds,
    IReadOnlyList<string> VariantNames,
    IReadOnlyList<Guid> SourceImageIds,
    string Explanation);
