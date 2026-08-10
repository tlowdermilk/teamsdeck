# TeamsDeck

Control Microsoft Teams from your Elgato Stream Deck or from Bitfocus Companion! TeamsDeck is a bridge application that enables seamless control of Microsoft Teams meetings directly from your buttons.

## 🎯 Features

- **Toggle Microphone** - Mute/unmute with a single button press
- **Toggle Camera** - Turn your camera on/off instantly
- **Raise/Lower Hand** - Participate in meetings without switching windows
- **Leave Meeting** - Exit meetings quickly
- **Send Reactions** - Express yourself with reactions (like, love, applause, laugh, surprised)
- **Visual Feedback** - Button states update to reflect your current status
- **Background Operation** - Works without stealing focus from your current application
- **Two control surfaces** - Use the Stream Deck plugin, the Bitfocus Companion module, or both at once; every client sees the same state

## 📋 Requirements

- **Operating System:** Windows 10/11
- **Microsoft Teams:** New Teams (Teams 2.0) or Classic Teams
- **Stream Deck Software:** Latest version (for the Stream Deck plugin)
- **Bitfocus Companion:** 3.x or newer (for the Companion module)
- **.NET 8 Runtime:** Required for the bridge application
- **Node.js 20+:** Required for plugin/module development (not needed for end users)

The bridge listens on `127.0.0.1` only, so **Companion and the Stream Deck software must run on the same PC** as the bridge and Teams.

## 🚀 Installation

### Bridge Application

1. Download the latest release of TeamsDeckBridge from the releases page
2. Extract the files to a location of your choice
3. Run `TeamsDeckBridge.exe`
4. The application will minimize to your system tray

### Stream Deck Plugin

1. Download the `com.milkplanet.teamsdeck.sdPlugin` folder from the releases page
2. Copy the entire `com.milkplanet.teamsdeck.sdPlugin` folder to `%APPDATA%\Elgato\StreamDeck\Plugins\`
3. Restart the Stream Deck application
4. The TeamsDeck actions will now appear in your Stream Deck actions list as installed

### Bitfocus Companion Module

The module is not in Companion's built-in module list, so it is installed as a developer module:

1. Build it once: `cd companion-module-milkplanet-teamsdeck && npm install && npm run build`
2. In the Companion launcher, enable **Developer modules** and set the **Developer modules path** to the **repository root** — Companion scans the *subfolders* of that path, and the module lives in `companion-module-milkplanet-teamsdeck/`
3. Restart Companion
4. In the Companion web UI (default <http://127.0.0.1:8000>), go to **Connections**, add **Milk Planet: TeamsDeck**, and set:
   - **Bridge Host:** `127.0.0.1`
   - **Bridge Port:** `5123` (must match the bridge's WebSocket Port)
   - **Client Token:** copy this from the **Client Token** box in the bridge's Settings card
5. The connection status should go green, and the bridge's Log tab will show the client identifying itself

To add buttons, open the **Presets** tab, pick the TeamsDeck connection, and drag presets onto a page — each one comes pre-wired to its matching feedback and icon, so it shows state immediately. Companion copies a preset's appearance at drag time, so buttons placed by an earlier version keep their old look until you re-drag them. Available actions are Toggle Mute, Toggle Camera, Toggle Raised Hand, Leave Meeting, Send Reaction, and Sync State; feedbacks and variables are documented in [the module's help page](companion-module-milkplanet-teamsdeck/companion/HELP.md).

## 🎮 Usage

### Initial Setup

1. Start the TeamsDeckBridge application
2. Right-click the system tray icon to access settings:
   - Select your Teams version (New or Classic)
   - Configure WebSocket port (default: 5123)
   - Enable "Auto-start with Windows" if desired
3. Open Stream Deck software
4. Drag TeamsDeck actions onto your Stream Deck buttons:
   - **Toggle Mute** - Mute/unmute microphone
   - **Toggle Camera** - Turn camera on/off
   - **Toggle Hand** - Raise/lower hand
   - **Leave Meeting** - Exit the current meeting
   - **Reaction** - Send a reaction (configure which reaction in settings)

### Configuring Auto-Start with Windows

To ensure TeamsDeckBridge starts automatically when Windows boots:

**Method 1: Built-in Setting (Recommended)**
1. Right-click the TeamsDeckBridge system tray icon
2. Select "Settings" from the context menu
3. Check "Auto-start with Windows"
4. Click "Save" or "OK"

**Method 2: Manual Startup Folder**
1. Press `Win + R` to open the Run dialog
2. Type `shell:startup` and press Enter
3. Copy `TeamsDeckBridge.exe` or create a shortcut to it in this folder
4. The application will now start automatically with Windows

**Method 3: Task Scheduler (Advanced)**
1. Open Task Scheduler from the Start menu
2. Click "Create Basic Task"
3. Set the trigger to "When the computer starts"
4. Set the action to start `TeamsDeckBridge.exe`
5. Configure to run whether the user is logged in or not

### Using the Buttons

Simply press the buttons on your Stream Deck during a Teams meeting. The buttons will light up to show your current state:
- **Muted:** Red indicator
- **Camera Off:** Red indicator
- **Hand Raised:** Green indicator

On **Companion**, the mute and camera buttons are green with a plain icon while you are live and turn red with a slashed icon when muted or with the camera off, so the state reads at a glance without relying on colour alone. Reaction buttons use emoji artwork and play a short animation when pressed. See [the module's help page](companion-module-milkplanet-teamsdeck/companion/HELP.md#icons-and-colours) for details.

### State Synchronization

If you manually toggle mute/camera/hand in Teams, the Stream Deck buttons may not update automatically. To resync:
- Click "Sync State" in the bridge application's context menu
- State automatically resets when you leave a meeting

## 🔧 How It Works

TeamsDeck uses a hub-and-spoke architecture. The bridge is the only component that knows how to talk to Teams; the Stream Deck plugin and the Companion module are thin clients speaking the same WebSocket protocol.

1. **Bridge Application (C#):** Runs on your PC and communicates with Microsoft Teams
   - Monitors Teams window state
   - Sends keyboard shortcuts to Teams
   - Manages state tracking
   - Serves any number of clients at once and broadcasts state to all of them

2. **Stream Deck Plugin (TypeScript):** Communicates with the bridge via WebSocket
   - Displays current state on buttons
   - Sends commands when buttons are pressed
   - Auto-reconnects if bridge restarts

3. **Companion Module (TypeScript):** Same protocol, exposed to Companion as actions, feedbacks, variables, and presets
   - Retries forever with a backoff, so starting the bridge later is enough

**Communication Flow:**
```
Stream Deck Button Press ─┐
                          ├─→ WebSocket → Bridge → Keyboard Shortcut → Microsoft Teams
