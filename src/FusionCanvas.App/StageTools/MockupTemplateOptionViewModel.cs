using FusionCanvas.Domain.Mockups;

namespace FusionCanvas.App.StageTools;

public sealed record MockupTemplateOptionViewModel(Guid Id, string Name, MockupTemplateRequestCoverage? RequestCoverage = null, bool IsOfferingWideReady = false)
{
    public string DisplayName => RequestCoverage is null
        ? Name
        : $"{Name} — {(RequestCoverage.IsPartial ? "partial for selected Colors" : "covers all selected Colors")}{(IsOfferingWideReady ? string.Empty : " (Offering incomplete)")}";

    public string CoverageSummary => RequestCoverage is null
        ? string.Empty
        : RequestCoverage.IsComplete
            ? $"All {RequestCoverage.SelectedColorCount} selected Colors are covered. Offering-wide coverage is {(IsOfferingWideReady ? "complete" : "incomplete")}."
            : $"{RequestCoverage.CoveredColorCount} of {RequestCoverage.SelectedColorCount} selected Colors are covered. Offering-wide coverage is {(IsOfferingWideReady ? "complete" : "incomplete")}.";

    public string CoverageAffectedColorGuidance => RequestCoverage is null
        ? string.Empty
        : string.Join(Environment.NewLine, RequestCoverage.Colors
            .Where(value => value.Status != MockupTemplateColorCoverageStatus.Covered)
            .Select(value => $"{value.ColorValue}: {value.Explanation}"));

    public bool HasCoverageSummary => RequestCoverage is not null;
    public bool HasCoverageAffectedColorGuidance => !string.IsNullOrWhiteSpace(CoverageAffectedColorGuidance);
}
