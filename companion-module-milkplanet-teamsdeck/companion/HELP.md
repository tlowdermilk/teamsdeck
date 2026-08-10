# TeamsDeck

Control Microsoft Teams meetings from Companion: mute, camera, raise hand, leave, and reactions.

This module does not talk to Teams directly. It connects to the **TeamsDeck Bridge**, a small Windows tray app that focuses the Teams window and sends it keyboard shortcuts. The bridge is what actually drives Teams, so it must be running.

## Requirements

- Windows, with Microsoft Teams installed.
- **TeamsDeck Bridge** running (its tray icon should be visible).
- **Companion must run on the same PC as the bridge and Teams.** The bridge only listens on `127.0.0.1`, and the keyboard shortcuts it sends only reach the local Teams window.

## Setup

1. Start TeamsDeck Bridge and open its window from the tray icon.
2. In the **Settings** card, find **Client Token** and click **Copy**.
3. In Companion, add the **Milk Planet: TeamsDeck** connection and fill in:
   - **Bridge Host** — `127.0.0.1`
   - **Bridge Port** — must match **WebSocket Port** in the bridge (default `5123`)
   - **Client Token** — paste what you copied
4. Save. The connection status should go green.

The token is only *enforced* when **Require token from clients** is ticked in the bridge. Pasting it in either way is recommended — it lets the bridge label this connection in its activity log.

## Buttons

The quickest way to get started is the **Presets** tab: choose this connection and drag the buttons you want onto a page. Every preset arrives already wired to its matching feedback and icon, so it shows state without further setup.

### Icons and colours

- **Mute** and **Camera** are **green with a plain icon while you are live**, and turn **red with a slashed icon** when you mute or stop your camera. The slash matters as well as the colour, so the state is still readable if you are colour-blind or looking at the deck from an angle.
- **Hand** turns amber while raised, and **Leave** turns red while a meeting is running.
- **Reactions** use emoji artwork and **play a short animation when you press them**, then settle back to a still image — so the button confirms the press landed. Only the reaction you pressed animates.

Companion copies a preset's appearance onto the button at the moment you drag it. **Buttons you placed before this version will keep their old text-only look** — delete and re-drag them from the Presets tab to pick up the icons.

If you would rather not have the animation, replace the button's *Reaction icon* feedback with a static image of your own, or set the button's own PNG under **Edit button**. The action itself is unaffected.

### Actions

| Action | Notes |
| --- | --- |
| Toggle Mute | |
| Toggle Camera | |
| Toggle Raised Hand | |
| Leave Meeting | Only meaningful while in a meeting |
| Send Reaction | Like, Love, Applause, Laugh, Surprised |
| Sync State | Asks the bridge to re-broadcast its state |

### Feedbacks

`Microphone is muted`, `Camera is off`, `Hand is raised`, `In a meeting`, `Bridge is connected` — all boolean, so you can restyle them per button. The first two also swap in a slashed icon, which you can override like any other style property.

`Reaction icon` is an *advanced* feedback: it supplies the emoji image for a reaction button, and cycles through one animation loop when the button is pressed. Pick which reaction it shows in its options — **it should match the button's Send Reaction action**, since the animation is triggered per reaction and a mismatch means the wrong button moves.

### Variables

`$(teamsdeck:muted)`, `$(teamsdeck:cameraOff)`, `$(teamsdeck:handRaised)`, `$(teamsdeck:inMeeting)`, `$(teamsdeck:teamsRunning)`, `$(teamsdeck:bridgeConnected)`

## Known limitations

These come from the bridge, not from this module:

- **State is optimistic.** The bridge never reads Teams' real state — it assumes each command worked and flips its own flag. If you mute using the Teams UI or a headset button instead of Companion, the feedbacks will be wrong until you fix them. **Sync State** resets the toggles to their defaults (unmuted, camera off, hand down); it does not read Teams. If you join a meeting with your camera already on, the camera button will read inverted for that meeting — press it twice, or use Sync State, to get back in phase.
- **The main Teams window must be open.** Commands are ignored if only a Chat, Calendar, or Calls window is available.
- **Reactions are fragile.** They are driven through UI Automation and may fail on some Teams versions or non-English languages, whereas the other actions use keyboard shortcuts and are much more reliable.
- Teams must have a window to focus, and the bridge briefly steals focus to deliver each shortcut.

## Troubleshooting

**Status is red / "Bridge not reachable"** — the bridge is not running, or the port does not match. The module retries on its own with a backoff, so starting the bridge is enough; there's no need to restart Companion.

**Status is "authentication failure"** — the token does not match. Copy it again from the bridge and re-save. The module deliberately stops retrying in this case, since a wrong token will not fix itself.

**Buttons do nothing but the status is green** — check the bridge's **Log** tab. `Ignoring <command> - Teams not running` or `No main Teams window found` means the bridge could not find a Teams window to target.

**Buttons still show plain text, no icon** — they were placed by an older version. Companion copies a preset's look at drag time, so delete the button and drag the preset again.

**Reactions are not animating** — the animation is a one-shot triggered by the press itself, and it is skipped if the command could not be sent, so check the status is green. If a *different* button animates than the one you pressed, its *Reaction icon* feedback is set to the wrong reaction.

## Credits

Reaction artwork is derived from [Noto Emoji](https://github.com/googlefonts/noto-emoji), © Google, licensed under Apache-2.0. The microphone, camera, hand, door, and refresh glyphs are drawn by this project.
