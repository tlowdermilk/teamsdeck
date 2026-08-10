# TeamsDeck - AI Agent Context

This document provides context and instructions for AI agents continuing development on the TeamsDeck project.

## Project Overview

**TeamsDeck** is a bridge application that enables Elgato Stream Deck and Bitfocus Companion to control Microsoft Teams. It works around the deprecation of Microsoft Teams' client-side API by using keyboard shortcuts and UI automation.

### Architecture

The bridge is the hub: it is the only component that touches Teams. Clients are interchangeable thin shells speaking one WebSocket protocol, and the server is multi-client, so any number can be connected at once.

```
┌─────────────────────────┐
│   Stream Deck Plugin    │──┐
│   (Node.js/TypeScript)  │  │   WebSocket      ┌────────────────────────┐
└─────────────────────────┘  ├─────────────────►│   TeamsDeck Bridge     │
┌─────────────────────────┐  │  127.0.0.1:5123  │   (C# WPF .NET 8)      │
│   Companion Module      │──┘                  └───────────┬────────────┘
│   (Node.js/TypeScript)  │◄─── state broadcast ────────────┤
└─────────────────────────┘                                 │
                                                 Win32 API  │  UI Automation
                                                 SendInput  │
                                                            ▼
                                                ┌────────────────────────┐
                                                │   Microsoft Teams      │
                                                └────────────────────────┘
```

### How It Works

1. User presses a button on a Stream Deck or a Companion surface
2. The client sends a WebSocket command to the C# bridge
3. Bridge saves the current foreground window
4. Bridge brings Microsoft Teams to focus
5. Bridge sends the appropriate keyboard shortcut via SendInput
6. Bridge restores focus to the original window
7. Bridge broadcasts updated state to **all** connected clients, so a command from one surface updates every other

## Project Structure

