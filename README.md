# TeamsDeck

Control Microsoft Teams from your Elgato Stream Deck! TeamsDeck is a bridge application that enables seamless control of Microsoft Teams meetings directly from your Stream Deck buttons.

## 🎯 Features

- **Toggle Microphone** - Mute/unmute with a single button press
- **Toggle Camera** - Turn your camera on/off instantly
- **Raise/Lower Hand** - Participate in meetings without switching windows
- **Leave Meeting** - Exit meetings quickly
- **Send Reactions** - Express yourself with reactions (like, love, applause, laugh, surprised)
- **Visual Feedback** - Button states update to reflect your current status
- **Background Operation** - Works without stealing focus from your current application

## 📋 Requirements

- **Operating System:** Windows 10/11
- **Microsoft Teams:** New Teams (Teams 2.0) or Classic Teams
- **Stream Deck Software:** Latest version
- **.NET 8 Runtime:** Required for the bridge application
- **Node.js 20+:** Required for plugin development (not needed for end users)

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

### State Synchronization

If you manually toggle mute/camera/hand in Teams, the Stream Deck buttons may not update automatically. To resync:
- Click "Sync State" in the bridge application's context menu
- State automatically resets when you leave a meeting

## 🔧 How It Works

TeamsDeck uses a two-component architecture:

1. **Bridge Application (C#):** Runs on your PC and communicates with Microsoft Teams
   - Monitors Teams window state
   - Sends keyboard shortcuts to Teams
   - Manages state tracking
   
2. **Stream Deck Plugin (TypeScript):** Communicates with the bridge via WebSocket
   - Displays current state on buttons
   - Sends commands when buttons are pressed
   - Auto-reconnects if bridge restarts

**Communication Flow:**
```
Stream Deck Button Press → WebSocket → Bridge → Keyboard Shortcut → Microsoft Teams
                                      ↓
                         State Update Broadcast ← Bridge monitors Teams
```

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
└── AGENTS.md                 # Developer documentation
```

## 🐛 Troubleshooting

### Plugin won't connect to bridge
- Ensure TeamsDeckBridge.exe is running (check system tray)
- Verify Windows Firewall isn't blocking port 5123
- Check that the WebSocket port in bridge settings matches the plugin's expected port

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

- **State Synchronization:** Manual changes in Teams UI won't automatically update Stream Deck buttons
- **Reactions:** May not work reliably across all Teams versions/languages
- **Focus Handling:** In rare cases, Windows may prevent automatic focus switching
- **Meeting Detection:** Some meeting types may not be detected correctly

## 🤝 Contributing

Contributions are welcome! See [AGENTS.md](AGENTS.md) for detailed developer documentation.

1. Fork the repository
2. Create a feature branch
3. Make your changes
4. Test thoroughly
5. Submit a pull request

## 📄 License

[Your License Here]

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
