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
    public Action<string>? LogAction { get; set; }

    private void Log(string message)
    {
        var fullMessage = $"[TeamsDetector] {message}";
        Console.WriteLine(fullMessage);
        LogAction?.Invoke(fullMessage);
    }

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
        {
            Log($"ERROR: No Teams processes found (looking for '{TeamsProcessName}'");
            return IntPtr.Zero;
        }

        Log($"Found {teamsProcessIds.Count} Teams process(es), enumerating windows...");
        int windowCount = 0;
        int teamsWindowCount = 0;

        EnumWindows((hWnd, lParam) =>
        {
            if (!IsWindowVisible(hWnd))
                return true;

            GetWindowThreadProcessId(hWnd, out uint processId);

            if (!teamsProcessIds.Contains(processId))
                return true;

            var title = GetWindowTitle(hWnd);
            teamsWindowCount++;
            Log($"  Teams window #{teamsWindowCount}: \"{title}\"");

            // Look for the main Teams window
            // New Teams: Window title contains "Microsoft Teams" or just shows meeting name
            // Classic Teams: Window title contains "Microsoft Teams"
            if (IsTeamsMainWindow(title))
            {
                Log($"  ✓ MATCH: This is the main Teams window (hWnd: 0x{hWnd.ToString("X")}");
                teamsWindow = hWnd;
                return false; // Stop enumeration
            }
            else
            {
                Log($"  ✗ Not main window (doesn't match pattern)");
            }

            return true;
        }, IntPtr.Zero);

        if (teamsWindow == IntPtr.Zero)
        {
            Log($"ERROR: No main Teams window found after checking {teamsWindowCount} Teams windows");
        }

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

        var lowerTitle = title.ToLowerInvariant();
        
        // Main idle window
        if (lowerTitle == "microsoft teams")
            return true;
        
        // When in a meeting, the meeting window is the target for keyboard shortcuts
        // Meeting window format: "Meeting Name | Microsoft Teams"
        // We want meeting windows, but NOT navigation windows like "Chat | ..."
        if (lowerTitle.EndsWith("| microsoft teams"))
        {
            // Exclude navigation/list windows
            if (lowerTitle.StartsWith("chat |") ||
                lowerTitle.StartsWith("calendar |") ||
                lowerTitle.StartsWith("activity |") ||
                lowerTitle.StartsWith("teams |") ||
                lowerTitle.StartsWith("calls |") ||
                lowerTitle.StartsWith("files |"))
            {
                return false;
            }
            
            // This is a meeting, call, or content window - accept it
            return true;
        }

        return false;
    }

    /// <summary>
    /// Determines if a window title indicates an active meeting.
    /// </summary>
    private static bool IsMeetingWindow(string title)
    {
        if (string.IsNullOrEmpty(title))
            return false;

        var lowerTitle = title.ToLowerInvariant();

        // Exclude the main chat/activity window - this is NOT a meeting
        if (lowerTitle == "microsoft teams")
            return false;

        // Exclude chat windows - they have format "Chat | Microsoft Teams"
        if (lowerTitle.StartsWith("chat |"))
            return false;
            
        // Exclude calendar, activity, and other non-meeting windows
        if (lowerTitle.StartsWith("calendar |") ||
            lowerTitle.StartsWith("activity |") ||
            lowerTitle.StartsWith("teams |") ||
            lowerTitle.StartsWith("calls |") ||
            lowerTitle.StartsWith("files |"))
            return false;

        // Meeting windows in New Teams typically have these patterns:
        // - "Meeting Name | Microsoft Teams" (when in an actual meeting)
        // - Contains "meeting" in the title
        // - Contains "call" but not "calls |"
        // - "Name is presenting" (screen share)
        
        // Check for explicit meeting indicators
        if (lowerTitle.Contains("meeting"))
            return true;
            
        if (lowerTitle.Contains("is presenting"))
            return true;

        // A call window (not the calls list)
        if (lowerTitle.Contains("call with") || 
            lowerTitle.Contains("calling"))
            return true;

        // Check for meeting window pattern: "Something | Microsoft Teams" 
        // where "Something" is not a known non-meeting prefix
        // This is less reliable so we'll be more conservative
        if (lowerTitle.EndsWith("| microsoft teams"))
        {
            // Extract the prefix part
            var prefix = lowerTitle.Replace("| microsoft teams", "").Trim();
            
            // If it's a person's name or meeting title (not a navigation item)
            // This typically means we're in a call/meeting with them
            // However, we can't reliably detect this, so skip this heuristic
        }

        return false;
    }
}
