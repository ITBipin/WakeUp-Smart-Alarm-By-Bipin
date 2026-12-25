using System.ComponentModel;
using System.Windows;
using WakeUp.App.ViewModels;

namespace WakeUp.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private bool _isExplicitExit;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        _viewModel.OpenAlarmEditorRequested += OnOpenAlarmEditorRequested;
        Closing += OnClosing;
    }

    public void PrepareForExplicitExit()
    {
        _isExplicitExit = true;
    }

    public void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
        Focus();
    }

    private async void OnOpenAlarmEditorRequested(object? sender, AlarmEditorViewModel editorVm)
    {
        var dialog = new AlarmEditorDialog(editorVm) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.ResultRequest is not null)
        {
            await _viewModel.CommitAlarmUpsertAsync(dialog.ResultRequest);
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_isExplicitExit && _viewModel.CurrentSettings.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
        }
    }
}
