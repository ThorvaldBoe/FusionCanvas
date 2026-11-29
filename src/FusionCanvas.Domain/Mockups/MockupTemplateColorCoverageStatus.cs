namespace FusionCanvas.Domain.Mockups;

public enum MockupTemplateColorCoverageStatus
{
    Covered = 0,
    MissingSource = 1,
    AmbiguousSource = 2,
    IncompatibleTarget = 3,
    InvalidColor = 4
}
