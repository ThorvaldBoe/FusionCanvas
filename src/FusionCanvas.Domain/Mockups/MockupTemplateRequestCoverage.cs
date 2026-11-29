namespace FusionCanvas.Domain.Mockups;

public sealed record MockupTemplateRequestCoverage(
    IReadOnlyList<MockupTemplateColorCoverage> Colors,
    int CoveredColorCount,
    int SelectedColorCount)
{
    public MockupTemplateRequestCoverage(IReadOnlyList<MockupTemplateColorCoverage> colors)
        : this(colors ?? throw new ArgumentNullException(nameof(colors)),
            colors.Count(value => value.Status == MockupTemplateColorCoverageStatus.Covered), colors.Count)
    {
    }

    public bool IsAvailable => CoveredColorCount > 0;
    public bool IsComplete => IsAvailable && CoveredColorCount == SelectedColorCount;
    public bool IsPartial => IsAvailable && !IsComplete;
}