```
teamsdeck/
├── AGENTS.md                      # This file
├── src/
│   └── TeamsDeckBridge/           # C# WPF Application
│       ├── Models/
│       │   ├── AppSettings.cs     # User settings (Teams version, port, token, auto-start)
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
│       ├── MainWindow.xaml(.cs)   # Status/Settings/Log tabs + system tray
│       ├── Resources/             # Tray + window icons
│       └── TeamsDeckBridge.csproj
│
├── companion-module-milkplanet-teamsdeck/  # Bitfocus Companion Module
│   ├── companion/
│   │   ├── manifest.json          # Module id, runtime, apiVersion, entrypoint
│   │   └── HELP.md                # Rendered inside Companion's UI
│   ├── tools/
│   │   ├── generate-icons.mjs     # Draws glyphs + renders reaction frames -> src/icons.ts
│   │   └── emoji-src/             # Cached Noto Emoji PNGs (Apache-2.0) + ATTRIBUTION.md
│   ├── src/
│   │   ├── main.ts                # InstanceBase subclass + runEntrypoint + frame timer
│   │   ├── config.ts              # host / port / token config fields
│   │   ├── bridge-client.ts       # WebSocket client (hello handshake, infinite retry)
│   │   ├── actions.ts             # Also the single source of REACTIONS
│   │   ├── feedbacks.ts           # Boolean feedbacks + FEEDBACK_IDS + animated reactionIcon
│   │   ├── icons.ts               # GENERATED - base64 PNGs; do not hand-edit
│   │   ├── variables.ts
│   │   ├── presets.ts             # Drag-and-drop buttons, pre-wired to feedbacks
│   │   └── upgrades.ts            # Config migrations (empty)
│   ├── package.json
│   └── tsconfig.json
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
| `WebSocketServerService` | Listens on 127.0.0.1:5123, tracks clients, broadcasts state |
| `ClientInfo` | Per-connection kind/name/auth state, populated by the `hello` handshake |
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

### Companion Module

**Framework:** Node.js 20+, TypeScript
**SDK:** `@companion-module/base` **1.x** (pinned `~1.14.1`)

⚠️ **Do not upgrade to `@companion-module/base` 2.x.** npm's `latest` tag is 2.x, but Companion loads modules by `runtime.apiVersion`, and installed Companion releases (including v5.0) only run 1.x modules. The 2.x API also differs materially — a typed `ModuleSchema` generic on `InstanceBase` and a two-argument `setPresetDefinitions(structure, presets)`. This module uses the 1.x forms: untyped `InstanceBase<TConfig>`, single-argument `setPresetDefinitions(presets)`, and `runEntrypoint(TeamsDeckInstance, UpgradeScripts)` at the bottom of `main.ts`. Note the package version and `runtime.apiVersion` are separate numbering schemes.

**Key Files:**

| File | Purpose |
|------|---------|
| `main.ts` | `TeamsDeckInstance`, lifecycle, status mapping, `runEntrypoint` |
| `bridge-client.ts` | WebSocket client: `hello` handshake, unbounded exponential-backoff retry |
| `actions.ts` | Action definitions, and the canonical `REACTIONS` list |
| `feedbacks.ts` | Boolean feedbacks, plus `FEEDBACK_IDS` used by `checkFeedbacks`, plus the advanced `reactionIcon` |
| `presets.ts` | Drag-and-drop presets, each pre-bound to its feedback and icon |
| `icons.ts` | **Generated.** Base64 PNGs — run `npm run icons` to rebuild, never hand-edit |

**Module ID:** `milkplanet-teamsdeck` — variables are referenced as `$(teamsdeck:muted)` etc. (from `shortname`).

Loaded as a **developer module**: enable developer modules in the Companion launcher and point the path at the **repository root**, because Companion scans *subfolders* of that path. `npm run watch` plus Companion's hot reload is the normal dev loop.

`destroy()` must clear the reconnect timer, close the socket, **and** stop any in-flight animation timers, or each deleted instance leaks a loop. `BridgeClient.disconnect()` covers the first two; `stopAllReactions()` covers the third.

#### Button artwork

`src/icons.ts` is generated by `tools/generate-icons.mjs` (`npm run icons`) and committed, so a normal build never runs the generator. It embeds base64 rather than reading files at runtime because Companion resolves a module's working directory differently between dev and packaged installs — a missing asset would fail silently as a blank button.

Things worth knowing before touching it:

- **Companion adds the data-URI prefix itself.** `png64` takes bare base64; it prepends `data:image/png;base64,` when absent. Both forms work, so don't "fix" one into the other.
- **Control glyphs are white with alpha, not baked onto a background.** That is what lets a single icon composite over green *or* red. The generator draws them at 4× and box-filters down for antialiasing, leaving clear space along the bottom for the button's text label.
- **A boolean feedback can only add style when true**, so the *safe* state has to live in the preset's base style. Hence mute/camera are green-with-plain-icon in `presets.ts` and red-with-slashed-icon in the feedback's `defaultStyle` — not the other way round.
- **Animation requires an `advanced` feedback.** A boolean feedback's `defaultStyle` is fixed at definition time, so it cannot vary per frame. `reactionIcon` returns a different `png64` each time it runs, driven by a `setInterval` in `main.ts` that bumps the frame and calls `checkFeedbacks('reactionIcon')`.
- **Animations are one-shot and per-reaction.** `playReaction(id, frameCount)` is called from the `reaction` action's callback — *only if* `sendCommand` returned `true`, so a press against a dead bridge doesn't imply something happened — and runs a single loop before deleting itself from the `playing` map. Keying by reaction id is what stops a Love press from animating the Like button; `frameFor(id)` returns `null` when idle, which is the signal to draw `REACTION_STILL`. Do not drive this from `publishState()`: the bridge heartbeats every 10s, so anything hung off state broadcasts re-triggers on its own.
- **Motion curves use quadrature** (one `sin` and one `cos` of the fundamental). Anything symmetric — a single sinusoid, or `abs()`/`max()` — makes several of the 8 sampled frames byte-identical, which wastes payload and visibly stutters. `REACTION_STILL` is a separate neutral render because no frame of a quadrature loop is the untransformed pose.

Reaction artwork comes from Noto Emoji (Apache-2.0); see `tools/emoji-src/ATTRIBUTION.md`. Presets are copied into a button at drag time, so **changing a preset's style does not restyle buttons already placed** — they must be re-dragged.

## WebSocket Protocol

**Port:** 5123 (configurable in bridge settings), bound to `127.0.0.1` only.

All additions are backward compatible: `OnMessageReceived` has a `default:` branch that logs unknown types, so older clients that never send `hello` keep working.

### Messages: Client → Bridge

```json
// Identification handshake - should be the first message after connecting
{ "type": "hello", "client": "companion", "name": "Teams Control", "token": "10cef3..." }
// client values: "streamdeck", "companion" (anything else is logged as Unidentified)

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

Action strings are sent camelCase by convention, but `MainViewModel.HandleCommandAsync` lowercases before matching, so casing is not actually enforced.

### Messages: Bridge → Client

```json
{
  "type": "state",
  "muted": false,
  "cameraOff": false,
  "handRaised": false,
  "teamsRunning": true,
  "inMeeting": true
}

// Reply to "hello"
{ "type": "helloResult", "ok": true, "version": "1.0.0" }
{ "type": "helloResult", "ok": false, "version": "1.0.0", "error": "Invalid token" }
```

