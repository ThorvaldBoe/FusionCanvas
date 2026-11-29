# Edit Design Artwork Tool Retrospective

## Outcome

The editor supports color picking with a plain click while preserving drag-to-move and drag-to-scale, and valid hex entry starts the same color preview without requiring an extra button. Apply stays unavailable until the current color and tolerance preview is valid.

## Feedback-Driven Adjustments

| Initial assumption | Observed problem or feedback | Approved correction | Classification | Applicability | Promotion |
| --- | --- | --- | --- | --- | --- |
| Ctrl-click was a clear way to separate color sampling from artwork movement. | The creator used an ordinary click and no color was selected; pointer handling had taken over clicks inside the bounds. | Treat a press and release as color sampling; treat movement beyond a small pointer threshold as move or resize. Keep Ctrl-click as an explicit sampling gesture. | Implementation defect | Change-specific | None |
| Typing a hex value followed by the separate “Use color” action was sufficiently discoverable. | A typed color did not preview or become applicable unless the extra action was invoked. | Start a debounced preview as soon as the field contains a valid hex color, and invalidate stale preview state when the color or tolerance changes. | Implementation defect | Change-specific | None |

## Deferred or Change-Specific Notes

- Headless tests cover plain-click sampling, drag movement, direct hex entry, and applying the resulting color edit.
