namespace TeamsDeckBridge.Models;

/// <summary>
/// Application settings that are persisted to disk.
/// </summary>
public class AppSettings
{
    /// <summary>
    /// The version of Microsoft Teams to target.
    /// </summary>
    public TeamsVersion TeamsVersion { get; set; } = TeamsVersion.New;

    /// <summary>
    /// The port for the WebSocket server to listen on.
    /// </summary>
    public int WebSocketPort { get; set; } = 5123;

    /// <summary>
    /// Whether to start the application when Windows starts.
    /// </summary>
    public bool AutoStartWithWindows { get; set; } = true;

    /// <summary>
    /// Whether to start the application minimized to the system tray.
    /// </summary>
    public bool StartMinimized { get; set; } = true;

    /// <summary>
    /// Last known muted state (persisted for bridge restarts).
    /// </summary>
    public bool LastKnownMuted { get; set; } = false;

    /// <summary>
    /// Last known camera off state (persisted for bridge restarts).
    /// Defaults to true because Teams joins meetings with the camera off.
    /// </summary>
    public bool LastKnownCameraOff { get; set; } = true;

    /// <summary>
    /// Last known hand raised state (persisted for bridge restarts).
    /// </summary>
    public bool LastKnownHandRaised { get; set; } = false;

    /// <summary>
    /// Timestamp when toggle states were last saved.
    /// </summary>
    public DateTime? ToggleStatesLastSaved { get; set; }

    /// <summary>
    /// Shared token that clients present in their "hello" message.
    /// Generated automatically on first load if empty.
    /// </summary>
    public string AuthToken { get; set; } = string.Empty;

    /// <summary>
    /// Whether clients must present a valid token before commands are accepted.
    /// Defaults to false so existing clients keep working without configuration.
    /// </summary>
    public bool RequireToken { get; set; } = false;
}

/// <summary>
/// The version of Microsoft Teams being used.
/// </summary>
public enum TeamsVersion
{
    /// <summary>
    /// New Microsoft Teams (ms-teams.exe)
    /// </summary>
    New,

    /// <summary>
    /// Classic Microsoft Teams (Teams.exe)
    /// </summary>
    Classic
}
