# SLIDE — Everything you need, one slide away

An interactive, Dynamic-Island-style notch attached to the edge of your Windows desktop.

**Status: Phase 3 (modules + live activity)**

## Requirements
- Windows 10 (1903+) or Windows 11
- .NET 8 SDK (NuGet access needed once for 2 small packages) (https://dotnet.microsoft.com/download/dotnet/8.0)

## Run / build
```powershell
dotnet run -c Release
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
# fully standalone (no .NET install needed on target PC):
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```
Settings live in `%APPDATA%\SLIDE\settings.json` (edge, sizes, animation speed, enter/collapse delay, opacity, pinned state, fullscreen hiding).

## Using it
- Move the cursor to the black sliver on the edge → it expands. Move away → it collapses after the auto-collapse delay.
- Click an empty spot on Home or the pin button → pinned. **Win + Alt + S** opens/pins or closes the notch from the keyboard.
- **Scroll the mouse wheel** over the notch (or click the dots) to move between pages. Right-click → Pin, Notifications, Settings, Switch edge, Exit.

## Pages
| Page | What it does |
|---|---|
| Home | Large clock, date, week strip. Click the clock for a month calendar. |
| Media | Now playing (title, artist, cover, progress) + previous / play-pause / next for whatever app is playing. |
| System | CPU (with sparkline), memory, GPU, battery, network up/down. Samples only while this page is visible. |
| Time | Stopwatch with laps, countdown timer with presets, and text reminders (saved across restarts). |
| Calculator | Four-function calculator with %, ±, backspace. |
| Notes | Multiple notes, autosaved to `%APPDATA%\SLIDE\notes.json`. |
| Clipboard | Text history with search, pin, remove. Memory only – never written to disk. |
| Shelf | Drag files/text onto the screen edge; they are stashed here and can be dragged back out. |
| Quick | System volume + mute, display brightness (built-in panels), Focus mode, app launcher (drop .exe/.lnk or use +). |
| Notifications (bell) | History of timer/reminder alerts. New ones slide in as a banner and briefly open the notch. |

**Live activity:** while a timer, stopwatch or media is running, the collapsed notch shows a thin accent bar (timer = remaining time, stopwatch/media = gentle pulse).

## Settings
Edge, accent (6 colours, or follow Windows accent / wallpaper), opacity, size, vertical position, animation speed, auto-collapse delay, remember pin, hide in fullscreen, open for notifications, drag-to-shelf, global hotkey, 24-hour clock, seconds, week strip, clipboard history, start with Windows.

## Known limitations
- Windows' own toast notifications cannot be mirrored (needs a packaged app); SLIDE's notification centre covers SLIDE's timers/reminders.
- No calendar events (would need an account/Outlook integration). No Do-Not-Disturb or audio-output switching (no supported public API).
- Brightness works on laptop/internal displays only. GPU % needs Windows 10 1709+ with WDDM drivers.
- Expanded surface is translucent dark, not blurred acrylic; right-click menu uses the default Windows style.
- Primary monitor only (multi-monitor selection is planned).
