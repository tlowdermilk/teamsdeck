using System.ComponentModel;
using System.Drawing;
using System.Windows;
using TeamsDeckBridge.ViewModels;

namespace TeamsDeckBridge;

/// <summary>
/// Main window for the TeamsDeck Bridge application.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private bool _isExiting;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = (MainViewModel)DataContext;

        // Set up tray icon
        UpdateTrayIcon();

        // Subscribe to property changes to update tray icon
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;

        // Start the bridge
        _viewModel.Start();

        // Handle start minimized
        if (_viewModel.ShouldStartMinimized)
        {
            WindowState = WindowState.Minimized;
            Hide();
        }
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsTeamsRunning))
        {
            UpdateTrayIcon();
        }
    }

    private void UpdateTrayIcon()
    {
        // Update tooltip based on Teams status
        var status = _viewModel.IsTeamsRunning ? "Teams Running" : "Teams Not Running";
        TrayIcon.ToolTipText = $"TeamsDeck Bridge - {status}";

        // Note: For a production app, you'd want to create actual icon files
        // For now, we'll use the default icon behavior
        // TrayIcon.Icon = _viewModel.IsTeamsRunning ? normalIcon : warningIcon;
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        if (!_isExiting)
        {
            // Minimize to tray instead of closing
            e.Cancel = true;
            Hide();
        }
        else
        {
            // Actually closing - clean up
            _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
            _viewModel.Stop();
            _viewModel.Dispose();
            TrayIcon.Dispose();
        }
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            Hide();
        }
    }

    private void TrayIcon_TrayMouseDoubleClick(object sender, RoutedEventArgs e)
    {
        ShowWindow();
    }

    private void OpenMenuItem_Click(object sender, RoutedEventArgs e)
    {
        ShowWindow();
    }

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        _isExiting = true;
        Application.Current.Shutdown();
    }

    private void ShowWindow()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }
}
