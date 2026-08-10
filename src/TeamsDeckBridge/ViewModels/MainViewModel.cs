using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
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
    private readonly DispatcherTimer _stateBroadcastTimer;

    private AppSettings _settings;
    private TeamsState _teamsState;

    private bool _isTeamsRunning;
    private bool _isInMeeting;
    private int _connectedClients;
    private bool _isServerRunning;
    private readonly StringBuilder _logMessagesBuilder;
    private string _logMessages = string.Empty;
    private string _clientSummary = "None";
    private const int MaxLogLines = 1000;

    public MainViewModel()
    {
        _settingsService = new SettingsService();
        _settings = _settingsService.Load();

        _teamsDetector = new TeamsDetector();
        _teamsDetector.SetTeamsVersion(_settings.TeamsVersion);
        _teamsDetector.LogAction = (msg) => AddLog(msg);

        _teamsController = new TeamsController(_teamsDetector);
        _teamsController.LogAction = (msg) => AddLog(msg);
        
        _uiAutomationService = new UIAutomationService(_teamsDetector);
        _webSocketServer = new WebSocketServerService();
        _webSocketServer.LogAction = (msg) => AddLog(msg);

        _teamsState = new TeamsState();
        _logMessagesBuilder = new StringBuilder();

        // Set up WebSocket event handlers
        _webSocketServer.CommandReceived += OnCommandReceived;
        _webSocketServer.SyncRequested += OnSyncRequested;
        _webSocketServer.ClientCountChanged += OnClientCountChanged;
        _webSocketServer.ClientIdentified += OnClientIdentified;

        // Set up timer to check Teams status periodically
        _teamsCheckTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _teamsCheckTimer.Tick += OnTeamsCheckTimer;

        // Set up timer to broadcast state periodically (helps with desync and provides heartbeat)
        _stateBroadcastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(10)
        };
        _stateBroadcastTimer.Tick += OnStateBroadcastTimer;

        // Initialize commands
        SaveSettingsCommand = new RelayCommand(SaveSettings);
        SyncStateCommand = new RelayCommand(SyncState);
        ClearLogCommand = new RelayCommand(ClearLog);
        CopyTokenCommand = new RelayCommand(CopyToken);
        RegenerateTokenCommand = new RelayCommand(RegenerateToken);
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

    /// <summary>
    /// Shared token that clients present in their "hello" message.
    /// </summary>
    public string AuthToken
    {
        get => _settings.AuthToken;
        set
        {
            if (_settings.AuthToken != value)
            {
                _settings.AuthToken = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// Whether clients must present a valid token before commands are accepted.
    /// </summary>
    public bool RequireToken
    {
        get => _settings.RequireToken;
        set
        {
            if (_settings.RequireToken != value)
            {
                _settings.RequireToken = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// Summary of connected clients by kind, e.g. "1 Stream Deck, 1 Companion".
    /// </summary>
    public string ClientSummary
    {
        get => _clientSummary;
        private set => SetProperty(ref _clientSummary, value);
    }

    public TeamsState CurrentState => _teamsState;

    public string LogMessages
    {
        get => _logMessages;
        private set => SetProperty(ref _logMessages, value);
    }

    #endregion

    #region Commands

    public RelayCommand SaveSettingsCommand { get; }
    public RelayCommand SyncStateCommand { get; }
    public RelayCommand ClearLogCommand { get; }
    public RelayCommand CopyTokenCommand { get; }
    public RelayCommand RegenerateTokenCommand { get; }

    #endregion

    #region Public Methods

    /// <summary>
    /// Starts the bridge services.
    /// </summary>
    public void Start()
    {
        try
        {
            AddLog($"[Bridge] Starting TeamsDeck Bridge...");
            AddLog($"[Bridge] Teams Version: {_settings.TeamsVersion}");
            AddLog($"[Bridge] WebSocket Port: {_settings.WebSocketPort}");
            
            // Restore last known toggle states from settings
            _teamsState.Muted = _settings.LastKnownMuted;
            _teamsState.CameraOff = _settings.LastKnownCameraOff;
            _teamsState.HandRaised = _settings.LastKnownHandRaised;
            
            if (_settings.ToggleStatesLastSaved.HasValue)
            {
                var age = DateTime.UtcNow - _settings.ToggleStatesLastSaved.Value;
                AddLog($"[Bridge] Restored toggle states from {age.TotalMinutes:F1} minutes ago");
                AddLog($"[Bridge]   Muted: {_teamsState.Muted}, Camera Off: {_teamsState.CameraOff}, Hand Raised: {_teamsState.HandRaised}");
            }
            
            Console.WriteLine($"[Bridge] Starting TeamsDeck Bridge...");
            Console.WriteLine($"[Bridge] Teams Version: {_settings.TeamsVersion}");
            _webSocketServer.Start(_settings.WebSocketPort, _settings.AuthToken, _settings.RequireToken);
            IsServerRunning = true;
            _teamsCheckTimer.Start();
            _stateBroadcastTimer.Start();
            CheckTeamsStatus();
            
            AddLog($"[Bridge] WebSocket server started on port {_settings.WebSocketPort}");
            AddLog($"[Bridge] Waiting for Stream Deck / Companion connections...");
            Console.WriteLine($"[Bridge] Bridge started successfully");
        }
        catch (Exception ex)
        {
            AddLog($"[Bridge] ERROR: Failed to start - {ex.Message}");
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
        _stateBroadcastTimer.Stop();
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

    private void CopyToken()
    {
        try
        {
            Clipboard.SetText(_settings.AuthToken);
            AddLog($"[Bridge] Token copied to clipboard");
        }
        catch (Exception ex)
        {
            AddLog($"[Bridge] ERROR: Could not copy token - {ex.Message}");
        }
    }

    private void RegenerateToken()
    {
        var result = MessageBox.Show(
            "Generate a new token?\n\nAny connected Stream Deck plugin or Companion module using the old token will need to be updated.",
            "Regenerate Token",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes)
            return;

        AuthToken = SettingsService.GenerateAuthToken();
        AddLog($"[Bridge] Token regenerated - save settings to apply");
    }

    private void SyncState()
    {
        // Reset state to defaults and broadcast
        ResetToggleStates();
        CheckTeamsStatus();
        BroadcastState();
    }

    /// <summary>
    /// Resets the toggle states and persists them.
    ///
    /// <remarks>
    /// Persisting matters: <see cref="Start"/> restores these from settings, so a
    /// reset that only touched memory would be undone by the next launch and the
    /// clients would show stale toggles - most visibly the camera, whose default
    /// is "off".
    /// </remarks>
    /// </summary>
    private void ResetToggleStates()
    {
        _teamsState.ResetToggleStates();
        _settingsService.SaveToggleStates(_teamsState.Muted, _teamsState.CameraOff, _teamsState.HandRaised);
    }

    private void OnTeamsCheckTimer(object? sender, EventArgs e)
    {
        CheckTeamsStatus();
    }

    private void OnStateBroadcastTimer(object? sender, EventArgs e)
    {
        // Periodically broadcast state to all clients as a heartbeat
        // This helps catch any desync between bridge and plugin
        if (ConnectedClients > 0)
        {
            BroadcastState();
        }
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
                ResetToggleStates();
            }

            BroadcastState();
        }
    }

    private void OnCommandReceived(object? sender, CommandReceivedEventArgs e)
    {
        // Log the command and which client sent it
        var reactionInfo = !string.IsNullOrEmpty(e.Reaction) ? $" ({e.Reaction})" : "";
        var source = string.IsNullOrWhiteSpace(e.ClientName) ? "Client" : e.ClientName;
        AddLog($"[{source} → Bridge] Command: {e.Action}{reactionInfo}");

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
            AddLog($"[Bridge] Ignoring {action} - Teams not running");
            Console.WriteLine($"[Command] Ignoring {action} - Teams not running");
            return;
        }

        bool success = false;

        switch (action.ToLowerInvariant())
        {
            case "togglemute":
                AddLog($"[Bridge → Teams] Sending toggle mute");
                success = await _teamsController.ExecuteCommandAsync(TeamsCommand.ToggleMute);
                if (success)
                {
                    _teamsState.Muted = !_teamsState.Muted;
                    AddLog($"[Bridge] Mute toggled - Now {(_teamsState.Muted ? "Muted" : "Unmuted")}");
                    Console.WriteLine($"[Command] Toggle Mute - Now {(_teamsState.Muted ? "Muted" : "Unmuted")}");
                    // Persist toggle state
                    _settingsService.SaveToggleStates(_teamsState.Muted, _teamsState.CameraOff, _teamsState.HandRaised);
                }
                else
                {
                    AddLog($"[Bridge] ERROR: Toggle mute failed - Teams window not found or focus failed");
                }
                break;

            case "togglecamera":
                AddLog($"[Bridge → Teams] Sending toggle camera");
                success = await _teamsController.ExecuteCommandAsync(TeamsCommand.ToggleCamera);
                if (success)
                {
                    _teamsState.CameraOff = !_teamsState.CameraOff;
                    AddLog($"[Bridge] Camera toggled - Now {(_teamsState.CameraOff ? "Off" : "On")}");
                    Console.WriteLine($"[Command] Toggle Camera - Now {(_teamsState.CameraOff ? "Off" : "On")}");
                    // Persist toggle state
                    _settingsService.SaveToggleStates(_teamsState.Muted, _teamsState.CameraOff, _teamsState.HandRaised);
                }
                else
                {
                    AddLog($"[Bridge] ERROR: Toggle camera failed - Teams window not found or focus failed");
                }
                break;

            case "togglehand":
                AddLog($"[Bridge → Teams] Sending toggle hand");
                success = await _teamsController.ExecuteCommandAsync(TeamsCommand.ToggleHand);
                if (success)
                {
                    _teamsState.HandRaised = !_teamsState.HandRaised;
                    AddLog($"[Bridge] Hand toggled - Now {(_teamsState.HandRaised ? "Raised" : "Lowered")}");
                    Console.WriteLine($"[Command] Toggle Hand - Now {(_teamsState.HandRaised ? "Raised" : "Lowered")}");
                    // Persist toggle state
                    _settingsService.SaveToggleStates(_teamsState.Muted, _teamsState.CameraOff, _teamsState.HandRaised);
                }
                break;

            case "leavemeeting":
                AddLog($"[Bridge → Teams] Sending leave meeting");
                success = await _teamsController.ExecuteCommandAsync(TeamsCommand.LeaveMeeting);
                if (success)
                {
                    AddLog($"[Bridge] Leave meeting command sent");
                    Console.WriteLine($"[Command] Leave Meeting executed");
                    // Reset states after leaving
                    ResetToggleStates();
                }
                break;

            case "reaction":
                if (!string.IsNullOrEmpty(reaction))
                {
                    AddLog($"[Bridge → Teams] Sending reaction: {reaction}");
                    success = await _uiAutomationService.SendReactionAsync(reaction);
                    AddLog($"[Bridge] Reaction {reaction} - {(success ? "Success" : "Failed")}");
                    Console.WriteLine($"[Command] Reaction {reaction} - {(success ? "Success" : "Failed")}");
                }
                break;
        }

        if (!success)
        {
            AddLog($"[Bridge] Command {action} failed");
        }

        // Always broadcast state after a command
        BroadcastState();
    }

    private void OnSyncRequested(object? sender, EventArgs e)
    {
        AddLog($"[Client → Bridge] Sync state requested");
        Application.Current.Dispatcher.Invoke(() =>
        {
            CheckTeamsStatus();
            BroadcastState();
        });
    }

    private void OnClientIdentified(object? sender, ClientIdentifiedEventArgs e)
    {
        // The client kind is only known after the handshake, so refresh the summary.
        Application.Current.Dispatcher.Invoke(() =>
        {
            ClientSummary = _webSocketServer.GetClientSummary();
        });
    }

    private void OnClientCountChanged(object? sender, int count)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            var previousCount = ConnectedClients;
            ConnectedClients = count;
            ClientSummary = _webSocketServer.GetClientSummary();

            if (count > previousCount)
            {
                AddLog($"[Client] Connected - Total: {count}");
            }
            else if (count < previousCount)
            {
                AddLog($"[Client] Disconnected - Total: {count}");
            }

            // Send current state to newly connected clients immediately
            if (count > previousCount && count > 0)
            {
                AddLog($"[Bridge] Broadcasting current state to newly connected client");
                // Check Teams status to get fresh meeting state before broadcasting
                CheckTeamsStatus();
                BroadcastState();
            }
            else if (count > 0)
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

    private void AddLog(string message)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
            _logMessagesBuilder.AppendLine($"[{timestamp}] {message}");

            // Limit log size
            var lines = _logMessagesBuilder.ToString().Split('\n');
            if (lines.Length > MaxLogLines)
            {
                _logMessagesBuilder.Clear();
                foreach (var line in lines.Skip(lines.Length - MaxLogLines))
                {
                    _logMessagesBuilder.AppendLine(line);
                }
            }

            LogMessages = _logMessagesBuilder.ToString();
        });
    }

    private void ClearLog()
    {
        _logMessagesBuilder.Clear();
        LogMessages = string.Empty;
        AddLog($"[Bridge] Log cleared");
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
