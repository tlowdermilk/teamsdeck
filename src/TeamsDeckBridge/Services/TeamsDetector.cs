using System.Diagnostics;
using System.Runtime.InteropServices;
using TeamsDeckBridge.Models;

namespace TeamsDeckBridge.Services;

/// <summary>
/// Service for detecting Microsoft Teams windows and state.
/// </summary>
public class TeamsDetector
{
    private TeamsVersion _teamsVersion = TeamsVersion.New;

    [DllImport("user32.dll")]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    /// <summary>
    /// Sets the Teams version to detect.
    /// </summary>
    public void SetTeamsVersion(TeamsVersion version)
    {
        _teamsVersion = version;
    }

    /// <summary>
    /// Gets the process name for the current Teams version.
    /// </summary>
    private string TeamsProcessName => _teamsVersion switch
    {
        TeamsVersion.New => "ms-teams",
        TeamsVersion.Classic => "Teams",
        _ => "ms-teams"
    };

    /// <summary>
    /// Checks if Microsoft Teams is running.
    /// </summary>
    public bool IsTeamsRunning()
    {
        var processes = Process.GetProcessesByName(TeamsProcessName);
        return processes.Length > 0;
    }

    /// <summary>
    /// Finds the main Teams window handle.
    /// </summary>
    public IntPtr FindTeamsWindow()
    {
        IntPtr teamsWindow = IntPtr.Zero;
        var teamsProcessIds = GetTeamsProcessIds();

        if (teamsProcessIds.Count == 0)
            return IntPtr.Zero;

        EnumWindows((hWnd, lParam) =>
        {
            if (!IsWindowVisible(hWnd))
                return true;

            GetWindowThreadProcessId(hWnd, out uint processId);

            if (!teamsProcessIds.Contains(processId))
                return true;

            var title = GetWindowTitle(hWnd);

            // Look for the main Teams window
            // New Teams: Window title contains "Microsoft Teams" or just shows meeting name
            // Classic Teams: Window title contains "Microsoft Teams"
            if (IsTeamsMainWindow(title))
            {
                teamsWindow = hWnd;
                return false; // Stop enumeration
            }

            return true;
        }, IntPtr.Zero);

        return teamsWindow;
    }

    /// <summary>
    /// Detects if Teams is currently in a meeting.
    /// </summary>
    public bool IsInMeeting()
    {
        var teamsProcessIds = GetTeamsProcessIds();

        if (teamsProcessIds.Count == 0)
            return false;

        bool inMeeting = false;

        EnumWindows((hWnd, lParam) =>
        {
            if (!IsWindowVisible(hWnd))
                return true;

            GetWindowThreadProcessId(hWnd, out uint processId);

            if (!teamsProcessIds.Contains(processId))
                return true;

            var title = GetWindowTitle(hWnd);

            // Meeting indicators in window titles
            if (IsMeetingWindow(title))
            {
                inMeeting = true;
                return false;
            }

            return true;
        }, IntPtr.Zero);

        return inMeeting;
    }

    /// <summary>
    /// Gets all process IDs for Teams processes.
    /// </summary>
    private HashSet<uint> GetTeamsProcessIds()
    {
        var processes = Process.GetProcessesByName(TeamsProcessName);
        return processes.Select(p => (uint)p.Id).ToHashSet();
    }

    /// <summary>
    /// Gets the window title for a window handle.
    /// </summary>
    private static string GetWindowTitle(IntPtr hWnd)
    {
        int length = GetWindowTextLength(hWnd);
        if (length == 0)
            return string.Empty;

        var sb = new System.Text.StringBuilder(length + 1);
        GetWindowText(hWnd, sb, sb.Capacity);
        return sb.ToString();
    }

    /// <summary>
    /// Determines if a window title indicates the main Teams window.
    /// </summary>
    private bool IsTeamsMainWindow(string title)
    {
        if (string.IsNullOrEmpty(title))
            return false;

        // Common patterns for Teams main window
        return title.Contains("Microsoft Teams", StringComparison.OrdinalIgnoreCase) ||
               title.Contains("Teams", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Determines if a window title indicates an active meeting.
    /// </summary>
    private static bool IsMeetingWindow(string title)
    {
        if (string.IsNullOrEmpty(title))
            return false;

        // Meeting windows typically have specific patterns
        // - "Meeting with..." or just participant names
        // - Contains "| Microsoft Teams" suffix during meetings
        // - Call windows show caller name
        var lowerTitle = title.ToLowerInvariant();

        // Exclude the main chat/activity window
        if (lowerTitle == "microsoft teams")
            return false;

        // Look for meeting indicators
        return lowerTitle.Contains("meeting") ||
               lowerTitle.Contains("call") ||
               (lowerTitle.Contains("| microsoft teams") && !lowerTitle.StartsWith("chat")) ||
               lowerTitle.Contains("is presenting");
    }
}