### Authentication

`SettingsService` generates a random 16-byte hex `AuthToken` on first load and writes it straight back to disk, so it stays stable across restarts. Generation only fills an *empty* token, which keeps it idempotent — important because `SaveToggleStates` does a full `Load()` → mutate → `Save()` on every toggle press and would otherwise churn the token. That persistence deliberately calls `WriteToDisk` rather than `Save()`, since `Save()` also applies the auto-start registry key, which must not happen before the user has chosen it.

Enforcement depends on `RequireToken`, which **ships off** so existing clients keep working:

| `RequireToken` | Behaviour |
|---|---|
| `false` (default) | Unauthenticated connections are fully functional. `hello` still runs, so clients get labelled in the log |
| `true` | `command`/`sync` from an unauthenticated connection are rejected and the socket is closed; a bad `hello` gets `ok: false` then a close |

Tokens are compared with `CryptographicOperations.FixedTimeEquals` over UTF-8 bytes. The Stream Deck plugin does not yet send a token, so enabling `RequireToken` disables it.

## State Management

The bridge uses **optimistic state tracking**. Nothing ever reads Teams' real state:
- When a toggle command is received, the state is flipped locally
- Toggle states are persisted via `SettingsService.SaveToggleStates` and restored on startup
- The new state is broadcast to all connected clients
- If the user toggles directly in Teams, state desyncs for every client

**Broadcast triggers:** after each command, on Teams status *change* via the 2s `_teamsCheckTimer`, and on a 10s heartbeat. Newly connected clients also get an immediate status check plus broadcast, so a client gets correct initial state without asking.

**Sync Mechanism:**
- "Sync State" (bridge UI, or the client action) *resets* toggle states to their defaults — it does not read Teams
- State resets automatically when leaving a meeting

**The defaults in `TeamsState.ResetToggleStates()` are load-bearing.** Because nothing reads Teams, a default that is out of phase with reality stays wrong for the whole meeting and shows up as *inverted* indicators on every client — this is exactly how the camera button ended up green-when-off. `CameraOff` therefore defaults to `true`, matching how Teams actually joins a meeting, and `AppSettings.LastKnownCameraOff` defaults to `true` to match. Reset goes through `MainViewModel.ResetToggleStates()`, which also persists, since `Start()` restores these from settings and an in-memory-only reset would be undone by the next launch.

## Known Limitations & Issues

### Critical Limitations

1. **State Desync** - If user clicks mute/camera/hand directly in Teams, client state won't update. Mitigation: "Sync State", which only resets to defaults.

2. **Reactions via UI Automation** - The `UIAutomationService` is fragile and may break with Teams updates. It searches for buttons by name which varies by language/version.

3. **Focus Stealing** - Windows may prevent `SetForegroundWindow` from working in some scenarios. The code uses `AttachThreadInput` to work around this.

4. **Teams Window Detection** - Both `IsTeamsMainWindow` and `IsMeetingWindow` use English window-title heuristics and each hard-code the same exclusion prefixes (`chat |`, `calendar |`, `activity |`, `teams |`, `calls |`, `files |`). Commands are ignored when only a Chat or Calendar window is open, and non-English Teams will not match.

5. **Loopback only** - Fleck binds `127.0.0.1`, so all clients must be on the same PC. Fleck also does not check the `Origin` header, which is why the token exists: without `RequireToken`, any local process or visited web page can drive the bridge.

### Minor Issues

- Property Inspector uses external Elgato CSS (should be bundled)
- No logging to file in bridge application (the Log tab is in-memory only)
- Pre-existing build warning: `windowCount` assigned but unused in `TeamsDetector.cs`
- The Stream Deck plugin does not implement the `hello` handshake, so it cannot be used with `RequireToken` enabled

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

### Companion Module
```bash
cd companion-module-milkplanet-teamsdeck
npm install           # Install dependencies
npm run build         # tsc -> dist/
npm run watch         # Recompile on save; Companion hot-reloads dev modules
npm run icons         # Regenerate src/icons.ts (only after editing the generator)
```

`npm run icons` writes a committed file, so run it deliberately and rebuild afterwards. It caches its emoji source under `tools/emoji-src/`, so it works offline once populated.

Companion must have developer modules enabled, with the modules path set to the **repository root** (`enable_developer` / `dev_modules_path` in `%APPDATA%/Companion/config.json`, or via the launcher UI). Its web UI defaults to <http://127.0.0.1:8000>.

