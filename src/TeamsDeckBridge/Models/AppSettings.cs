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
