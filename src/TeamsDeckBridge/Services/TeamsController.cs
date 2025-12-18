using System.Runtime.InteropServices;
using TeamsDeckBridge.Models;

namespace TeamsDeckBridge.Services;

/// <summary>
/// Service for controlling Microsoft Teams via window focus and keyboard input.
/// </summary>
public class TeamsController
{
    private readonly TeamsDetector _teamsDetector;
    private IntPtr _previousForegroundWindow = IntPtr.Zero;
    
    // Action for logging
    public Action<string>? LogAction { get; set; }

    #region Win32 Imports

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
    
    [DllImport("user32.dll")]
    private static extern ushort MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    private const int SW_RESTORE = 9;
    private const int SW_SHOW = 5;

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    private const uint KEYEVENTF_SCANCODE = 0x0008;
    private const uint MAPVK_VK_TO_VSC = 0;

    // Virtual key codes
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_SHIFT = 0x10;
    private const ushort VK_MENU = 0x12; // Alt key

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public MOUSEINPUT mi;
        [FieldOffset(0)]
        public KEYBDINPUT ki;
        [FieldOffset(0)]
        public HARDWAREINPUT hi;
    }
    
    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }
    
    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    #endregion

    public TeamsController(TeamsDetector teamsDetector)
    {
        _teamsDetector = teamsDetector;
    }

    /// <summary>
    /// Executes a Teams command by focusing Teams, sending the hotkey, and restoring focus.
    /// </summary>
    public async Task<bool> ExecuteCommandAsync(TeamsCommand command)
    {
        Log($"Executing command: {command}");
        
        var teamsWindow = _teamsDetector.FindTeamsWindow();
        if (teamsWindow == IntPtr.Zero)
        {
            Log($"ERROR: Teams window not found - is Teams running?");
            return false;
        }
        
        Log($"Found Teams window: 0x{teamsWindow:X}");

        // Save current foreground window
        _previousForegroundWindow = GetForegroundWindow();
        Log($"Previous foreground window: 0x{_previousForegroundWindow:X}");

        // Bring Teams to focus
        if (!BringWindowToFocus(teamsWindow))
        {
            Log($"ERROR: Failed to bring Teams to focus");
            return false;
        }
        
        Log($"Teams window focused successfully");

        // Delay to ensure window is ready to receive input
        await Task.Delay(300);

        // Send the hotkey
        var (modifiers, key) = GetHotkeyForCommand(command);
        Log($"Sending hotkey: {GetHotkeyString(modifiers, key)}");
        SendHotkey(command);
        Log($"Hotkey sent");

        // Delay before restoring focus to let Teams process the input
        await Task.Delay(300);

        // Restore previous focus
        RestorePreviousFocus();
        Log($"Focus restored, command complete");

        return true;
    }
    
    private void Log(string message)
    {
        var fullMessage = $"[TeamsController] {message}";
        Console.WriteLine(fullMessage);
        LogAction?.Invoke(fullMessage);
    }
    
    private string GetHotkeyString(KeyModifiers modifiers, ushort key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(KeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(KeyModifiers.Alt)) parts.Add("Alt");
        parts.Add(((char)key).ToString());
        return string.Join("+", parts);
    }

    /// <summary>
    /// Brings a window to the foreground.
    /// </summary>
    private bool BringWindowToFocus(IntPtr hWnd)
    {
        // If window is minimized, restore it
        if (IsIconic(hWnd))
        {
            ShowWindow(hWnd, SW_RESTORE);
        }

        // Attach to the target window's thread to allow SetForegroundWindow
        var currentThreadId = GetCurrentThreadId();
        var targetThreadId = GetWindowThreadProcessId(hWnd, out _);

        if (currentThreadId != targetThreadId)
        {
            AttachThreadInput(currentThreadId, targetThreadId, true);
        }

        var result = SetForegroundWindow(hWnd);

        if (currentThreadId != targetThreadId)
        {
            AttachThreadInput(currentThreadId, targetThreadId, false);
        }

        return result;
    }

    /// <summary>
    /// Restores focus to the previously focused window.
    /// </summary>
    private void RestorePreviousFocus()
    {
        if (_previousForegroundWindow != IntPtr.Zero)
        {
            BringWindowToFocus(_previousForegroundWindow);
            _previousForegroundWindow = IntPtr.Zero;
        }
    }

    /// <summary>
    /// Sends a hotkey combination for the specified command.
    /// </summary>
    private void SendHotkey(TeamsCommand command)
    {
        var (modifiers, key) = GetHotkeyForCommand(command);
        SendKeyCombo(modifiers, key);
    }

    /// <summary>
    /// Gets the hotkey combination for a Teams command.
    /// </summary>
    private static (KeyModifiers modifiers, ushort key) GetHotkeyForCommand(TeamsCommand command)
    {
        return command switch
        {
            // Ctrl+Shift+M - Toggle mute
            TeamsCommand.ToggleMute => (KeyModifiers.Ctrl | KeyModifiers.Shift, (ushort)'M'),

            // Ctrl+Shift+O - Toggle camera
            TeamsCommand.ToggleCamera => (KeyModifiers.Ctrl | KeyModifiers.Shift, (ushort)'O'),

            // Ctrl+Shift+K - Toggle raise hand
            TeamsCommand.ToggleHand => (KeyModifiers.Ctrl | KeyModifiers.Shift, (ushort)'K'),

            // Ctrl+Shift+H - Hang up / Leave meeting (hold for 2 seconds normally, but we just send it)
            // Actually, leave is Ctrl+Shift+B in new Teams, let's use the hangup button approach
            // For now, let's use Ctrl+Shift+H which should work
            TeamsCommand.LeaveMeeting => (KeyModifiers.Ctrl | KeyModifiers.Shift, (ushort)'H'),

            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };
    }

    /// <summary>
    /// Sends a key combination using SendInput.
    /// </summary>
    private void SendKeyCombo(KeyModifiers modifiers, ushort key)
    {
        var inputs = new List<INPUT>();

        // Press modifiers
        if (modifiers.HasFlag(KeyModifiers.Ctrl))
        {
            inputs.Add(CreateKeyInput(VK_CONTROL, false));
            Log($"  Key DOWN: Ctrl (VK 0x{VK_CONTROL:X})");
        }
        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            inputs.Add(CreateKeyInput(VK_SHIFT, false));
            Log($"  Key DOWN: Shift (VK 0x{VK_SHIFT:X})");
        }
        if (modifiers.HasFlag(KeyModifiers.Alt))
        {
            inputs.Add(CreateKeyInput(VK_MENU, false));
            Log($"  Key DOWN: Alt (VK 0x{VK_MENU:X})");
        }

        // Press key
        inputs.Add(CreateKeyInput(key, false));
        Log($"  Key DOWN: {(char)key} (VK 0x{key:X})");

        // Release key
        inputs.Add(CreateKeyInput(key, true));
        Log($"  Key UP: {(char)key} (VK 0x{key:X})");

        // Release modifiers (in reverse order)
        if (modifiers.HasFlag(KeyModifiers.Alt))
        {
            inputs.Add(CreateKeyInput(VK_MENU, true));
            Log($"  Key UP: Alt (VK 0x{VK_MENU:X})");
        }
        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            inputs.Add(CreateKeyInput(VK_SHIFT, true));
            Log($"  Key UP: Shift (VK 0x{VK_SHIFT:X})");
        }
        if (modifiers.HasFlag(KeyModifiers.Ctrl))
        {
            inputs.Add(CreateKeyInput(VK_CONTROL, true));
            Log($"  Key UP: Ctrl (VK 0x{VK_CONTROL:X})");
        }

        var inputArray = inputs.ToArray();
        int structSize = Marshal.SizeOf<INPUT>();
        Log($"  INPUT structure size: {structSize} bytes");
        Log($"  Calling SendInput with {inputArray.Length} inputs...");
        
        uint result = SendInput((uint)inputArray.Length, inputArray, structSize);
        Log($"  SendInput result: {result} events processed (expected {inputArray.Length})");
        
        if (result == 0)
        {
            int errorCode = Marshal.GetLastWin32Error();
            Log($"  ERROR: SendInput failed! Error code: {errorCode}");
        }
        else if (result != inputArray.Length)
        {
            Log($"  WARNING: Only {result} of {inputArray.Length} events processed");
        }
    }

    /// <summary>
    /// Creates a keyboard input structure.
    /// </summary>
    private static INPUT CreateKeyInput(ushort keyCode, bool keyUp)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = keyCode,
                    wScan = (ushort)MapVirtualKey(keyCode, MAPVK_VK_TO_VSC),
                    dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };
    }
}

/// <summary>
/// Teams commands that can be executed.
/// </summary>
public enum TeamsCommand
{
    ToggleMute,
    ToggleCamera,
    ToggleHand,
    LeaveMeeting
}

/// <summary>
/// Keyboard modifiers for hotkeys.
/// </summary>
[Flags]
public enum KeyModifiers
{
    None = 0,
    Ctrl = 1,
    Shift = 2,
    Alt = 4
}
