using Avalonia.Controls;
using Avalonia.Interactivity;

namespace FusionCanvas.App.Settings;

public partial class UpdateInstallConfirmationWindow : Window
{
    public UpdateInstallConfirmationWindow()
    {
        InitializeComponent();
    }

    public UpdateInstallConfirmationWindow(string version)
        : this()
    {
        ConfirmationMessage.Text = $"Download and install version {version}? FusionCanvas will close after the installer is ready. You can cancel before confirming.";
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(false);

    private void OnConfirmClick(object? sender, RoutedEventArgs e) => Close(true);
}
