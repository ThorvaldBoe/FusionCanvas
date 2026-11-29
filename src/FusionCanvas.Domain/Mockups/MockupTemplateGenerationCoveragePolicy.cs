using FusionCanvas.Domain.Catalog;

namespace FusionCanvas.Domain.Mockups;

public static class MockupTemplateGenerationCoveragePolicy
{
    public static MockupTemplateRequestCoverage Evaluate(
        MockupTemplate template,
        IEnumerable<MockupTemplateColorRequest> requestedColors,
        IEnumerable<OfferingVariant> variants,
        IEnumerable<OfferingPlaceholder> designAreas,
        IEnumerable<MockupTemplateSourceImage> sourceImages,
        IEnumerable<MockupTemplateSourceImageOptionValue> sourceImageOptionValues,
        IEnumerable<OfferingOption> options,
        IEnumerable<OfferingOptionValue> optionValues)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(requestedColors);
        ArgumentNullException.ThrowIfNull(variants);
        ArgumentNullException.ThrowIfNull(designAreas);
        ArgumentNullException.ThrowIfNull(sourceImages);
        ArgumentNullException.ThrowIfNull(sourceImageOptionValues);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(optionValues);

        var colors = requestedColors.ToArray();
        var activeVariants = variants.Where(value => value.OfferingId == template.BlueprintOfferingId && !value.IsArchived).ToArray();
        var target = template.TargetPlaceholderId is Guid targetId
            ? designAreas.SingleOrDefault(value => value.Id == targetId && value.OfferingId == template.BlueprintOfferingId && !value.IsArchived)
            : null;
        var images = sourceImages.Where(value => value.MockupTemplateId == template.Id && !value.IsArchived).ToArray();
        var conditions = sourceImageOptionValues.Where(value => images.Any(image => image.Id == value.SourceImageId)).ToArray();
        var activeOptions = options.Where(value => value.OfferingId == template.BlueprintOfferingId && !value.IsArchived).ToArray();
        var activeValues = optionValues.Where(value => value.OfferingId == template.BlueprintOfferingId && !value.IsArchived
            && activeOptions.Any(option => option.Id == value.OptionId)).ToArray();
        var valueById = activeValues.ToDictionary(value => value.Id);

        var results = colors.Select(color =>
        {
            if (color.ColorOptionValueId is not Guid colorId
                || !valueById.TryGetValue(colorId, out var colorValue)
                || !activeOptions.Any(option => option.Id == colorValue.OptionId && option.OptionKind == OptionKind.Color))
            {
                return new MockupTemplateColorCoverage(color.ColorOptionValueId, color.ColorValue,
                    MockupTemplateColorCoverageStatus.InvalidColor, [], [], [], "This Color is not an active Color value in the Template's Offering.");
            }

            if (target is null)
            {
                return new MockupTemplateColorCoverage(color.ColorOptionValueId, color.ColorValue,
                    MockupTemplateColorCoverageStatus.IncompatibleTarget, [], [], [], "The Template has no active target Design Area in this Offering.");
            }

            var compatible = activeVariants.Where(value => value.OptionValueIds.Contains(colorId) && target.VariantIds.Contains(value.Id)).ToArray();
            if (compatible.Length == 0)
            {
                return new MockupTemplateColorCoverage(color.ColorOptionValueId, color.ColorValue,
                    MockupTemplateColorCoverageStatus.IncompatibleTarget, [], [], [], "No active Variant for this Color is compatible with the Template's target Design Area.");
            }

            var resolutions = MockupTemplateSourcePolicy.Resolve(compatible, images, conditions, activeValues);
            var sourceIds = resolutions.SelectMany(value => value.SourceImageIds).Distinct().ToArray();
            var kind = resolutions.Any(value => value.Kind == MockupTemplateSourceResolutionKind.Ambiguous) || sourceIds.Length > 1
                ? MockupTemplateColorCoverageStatus.AmbiguousSource
                : resolutions.Count != compatible.Length || resolutions.Any(value => value.Kind != MockupTemplateSourceResolutionKind.Resolved) || sourceIds.Length != 1
                    ? MockupTemplateColorCoverageStatus.MissingSource
                    : MockupTemplateColorCoverageStatus.Covered;
            var explanation = kind switch
            {
                MockupTemplateColorCoverageStatus.Covered => $"All {compatible.Length} compatible Variant(s) resolve to one complete source image.",
                MockupTemplateColorCoverageStatus.AmbiguousSource => "Multiple template source images match this Color; refine applicability so generation has one deterministic source.",
                _ => "One or more compatible Variants have no complete matching source image."
            };
            return new MockupTemplateColorCoverage(color.ColorOptionValueId, color.ColorValue, kind,
                compatible.Select(value => value.Id).ToArray(), compatible.Select(value => value.Name).ToArray(), sourceIds, explanation);
        }).ToArray();

        return new(results);
    }
}
