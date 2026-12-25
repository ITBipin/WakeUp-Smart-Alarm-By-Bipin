using System.Windows;
using WakeUp.App.ViewModels;
using WakeUp.Application.Models;

namespace WakeUp.App.Views;

public partial class AlarmEditorDialog : Window
{
    private readonly AlarmEditorViewModel _viewModel;

    public AlarmUpsertRequest? ResultRequest { get; private set; }

    public AlarmEditorDialog(AlarmEditorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _viewModel.PreviewRequested += OnPreviewRequested;
        _viewModel.StopPreviewRequested += OnStopPreviewRequested;
        _viewModel.Saved += OnSaved;
        _viewModel.Cancelled += OnCancelled;
        Closed += OnClosed;
    }

    private async void OnPreviewRequested(object? sender, string url)
    {
        await PreviewPlayer.LoadVideoAsync(url, _viewModel.Volume, autoplay: true);
    }

    private async void OnStopPreviewRequested(object? sender, EventArgs e)
    {
        await PreviewPlayer.StopAsync();
    }

    private void OnSaved(object? sender, AlarmUpsertRequest request)
    {
        ResultRequest = request;
        DialogResult = true;
        Close();
    }

    private void OnCancelled(object? sender, EventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.PreviewRequested -= OnPreviewRequested;
        _viewModel.StopPreviewRequested -= OnStopPreviewRequested;
        _viewModel.Saved -= OnSaved;
        _viewModel.Cancelled -= OnCancelled;
        PreviewPlayer.DisposePlayer();
    }
}
