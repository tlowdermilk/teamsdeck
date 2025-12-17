# TeamsDeck - AI Agent Context

This document provides context and instructions for AI agents continuing development on the TeamsDeck project.

## Project Overview

**TeamsDeck** is a bridge application that enables Elgato Stream Deck to control Microsoft Teams. It works around the deprecation of Microsoft Teams' client-side API by using keyboard shortcuts and UI automation.

### Architecture

```
┌─────────────────────────┐     WebSocket      ┌────────────────────────┐
│   Stream Deck Plugin    │◄──────────────────►│   TeamsDeck Bridge     │
│   (Node.js/TypeScript)  │   localhost:5123   │   (C# WPF .NET 8)      │
└─────────────────────────┘                    └───────────┬────────────┘
                                                           │
                                                Win32 API  │  UI Automation
                                                SendInput  │
                                                           ▼
                                               ┌────────────────────────┐
                                               │   Microsoft Teams      │
                                               └────────────────────────┘
```

### How It Works

1. User presses a button on Stream Deck
2. Stream Deck plugin sends a WebSocket command to the C# bridge
3. Bridge saves the current foreground window
4. Bridge brings Microsoft Teams to focus
5. Bridge sends the appropriate keyboard shortcut via SendInput
6. Bridge restores focus to the original window
7. Bridge broadcasts updated state to all connected Stream Deck plugins

## Project Structure

```
Q:/Projects/teamsdeck/
├── AGENTS.md                      # This file
├── src/
│   └── TeamsDeckBridge/           # C# WPF Application
│       ├── Models/
│       │   ├── AppSettings.cs     # User settings (Teams version, port, auto-start)
│       │   ├── TeamsState.cs      # Current Teams state (muted, camera, hand, etc.)
│       │   └── WebSocketMessages.cs # WebSocket message DTOs
│       ├── Services/
│       │   ├── SettingsService.cs      # Load/save settings to %AppData%
│       │   ├── TeamsController.cs      # Window focus + SendInput for hotkeys
│       │   ├── TeamsDetector.cs        # Find Teams window, detect meetings
│       │   ├── UIAutomationService.cs  # UI Automation for reactions
│       │   └── WebSocketServerService.cs # Fleck WebSocket server
│       ├── ViewModels/
│       │   └── MainViewModel.cs   # MVVM view model, orchestrates services
│       ├── App.xaml(.cs)          # Application entry, single-instance mutex
│       ├── MainWindow.xaml(.cs)   # Settings UI + system tray
│       └── TeamsDeckBridge.csproj
│
└── streamdeck-plugin/             # Stream Deck Plugin
    ├── src/
    │   ├── actions/
    │   │   ├── toggle-mute.ts     # Mute microphone action
    │   │   ├── toggle-camera.ts   # Toggle camera action
    │   │   ├── toggle-hand.ts     # Raise/lower hand action
    │   │   ├── leave-meeting.ts   # Leave meeting action
    │   │   └── reaction.ts        # Send reaction action
    │   ├── services/
    │   │   └── bridge-client.ts   # WebSocket client with auto-reconnect
    │   └── plugin.ts              # Plugin entry point
    ├── com.milkplanet.teamsdeck.sdPlugin/
    │   ├── manifest.json          # Plugin manifest (actions, icons, metadata)
    │   ├── bin/plugin.js          # Built plugin output
    │   ├── imgs/                   # SVG icons for actions
    │   └── ui/
    │       └── reaction-pi.html   # Property Inspector for reaction selection
    ├── package.json
    ├── tsconfig.json
    └── rollup.config.mjs
```

## Component Details

### C# Bridge Application

**Framework:** .NET 8, WPF
**Key Dependencies:**
- `Fleck` - WebSocket server
- `Hardcodet.NotifyIcon.Wpf` - System tray icon

**Key Classes:**

| Class | Purpose |
|-------|---------|
| `MainViewModel` | Orchestrates all services, handles commands, manages state |
| `TeamsDetector` | Finds Teams windows by process name, detects meeting state |
| `TeamsController` | Brings windows to focus, sends keyboard input via Win32 |
| `WebSocketServerService` | Listens on port 5123, broadcasts state updates |
| `UIAutomationService` | Clicks reaction buttons via UI Automation (fragile) |
| `SettingsService` | Persists settings to `%AppData%/TeamsDeck/settings.json` |

**Teams Hotkeys Used:**
| Action | Hotkey |
|--------|--------|
| Toggle Mute | Ctrl+Shift+M |
| Toggle Camera | Ctrl+Shift+O |
| Toggle Hand | Ctrl+Shift+K |
| Leave Meeting | Ctrl+Shift+H |

### Stream Deck Plugin

**Framework:** Node.js 20+, TypeScript
**SDK:** `@elgato/streamdeck` v0.3.0

**Key Files:**

| File | Purpose |
|------|---------|
| `plugin.ts` | Entry point, registers actions, connects to bridge |
| `bridge-client.ts` | WebSocket client singleton with auto-reconnect |
| `toggle-*.ts` | Action classes for toggle buttons (mute, camera, hand) |
| `leave-meeting.ts` | Leave meeting action |
| `reaction.ts` | Reaction action with settings for reaction type |

**Plugin ID:** `com.milkplanet.teamsdeck`

## WebSocket Protocol

**Port:** 5123 (configurable in bridge settings)

### Messages: Plugin → Bridge

```json
// Toggle commands
{ "type": "command", "action": "toggleMute" }
{ "type": "command", "action": "toggleCamera" }
{ "type": "command", "action": "toggleHand" }
{ "type": "command", "action": "leaveMeeting" }

// Reaction command
{ "type": "command", "action": "reaction", "reaction": "like" }
// reaction values: "like", "love", "applause", "laugh", "surprised"

// Request state sync
{ "type": "sync" }
```