Companion Button Press  ──┘      ↓
                    State broadcast to every connected client
```

### Client Token

The bridge generates a random token on first run, shown in its Settings card. Clients present it during a `hello` handshake when they connect.

By default the token is **advisory** — the bridge accepts clients that don't present it, so existing setups keep working. Ticking **Require token from clients** makes it mandatory, and the bridge then disconnects any client that can't produce it. This is worth enabling because the bridge cannot otherwise tell which local process is connecting: any program on your PC could otherwise connect and leave your meetings.

Note that the Stream Deck plugin does not send a token yet, so it will stop working if you require one.

### Keyboard Shortcuts Used

| Action | Shortcut |
|--------|----------|
| Toggle Mute | Ctrl+Shift+M |
| Toggle Camera | Ctrl+Shift+O |
| Toggle Hand | Ctrl+Shift+K |
| Leave Meeting | Ctrl+Shift+H |

## 🛠️ Development

### Building the Bridge Application

```bash
cd src/TeamsDeckBridge
dotnet restore
dotnet build
dotnet run
```

### Building the Stream Deck Plugin

```bash
cd streamdeck-plugin
npm install
npm run build
```

For development with live reload:
```bash
npm run watch
```

### Building the Companion Module

```bash
cd companion-module-milkplanet-teamsdeck
npm install
npm run build
```

`npm run watch` recompiles on save, and Companion reloads developer modules automatically.

Button artwork is generated, not hand-maintained. `npm run icons` redraws the control glyphs and re-renders the animated reaction frames into `src/icons.ts`, which is committed — so a normal build does not need it. Run it only after changing `tools/generate-icons.mjs`, then rebuild.

### Project Structure

```
teamsdeck/
├── src/TeamsDeckBridge/      # C# WPF Bridge Application
│   ├── Models/               # Data models
│   ├── Services/             # Core services
│   ├── ViewModels/           # MVVM view models
│   └── ...
├── streamdeck-plugin/        # TypeScript Stream Deck Plugin
│   ├── src/                  # Source files
│   │   ├── actions/          # Action implementations
│   │   └── services/         # WebSocket client
│   └── com.milkplanet.teamsdeck.sdPlugin/  # Plugin bundle
├── companion-module-milkplanet-teamsdeck/  # Bitfocus Companion Module
│   ├── companion/            # manifest.json + HELP.md
│   ├── tools/                # Icon generator (npm run icons) + cached emoji source
│   └── src/                  # Actions, feedbacks, variables, presets, WebSocket client
│                             # icons.ts is generated - see tools/generate-icons.mjs
└── AGENTS.md                 # Developer documentation
```

## 🐛 Troubleshooting

### Plugin won't connect to bridge
- Ensure TeamsDeckBridge.exe is running (check system tray)
- Verify Windows Firewall isn't blocking port 5123
- Check that the WebSocket port in bridge settings matches the plugin's expected port
- If **Require token from clients** is enabled, the Stream Deck plugin cannot connect — it does not send a token yet

### Companion connection won't go green
- **Red / "Bridge not reachable":** the bridge isn't running, or the port doesn't match. The module retries on its own, so just start the bridge
- **"Authentication failure":** the token doesn't match. Re-copy it from the bridge's Settings card. The module stops retrying in this case, since a wrong token won't fix itself
- **Module doesn't appear in the connections list at all:** confirm developer modules are enabled and the path is the *repository root* (not the module folder), then restart Companion and check its log

### Commands not working
- Make sure Microsoft Teams is running
- Verify you're in an active meeting
- Try clicking "Sync State" in the bridge menu
- Check that Teams keyboard shortcuts are enabled in Teams settings

### Buttons show wrong state
- Click "Sync State" in the bridge context menu
- The bridge uses optimistic state tracking; manual changes in Teams won't automatically sync
- State resets when leaving a meeting

### Reactions not working
- Reactions use UI Automation and may not work in all Teams versions
- Ensure you're in a meeting where reactions are enabled
- Different Teams languages may have issues with button detection

## 📝 Known Limitations

- **State Synchronization:** Manual changes in Teams UI won't automatically update buttons on any client. The bridge tracks state optimistically — it assumes each command worked rather than reading Teams — so "Sync State" resets the toggles to their defaults instead of reading the truth from Teams
- **Reactions:** May not work reliably across all Teams versions/languages
- **Focus Handling:** In rare cases, Windows may prevent automatic focus switching
- **Meeting Detection:** Some meeting types may not be detected correctly
- **Main window required:** Commands are ignored if only a Chat, Calendar, or Calls window is open
- **Same PC only:** The bridge binds to loopback, so clients cannot control Teams on another machine
- **Stream Deck plugin and tokens:** The plugin does not implement the token handshake, so enabling **Require token from clients** disables it

## 🤝 Contributing

Contributions are welcome! See [AGENTS.md](AGENTS.md) for detailed developer documentation.

1. Fork the repository
2. Create a feature branch
3. Make your changes
4. Test thoroughly
5. Submit a pull request

## 📄 License

[Your License Here]

### Third-party artwork

The Companion module's reaction icons are derived from [Noto Emoji](https://github.com/googlefonts/noto-emoji), © Google, licensed under [Apache-2.0](https://www.apache.org/licenses/LICENSE-2.0). See [ATTRIBUTION.md](companion-module-milkplanet-teamsdeck/tools/emoji-src/ATTRIBUTION.md). The microphone, camera, hand, door, and refresh glyphs are drawn by this project and carry its license.

## 🔗 Resources

- [Stream Deck SDK Documentation](https://docs.elgato.com/streamdeck/sdk/)
- [Microsoft Teams Keyboard Shortcuts](https://support.microsoft.com/en-us/office/keyboard-shortcuts-for-microsoft-teams)
- [Elgato Stream Deck](https://www.elgato.com/stream-deck)

## 💬 Support

For issues, questions, or suggestions:
- Open an issue on GitHub
- Check existing issues for solutions
- See [AGENTS.md](AGENTS.md) for detailed technical documentation

---

**Note:** This project is not affiliated with or endorsed by Microsoft Corporation or Elgato Systems GmbH.
