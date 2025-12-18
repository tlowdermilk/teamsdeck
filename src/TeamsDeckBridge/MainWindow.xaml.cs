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
    private Icon? _normalIcon;
    private Icon? _warningIcon;
    private Icon? _errorIcon;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = (MainViewModel)DataContext;

        // Load icons
        LoadIcons();
        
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

    private void LoadIcons()
    {
        try
        {
            _normalIcon = LoadIconFromResource("Resources/tray-normal.ico");
            _warningIcon = LoadIconFromResource("Resources/tray-warning.ico");
            _errorIcon = LoadIconFromResource("Resources/tray-error.ico");
        }
        catch (Exception ex)
        {
            // Fallback to programmatically created icon if resources not found
            _normalIcon = CreateFallbackIcon(System.Drawing.Color.FromArgb(0, 120, 212));
            _warningIcon = CreateFallbackIcon(System.Drawing.Color.FromArgb(255, 185, 0));
            _errorIcon = CreateFallbackIcon(System.Drawing.Color.FromArgb(232, 17, 35));
            
            Console.WriteLine($"Warning: Could not load icon resources, using fallback. {ex.Message}");
        }

        // Set initial icon
        if (_normalIcon != null)
        {
            TrayIcon.Icon = _normalIcon;
        }
    }

    private Icon? LoadIconFromResource(string resourcePath)
    {
        var uri = new Uri($"pack://application:,,,/{resourcePath}");
        var resourceStream = Application.GetResourceStream(uri);
        
        if (resourceStream?.Stream != null)
        {
            return new Icon(resourceStream.Stream);
        }
        
        return null;
    }

    private Icon CreateFallbackIcon(System.Drawing.Color color)
    {
        const int size = 16;
        using var bitmap = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(bitmap);
        
        using var brush = new SolidBrush(color);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        graphics.FillEllipse(brush, 1, 1, size - 2, size - 2);
        
        var hIcon = bitmap.GetHicon();
        return System.Drawing.Icon.FromHandle(hIcon);
    }

    private void UpdateTrayIcon()
    {
        // Update tooltip based on Teams status
        var status = _viewModel.IsTeamsRunning ? "Teams Running" : "Teams Not Running";
        TrayIcon.ToolTipText = $"TeamsDeck Bridge - {status}";

        // Update icon based on state
        TrayIcon.Icon = _viewModel.IsTeamsRunning ? _normalIcon : _warningIcon;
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
            
            // Dispose icons
            _normalIcon?.Dispose();
            _warningIcon?.Dispose();
            _errorIcon?.Dispose();
            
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

    private void LogTextBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        // Auto-scroll to bottom when text changes
        LogScrollViewer.ScrollToEnd();
    }
}
