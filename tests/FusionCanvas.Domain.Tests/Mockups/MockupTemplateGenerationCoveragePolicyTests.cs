using FusionCanvas.Domain.Catalog;
using FusionCanvas.Domain.Mockups;

namespace FusionCanvas.Domain.Tests.Mockups;

public sealed class MockupTemplateGenerationCoveragePolicyTests
{
    [Fact]
    public void ColorIsCoveredOnlyWhenAllCompatibleSizesResolveToTheSameImage()
    {
        var fixture = new Fixture();

        var result = fixture.Evaluate(fixture.Color(fixture.Black, "Black"));

        Assert.True(result.IsAvailable);
        Assert.True(result.IsComplete);
        Assert.Equal(2, result.Colors[0].VariantIds.Count);
        Assert.Equal(MockupTemplateColorCoverageStatus.Covered, result.Colors[0].Status);
    }

    [Fact]
    public void CoverageCanBePartialForTheRequestedColorsWhileUncoveredColorsRemainActionable()
    {
        var fixture = new Fixture();

        var result = fixture.Evaluate(fixture.Color(fixture.Black, "Black"), fixture.Color(fixture.Red, "Red"));

        Assert.True(result.IsAvailable);
        Assert.True(result.IsPartial);
        Assert.Equal(1, result.CoveredColorCount);
        Assert.Equal(MockupTemplateColorCoverageStatus.MissingSource, result.Colors[1].Status);
    }

    [Fact]
    public void VariantWithAmbiguousSourceMakesItsColorUnavailable()
    {
        var fixture = new Fixture();
        var secondImage = fixture.Image(Guid.NewGuid());
        fixture.Images.Add(secondImage);
        fixture.Conditions.Add(new(secondImage.Id, fixture.Black.Id));

        var result = fixture.Evaluate(fixture.Color(fixture.Black, "Black"));

        Assert.False(result.IsAvailable);
        Assert.Equal(MockupTemplateColorCoverageStatus.AmbiguousSource, result.Colors[0].Status);
    }

    [Fact]
    public void ColorWithoutTargetCompatibleVariantsIsNotCovered()
    {
        var fixture = new Fixture();
        var target = fixture.Area;
        fixture.Area = new(target.Id, target.OfferingId, target.Name, target.Description, target.Position,
            target.DecorationMethod, target.Width, target.Height, [fixture.RedVariant.Id], target.IsArchived,
            target.CreatedAt, target.UpdatedAt, target.MetadataJson, target.ProviderReference, target.ArtworkGuidance);

        var result = fixture.Evaluate(fixture.Color(fixture.Black, "Black"));

        Assert.False(result.IsAvailable);
        Assert.Equal(MockupTemplateColorCoverageStatus.IncompatibleTarget, result.Colors[0].Status);
    }

    [Fact]
    public void ArchivedOrIncompleteImagesDoNotResolveCoverage()
    {
        var fixture = new Fixture();
        fixture.Images[0] = fixture.Images[0] with { ImageMapping = null };

        var result = fixture.Evaluate(fixture.Color(fixture.Black, "Black"));

        Assert.False(result.IsAvailable);
        Assert.Equal(MockupTemplateColorCoverageStatus.MissingSource, result.Colors[0].Status);
    }

    private sealed class Fixture
    {
        private readonly DateTimeOffset _now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        private readonly Guid _offeringId = Guid.NewGuid();
        private readonly OfferingOption _colorOption;
        private readonly OfferingOption _sizeOption;
        private readonly OfferingOptionValue _smallSize;
        private readonly OfferingOptionValue _largeSize;
        private readonly OfferingVariant _large;
        private readonly MockupTemplateSourceImage _source;

        public Fixture()
        {
            _colorOption = new(Guid.NewGuid(), _offeringId, OptionKind.Color, "Color", 0);
            _sizeOption = new(Guid.NewGuid(), _offeringId, OptionKind.Size, "Size", 1);
            Black = new(Guid.NewGuid(), _colorOption.Id, _offeringId, "Black", 0);
            Red = new(Guid.NewGuid(), _colorOption.Id, _offeringId, "Red", 1);
            _smallSize = new(Guid.NewGuid(), _sizeOption.Id, _offeringId, "S", 0);
            _largeSize = new(Guid.NewGuid(), _sizeOption.Id, _offeringId, "L", 1);
            Small = new(Guid.NewGuid(), _offeringId, "Black / S", [Black.Id, _smallSize.Id], false, _now, _now);
            _large = new(Guid.NewGuid(), _offeringId, "Black / L", [Black.Id, _largeSize.Id], false, _now, _now);
            RedVariant = new(Guid.NewGuid(), _offeringId, "Red / S", [Red.Id, _smallSize.Id], false, _now, _now);
            Area = new(Guid.NewGuid(), _offeringId, "Front", null, "front", "DTG", 100, 100,
                [Small.Id, _large.Id, RedVariant.Id], false, _now, _now);
            Template = new(Guid.NewGuid(), _offeringId, Area.Id, "Front", null, 1, false, _now, _now);
            _source = Image(Guid.NewGuid());
            Images = [_source];
            Conditions = [new(_source.Id, Black.Id)];
        }

        public OfferingOptionValue Black { get; }
        public OfferingOptionValue Red { get; }
        public OfferingVariant Small { get; }
        public OfferingVariant RedVariant { get; }
        public OfferingPlaceholder Area { get; set; }
        public MockupTemplate Template { get; }
        public List<MockupTemplateSourceImage> Images { get; }
        public List<MockupTemplateSourceImageOptionValue> Conditions { get; }

        public MockupTemplateColorRequest Color(OfferingOptionValue value, string label) => new(value.Id, label);

        public MockupTemplateSourceImage Image(Guid id) => new(id, Template.Id, Guid.NewGuid(),
            new MockupImageSpaceMapping(100, 100, 0, 0, 100, 100), false, _now, _now);

        public MockupTemplateRequestCoverage Evaluate(params MockupTemplateColorRequest[] colors) =>
            MockupTemplateGenerationCoveragePolicy.Evaluate(Template, colors, [Small, _large, RedVariant], [Area], Images,
                Conditions, [_colorOption, _sizeOption], [Black, Red, _smallSize, _largeSize]);
    }
}