Useful checks that need no Companion instance running:
```bash
# Validate the manifest with the SDK's own validator
node -e "const{validateManifest}=require('@companion-module/base');validateManifest(require('./companion/manifest.json'),false);console.log('valid')"

# Confirm the entrypoint loads; "missing MODULE_MANIFEST" is the expected
# failure outside Companion and means the module itself is fine
node dist/main.js
```

If the module never appears in Companion's connection list, check `runtime.apiVersion` first, then Companion's own log.

## Future Improvements

### High Priority

1. **Proper State Detection** - Use UI Automation or window inspection to read actual mute/camera state from Teams instead of optimistic tracking.

2. **Error Handling** - Add proper error notifications when Teams isn't running or commands fail.

3. **Token support in the Stream Deck plugin** - Send `hello` with `client: "streamdeck"` plus a global-settings token field, so `RequireToken` can be enabled without breaking the plugin. This is the only client that lacks it.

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
- [ ] Companion connection goes green and the bridge logs it as `Companion (<label>) identified`
- [ ] Mute toggle works and updates button state
- [ ] Camera toggle works and updates button state
- [ ] Hand raise works and updates button state
- [ ] Leave meeting works
- [ ] Reactions work (if UI Automation succeeds)
- [ ] Focus returns to original window after command
- [ ] Settings persist across restarts, and the token is unchanged after ~5 mute presses
- [ ] Auto-start with Windows works
- [ ] Plugin reconnects after bridge restart
- [ ] Companion reconnects after bridge restart, without needing a Companion restart
- [ ] With both clients connected, a command from one updates the other
- [ ] With `RequireToken` on, a wrong token yields `authentication failure` and no retry loop
- [ ] Deleting the Companion connection drops the bridge's client count and stops all retries
- [ ] Companion mute/camera buttons are green while live and red with a slashed icon when muted / camera off
- [ ] Pressing a reaction plays one animation loop on that button only, then settles to the still icon
- [ ] Pressing the same reaction mid-loop restarts it rather than stacking timers
- [ ] Deleting the Companion connection stops any animation timer too (no lingering button redraws)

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
  "teamsVersion": 0,
  "webSocketPort": 5123,
  "autoStartWithWindows": true,
  "startMinimized": true,
  "lastKnownMuted": false,
  "lastKnownCameraOff": true,
  "lastKnownHandRaised": false,
  "toggleStatesLastSaved": null,
  "authToken": "<32 hex chars, generated on first load>",
  "requireToken": false
}
```

Serialized camelCase; `teamsVersion` is the numeric `TeamsVersion` enum (`0` = New, `1` = Classic).

### Companion Configuration Location
`%APPDATA%/Companion/config.json` — `enable_developer` and `dev_modules_path` control developer module loading; `http_port` (default 8000) is the web UI.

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

3. **Companion Module:**
   - Add an entry to `getActionDefinitions()` in `actions.ts`
   - If it tracks state, add a feedback in `feedbacks.ts` (and its id to `FEEDBACK_IDS`) plus a variable in `variables.ts`
   - Add a preset in `presets.ts` so it is available by drag-and-drop
   - For an icon, add a glyph to `tools/generate-icons.mjs` and run `npm run icons` — don't paste base64 into `icons.ts` by hand

The clients are independent, so adding an action to one does not require touching the other. Both use the same command strings, and new state fields flow to both automatically via `StateMessage`.

### WebSocket Message Flow

```
Client                    Bridge                     Teams
  │                         │                          │
  │──hello{token}──────────►│                          │
  │◄──helloResult{ok:true}──│                          │
  │──"toggleMute"──────────►│                          │
  │                         │───SetForegroundWindow───►│
  │                         │───SendInput(Ctrl+Shift+M)│
  │                         │───RestoreFocus──────────►│
  │                         │                          │
  │◄──state{muted:true}─────│  (broadcast to ALL       │
  │                         │   connected clients)     │
```

## Contact & Resources

- **Stream Deck SDK Docs:** https://docs.elgato.com/streamdeck/sdk/
- **Companion Module SDK:** https://github.com/bitfocus/companion-module-base
- **Companion Module Template (TS):** https://github.com/bitfocus/companion-module-template-ts
- **Teams Keyboard Shortcuts:** https://support.microsoft.com/en-us/office/keyboard-shortcuts-for-microsoft-teams
- **Fleck WebSocket:** https://github.com/statianzo/Fleck
- **Hardcodet NotifyIcon:** https://github.com/hardcodet/wpf-notifyicon