### Messages: Bridge → Plugin

```json
{
  "type": "state",
  "muted": false,
  "cameraOff": false,
  "handRaised": false,
  "teamsRunning": true,
  "inMeeting": true
}
```

## State Management

The bridge uses **optimistic state tracking**:
- When a toggle command is received, the state is flipped locally
- The new state is broadcast to all connected clients
- If the user toggles directly in Teams, state can desync

**Sync Mechanism:**
- Users can click "Sync State" in the bridge UI to reset toggle states
- State resets automatically when leaving a meeting

## Known Limitations & Issues

### Critical Limitations

1. **State Desync** - If user clicks mute/camera/hand directly in Teams, the plugin state won't update. Mitigation: "Sync State" button.

2. **Reactions via UI Automation** - The `UIAutomationService` is fragile and may break with Teams updates. It searches for buttons by name which varies by language/version.

3. **Focus Stealing** - Windows may prevent `SetForegroundWindow` from working in some scenarios. The code uses `AttachThreadInput` to work around this.

4. **Teams Window Detection** - Meeting detection relies on window title patterns which may not be reliable for all meeting types.

### Minor Issues

- No application icon files created yet (placeholder needed)
- Property Inspector uses external Elgato CSS (should be bundled)
- No logging to file in bridge application

## Development Commands

### C# Bridge
```bash
cd src/TeamsDeckBridge
dotnet restore        # Restore packages
dotnet build          # Build
dotnet run            # Run
dotnet publish -c Release -r win-x64 --self-contained  # Publish
```

### Stream Deck Plugin
```bash
cd streamdeck-plugin
npm install           # Install dependencies
npm run build         # Build plugin
npm run watch         # Build with watch mode

# Link plugin for development (requires @elgato/cli)
streamdeck link com.milkplanet.teamsdeck.sdPlugin

# Or manually copy to:
# %APPDATA%\Elgato\StreamDeck\Plugins\com.milkplanet.teamsdeck.sdPlugin
```

## Future Improvements

### High Priority

1. **Proper State Detection** - Use UI Automation or window inspection to read actual mute/camera state from Teams instead of optimistic tracking.

2. **Error Handling** - Add proper error notifications when Teams isn't running or commands fail.

3. **Application Icons** - Create proper .ico files for the bridge app and tray icon states (normal, warning, error).

### Medium Priority

4. **Meeting Detection Improvements** - Better heuristics for detecting when user is in a meeting vs. just has Teams open.

5. **Multi-Monitor Support** - Test and handle scenarios where Teams is on a different monitor.

6. **Localization** - UI Automation button names vary by language; need to handle this for reactions.

7. **Logging** - Add file logging for debugging issues in production.

### Low Priority

8. **Installer** - Create MSI/MSIX installer for the bridge application.

9. **Auto-Update** - Check for updates mechanism.

10. **Additional Actions** - Screen share toggle, chat open, etc.

## Testing Notes

### Manual Testing Checklist

- [ ] Bridge starts and shows in system tray
- [ ] Bridge detects Teams running/not running
- [ ] Bridge detects meeting state
- [ ] Stream Deck plugin connects to bridge
- [ ] Mute toggle works and updates button state
- [ ] Camera toggle works and updates button state
- [ ] Hand raise works and updates button state
- [ ] Leave meeting works
- [ ] Reactions work (if UI Automation succeeds)
- [ ] Focus returns to original window after command
- [ ] Settings persist across restarts
- [ ] Auto-start with Windows works
- [ ] Plugin reconnects after bridge restart

### Testing with Teams

To test without an actual meeting:
1. Start a "Meet Now" instant meeting in Teams
2. Test all toggle functions
3. Verify state syncs when leaving meeting

## Configuration Files

### Bridge Settings Location
`%AppData%/TeamsDeck/settings.json`

```json
{
  "teamsVersion": "New",
  "webSocketPort": 5123,
  "autoStartWithWindows": true,
  "startMinimized": true
}
```

### Plugin Manifest Key Sections

The manifest at `com.milkplanet.teamsdeck.sdPlugin/manifest.json` defines:
- Plugin metadata (name, version, author)
- Actions with their UUIDs, icons, and states
- Node.js version requirement
- Supported OS (Windows only)

## Code Patterns

### Adding a New Action

1. **C# Bridge:**
   - Add new command case in `MainViewModel.HandleCommandAsync()`
   - If it needs a hotkey, add to `TeamsController.GetHotkeyForCommand()`
   - If it tracks state, add property to `TeamsState` and `StateMessage`

2. **Stream Deck Plugin:**
   - Create new action file in `src/actions/`
   - Register in `src/plugin.ts`
   - Add to `manifest.json` Actions array
   - Create icon SVGs in `imgs/`

### WebSocket Message Flow

```
Plugin                    Bridge                     Teams
  │                         │                          │
  │──"toggleMute"──────────►│                          │
  │                         │───SetForegroundWindow───►│
  │                         │───SendInput(Ctrl+Shift+M)│
  │                         │───RestoreFocus──────────►│
  │                         │                          │
  │◄──state{muted:true}─────│                          │
  │                         │                          │
```

## Contact & Resources

- **Stream Deck SDK Docs:** https://docs.elgato.com/streamdeck/sdk/
- **Teams Keyboard Shortcuts:** https://support.microsoft.com/en-us/office/keyboard-shortcuts-for-microsoft-teams
- **Fleck WebSocket:** https://github.com/statianzo/Fleck
- **Hardcodet NotifyIcon:** https://github.com/hardcodet/wpf-notifyicon
