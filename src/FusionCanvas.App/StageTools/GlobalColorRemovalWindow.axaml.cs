using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace FusionCanvas.App.StageTools;

public partial class GlobalColorRemovalWindow : Window
{
    private bool _allowClose;
    private bool _discardPromptOpen;

    public GlobalColorRemovalWindow()
    {
        InitializeComponent();
        AdjustmentSurface.DraftBoundsChanged += (_, args) =>
        {
            if (DataContext is GlobalColorRemovalViewModel viewModel)
                viewModel.UpdateArtworkAdjustmentBounds(args.Bounds);
        };
        AdjustmentSurface.ColorPickRequested += async (_, args) =>
        {
            if (DataContext is GlobalColorRemovalViewModel viewModel)
                await viewModel.PickColorAtAsync(args.X, args.Y);
        };
        Opened += (_, _) => Dispatcher.UIThread.Post(() => AdjustmentSurface.Focus(), DispatcherPriority.Input);
        Closing += OnClosing;
        KeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape)
            {
                Close();
                args.Handled = true;
            }
        };
    }

    private async void OnUseHexColorClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is GlobalColorRemovalViewModel viewModel)
        {
            await viewModel.UseHexColorAsync();
        }
    }

    private void OnSelectDisplayColorClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is GlobalColorRemovalViewModel viewModel && sender is Button { Tag: string hex })
            viewModel.SelectCatalogPreviewColor(hex);
    }

    private void OnSelectQuickBackgroundClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is GlobalColorRemovalViewModel viewModel && sender is Button { Tag: string hex })
            viewModel.SelectQuickPreviewColor(hex);
    }

    private async void OnRemoveColorClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is GlobalColorRemovalViewModel viewModel)
            await viewModel.StageRemovalAsync();
    }

    private async void OnApplyClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not GlobalColorRemovalViewModel viewModel)
        {
            return;
        }

        var result = await viewModel.ApplyAsync();
        if (result.Succeeded)
        {
            _allowClose = true;
            Close();
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is GlobalColorRemovalViewModel viewModel)
        {
            viewModel.Cancel();
        }

        _allowClose = true;
        Close();
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose || DataContext is not GlobalColorRemovalViewModel viewModel)
            return;

        if (viewModel.IsBusy)
        {
            _allowClose = true;
            return;
        }

        if (!viewModel.IsDirty)
            return;

        e.Cancel = true;
        if (_discardPromptOpen)
            return;

        _discardPromptOpen = true;
        var confirmation = new ArtworkAdjustmentDiscardWindow();
        var discard = await confirmation.ShowDialog<bool>(this);
        _discardPromptOpen = false;
        if (discard)
        {
            viewModel.Cancel();
            _allowClose = true;
            Close();
        }
        else
        {
            Dispatcher.UIThread.Post(() => AdjustmentSurface.Focus(), DispatcherPriority.Input);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (DataContext is GlobalColorRemovalViewModel viewModel)
        {
            viewModel.Cancel();
        }

        base.OnClosed(e);
    }

}
