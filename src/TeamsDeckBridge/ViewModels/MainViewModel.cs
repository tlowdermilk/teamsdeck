using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using TeamsDeckBridge.Models;
using TeamsDeckBridge.Services;

namespace TeamsDeckBridge.ViewModels;

/// <summary>
/// Main view model for the application.
/// </summary>
public class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly TeamsDetector _teamsDetector;
    private readonly TeamsController _teamsController;
    private readonly WebSocketServerService _webSocketServer;
    private readonly UIAutomationService _uiAutomationService;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _teamsCheckTimer;

    private AppSettings _settings;
    private TeamsState _teamsState;

    private bool _isTeamsRunning;
    private bool _isInMeeting;
    private int _connectedClients;
    private bool _isServerRunning;

    public MainViewModel()
    {
        _settingsService = new SettingsService();
        _settings = _settingsService.Load();

        _teamsDetector = new TeamsDetector();
        _teamsDetector.SetTeamsVersion(_settings.TeamsVersion);

        _teamsController = new TeamsController(_teamsDetector);
        _uiAutomationService = new UIAutomationService(_teamsDetector);
        _webSocketServer = new WebSocketServerService();

        _teamsState = new TeamsState();

        // Set up WebSocket event handlers
        _webSocketServer.CommandReceived += OnCommandReceived;
        _webSocketServer.SyncRequested += OnSyncRequested;
        _webSocketServer.ClientCountChanged += OnClientCountChanged;

        // Set up timer to check Teams status periodically
        _teamsCheckTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _teamsCheckTimer.Tick += OnTeamsCheckTimer;

        // Initialize commands
        SaveSettingsCommand = new RelayCommand(SaveSettings);
        SyncStateCommand = new RelayCommand(SyncState);
    }

    #region Properties

    public bool IsTeamsRunning
    {
        get => _isTeamsRunning;
        private set => SetProperty(ref _isTeamsRunning, value);
    }

    public bool IsInMeeting
    {
        get => _isInMeeting;
        private set => SetProperty(ref _isInMeeting, value);
    }

    public int ConnectedClients
    {
        get => _connectedClients;
        private set => SetProperty(ref _connectedClients, value);
    }

    public bool IsServerRunning
    {
        get => _isServerRunning;
        private set => SetProperty(ref _isServerRunning, value);
    }

    public TeamsVersion TeamsVersion
    {
        get => _settings.TeamsVersion;
        set
        {
            if (_settings.TeamsVersion != value)
            {
                _settings.TeamsVersion = value;
                _teamsDetector.SetTeamsVersion(value);
                OnPropertyChanged();
            }
        }
    }

    public int WebSocketPort
    {
        get => _settings.WebSocketPort;
        set
        {
            if (_settings.WebSocketPort != value)
            {
                _settings.WebSocketPort = value;
                OnPropertyChanged();
            }
        }
    }

    public bool AutoStartWithWindows
    {
        get => _settings.AutoStartWithWindows;
        set
        {
            if (_settings.AutoStartWithWindows != value)
            {
                _settings.AutoStartWithWindows = value;
                OnPropertyChanged();
            }
        }
    }

    public bool StartMinimized
    {
        get => _settings.StartMinimized;
        set
        {
            if (_settings.StartMinimized != value)
            {
                _settings.StartMinimized = value;
                OnPropertyChanged();
            }
        }
    }

    public TeamsState CurrentState => _teamsState;

    #endregion

    #region Commands

    public RelayCommand SaveSettingsCommand { get; }
    public RelayCommand SyncStateCommand { get; }

    #endregion

    #region Public Methods

    /// <summary>
    /// Starts the bridge services.
    /// </summary>
    public void Start()
    {
        try
        {
            Console.WriteLine($"[Bridge] Starting TeamsDeck Bridge...");
            Console.WriteLine($"[Bridge] Teams Version: {_settings.TeamsVersion}");
            _webSocketServer.Start(_settings.WebSocketPort);
            IsServerRunning = true;
            _teamsCheckTimer.Start();
            CheckTeamsStatus();
            Console.WriteLine($"[Bridge] Bridge started successfully");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Bridge] Failed to start: {ex.Message}");
            MessageBox.Show($"Failed to start WebSocket server: {ex.Message}", "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Stops the bridge services.
    /// </summary>
    public void Stop()
    {
        _teamsCheckTimer.Stop();
        _webSocketServer.Stop();
        IsServerRunning = false;
    }

    /// <summary>
    /// Gets whether the app should start minimized based on settings.
    /// </summary>
    public bool ShouldStartMinimized => _settings.StartMinimized;

    #endregion

    #region Private Methods

    private void SaveSettings()
    {
        try
        {
            _settingsService.Save(_settings);

            // Restart server if port changed and server is running
            if (_webSocketServer.IsRunning)
            {
                Stop();
                Start();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save settings: {ex.Message}", "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SyncState()
    {
        // Reset state to defaults and broadcast
        _teamsState.ResetToggleStates();
        CheckTeamsStatus();
        BroadcastState();
    }

    private void OnTeamsCheckTimer(object? sender, EventArgs e)
    {
        CheckTeamsStatus();
    }

    private void CheckTeamsStatus()
    {
        var wasRunning = IsTeamsRunning;
        var wasInMeeting = IsInMeeting;

        IsTeamsRunning = _teamsDetector.IsTeamsRunning();
        IsInMeeting = IsTeamsRunning && _teamsDetector.IsInMeeting();

        _teamsState.TeamsRunning = IsTeamsRunning;
        _teamsState.InMeeting = IsInMeeting;

        // If Teams status changed, broadcast the update
        if (wasRunning != IsTeamsRunning || wasInMeeting != IsInMeeting)
        {
            Console.WriteLine($"[Teams] Status changed - Running: {IsTeamsRunning}, In Meeting: {IsInMeeting}");

            // Reset toggle states when leaving a meeting
            if (wasInMeeting && !IsInMeeting)
            {
                _teamsState.ResetToggleStates();
            }

            BroadcastState();
        }
    }

    private void OnCommandReceived(object? sender, CommandReceivedEventArgs e)
    {
        // Run on UI thread
        Application.Current.Dispatcher.InvokeAsync(async () =>
        {
            await HandleCommandAsync(e.Action, e.Reaction);
        });
    }

    private async Task HandleCommandAsync(string action, string? reaction)
    {
        if (!IsTeamsRunning)
        {
            Console.WriteLine($"[Command] Ignoring {action} - Teams not running");
            return;
        }

        bool success = false;

        switch (action.ToLowerInvariant())
        {
            case "togglemute":
                success = await _teamsController.ExecuteCommandAsync(TeamsCommand.ToggleMute);
                if (success)
                {
                    _teamsState.Muted = !_teamsState.Muted;
                    Console.WriteLine($"[Command] Toggle Mute - Now {(_teamsState.Muted ? "Muted" : "Unmuted")}");
                }
                break;

            case "togglecamera":
                success = await _teamsController.ExecuteCommandAsync(TeamsCommand.ToggleCamera);
                if (success)
                {
                    _teamsState.CameraOff = !_teamsState.CameraOff;
                    Console.WriteLine($"[Command] Toggle Camera - Now {(_teamsState.CameraOff ? "Off" : "On")}");
                }
                break;

            case "togglehand":
                success = await _teamsController.ExecuteCommandAsync(TeamsCommand.ToggleHand);
                if (success)
                {
                    _teamsState.HandRaised = !_teamsState.HandRaised;
                    Console.WriteLine($"[Command] Toggle Hand - Now {(_teamsState.HandRaised ? "Raised" : "Lowered")}");
                }
                break;

            case "leavemeeting":
                success = await _teamsController.ExecuteCommandAsync(TeamsCommand.LeaveMeeting);
                if (success)
                {
                    Console.WriteLine($"[Command] Leave Meeting executed");
                    // Reset states after leaving
                    _teamsState.ResetToggleStates();
                }
                break;

            case "reaction":
                if (!string.IsNullOrEmpty(reaction))
                {
                    success = await _uiAutomationService.SendReactionAsync(reaction);
                    Console.WriteLine($"[Command] Reaction {reaction} - {(success ? "Success" : "Failed")}");
                }
                break;
        }

        // Always broadcast state after a command
        BroadcastState();
    }

    private void OnSyncRequested(object? sender, EventArgs e)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            CheckTeamsStatus();
            BroadcastState();
        });
    }

    private void OnClientCountChanged(object? sender, int count)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            ConnectedClients = count;

            // Send current state to newly connected clients
            if (count > 0)
            {
                BroadcastState();
            }
        });
    }

    private void BroadcastState()
    {
        Console.WriteLine($"[State] Broadcasting - Teams Running: {_teamsState.TeamsRunning}, In Meeting: {_teamsState.InMeeting}, Muted: {_teamsState.Muted}, Camera Off: {_teamsState.CameraOff}");
        _webSocketServer.BroadcastState(_teamsState);
    }

    #endregion

    #region INotifyPropertyChanged

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    #endregion

    #region IDisposable

    public void Dispose()
    {
        Stop();
        _webSocketServer.Dispose();
    }

    #endregion
}

/// <summary>
/// Simple relay command implementation.
/// </summary>
public class RelayCommand : System.Windows.Input.ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => System.Windows.Input.CommandManager.RequerySuggested += value;
        remove => System.Windows.Input.CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => _execute();
}
