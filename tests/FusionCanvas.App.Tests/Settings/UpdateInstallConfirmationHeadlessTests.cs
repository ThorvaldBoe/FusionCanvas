using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FusionCanvas.App.Settings;

namespace FusionCanvas.App.Tests.Settings;

public sealed class UpdateInstallConfirmationHeadlessTests
{
    [AvaloniaFact]
    public async Task UpdateInstallConfirmation_CancelReturnsFalse()
    {
        var owner = new Window();
        var dialog = new UpdateInstallConfirmationWindow("0.3.0");

        try
        {
            owner.Show();
            var resultTask = dialog.ShowDialog<bool>(owner);
            PumpLayout(dialog);

            Assert.Contains(VisibleText(dialog), text => text.Contains("Download and install version 0.3.0?", StringComparison.Ordinal));
            FindButton(dialog, "Cancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.False(await resultTask);
        }
        finally
        {
            if (dialog.IsVisible) dialog.Close();
            if (owner.IsVisible) owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task UpdateInstallConfirmation_ConfirmReturnsTrue()
    {
        var owner = new Window();
        var dialog = new UpdateInstallConfirmationWindow("0.3.0");

        try
        {
            owner.Show();
            var resultTask = dialog.ShowDialog<bool>(owner);
            PumpLayout(dialog);
            FindButton(dialog, "Download and install").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.True(await resultTask);
        }
        finally
        {
            if (dialog.IsVisible) dialog.Close();
            if (owner.IsVisible) owner.Close();
        }
    }

    private static Button FindButton(Window window, string content) => window.GetVisualDescendants()
        .OfType<Button>()
        .Single(button => Equals(button.Content, content));

    private static string[] VisibleText(Window window) => window.GetVisualDescendants()
        .OfType<TextBlock>()
        .Where(textBlock => textBlock.IsVisible && !string.IsNullOrWhiteSpace(textBlock.Text))
        .Select(textBlock => textBlock.Text!)
        .ToArray();

    private static void PumpLayout(Window window)
    {
        window.UpdateLayout();
        window.UpdateLayout();
    }
}
