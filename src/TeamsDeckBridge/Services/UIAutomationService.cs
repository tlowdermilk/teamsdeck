using System.Windows.Automation;
using TeamsDeckBridge.Models;

namespace TeamsDeckBridge.Services;

/// <summary>
/// Service for interacting with Teams UI via UI Automation.
/// Used for features like reactions that don't have keyboard shortcuts.
/// </summary>
public class UIAutomationService
{
    private readonly TeamsDetector _teamsDetector;

    // Reaction button names (may vary between Teams versions and languages)
    private static readonly Dictionary<string, string[]> ReactionNames = new()
    {
        ["like"] = ["Like", "Thumbs up", "like"],
        ["love"] = ["Love", "Heart", "love"],
        ["applause"] = ["Applause", "Clapping", "applause"],
        ["laugh"] = ["Laugh", "Laughing", "laugh"],
        ["surprised"] = ["Surprised", "Wow", "surprised"]
    };

    public UIAutomationService(TeamsDetector teamsDetector)
    {
        _teamsDetector = teamsDetector;
    }

    /// <summary>
    /// Sends a reaction in Teams via UI Automation.
    /// This is experimental and may break with Teams updates.
    /// </summary>
    public async Task<bool> SendReactionAsync(string reactionType)
    {
        var teamsWindow = _teamsDetector.FindTeamsWindow();
        if (teamsWindow == IntPtr.Zero)
            return false;

        try
        {
            var automationElement = AutomationElement.FromHandle(teamsWindow);
            if (automationElement == null)
                return false;

            // First, try to find and click the reactions button to open the reaction picker
            var reactionsButton = FindReactionsButton(automationElement);
            if (reactionsButton != null)
            {
                if (!ClickElement(reactionsButton))
                    return false;

                // Wait for reaction picker to appear
                await Task.Delay(200);

                // Find and click the specific reaction
                var reactionButton = FindReactionButton(automationElement, reactionType);
                if (reactionButton != null)
                {
                    return ClickElement(reactionButton);
                }
            }

            // Alternative: Try to find reaction buttons directly (some Teams layouts show them directly)
            var directReactionButton = FindReactionButton(automationElement, reactionType);
            if (directReactionButton != null)
            {
                return ClickElement(directReactionButton);
            }

            return false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"UI Automation error: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Finds the reactions button in the Teams meeting controls.
    /// </summary>
    private AutomationElement? FindReactionsButton(AutomationElement root)
    {
        try
        {
            // Look for button with "React" or "Reactions" in the name
            var condition = new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new OrCondition(
                    new PropertyCondition(AutomationElement.NameProperty, "React"),
                    new PropertyCondition(AutomationElement.NameProperty, "Reactions"),
                    new PropertyCondition(AutomationElement.NameProperty, "react"),
                    new PropertyCondition(AutomationElement.AutomationIdProperty, "reactions-button")
                )
            );

            return root.FindFirst(TreeScope.Descendants, condition);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Finds a specific reaction button.
    /// </summary>
    private AutomationElement? FindReactionButton(AutomationElement root, string reactionType)
    {
        try
        {
            if (!ReactionNames.TryGetValue(reactionType.ToLowerInvariant(), out var possibleNames))
                return null;

            var conditions = possibleNames
                .Select(name => new PropertyCondition(AutomationElement.NameProperty, name))
                .ToArray();

            var condition = new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new OrCondition(conditions)
            );

            return root.FindFirst(TreeScope.Descendants, condition);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Clicks a UI Automation element using the Invoke pattern.
    /// </summary>
    private bool ClickElement(AutomationElement element)
    {
        try
        {
            if (element.TryGetCurrentPattern(InvokePattern.Pattern, out var pattern))
            {
                ((InvokePattern)pattern).Invoke();
                return true;
            }

            // Fallback: Try to use the element's clickable point
            if (element.TryGetClickablePoint(out var point))
            {
                // Use mouse click simulation
                SetCursorPos((int)point.X, (int)point.Y);
                mouse_event(MOUSEEVENTF_LEFTDOWN | MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    #region Win32 Imports for mouse simulation

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetCursorPos(int X, int Y);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, int dwExtraInfo);

    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;

    #endregion
}
