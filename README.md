# SLIDE — Everything you need, one slide away

An interactive, Dynamic-Island-style notch attached to the edge of your Windows desktop.

**Status: Phase 1 (Core Notch)** — see the roadmap below.

## Requirements
- Windows 10 (1903+) or Windows 11
- .NET 8 SDK to build (https://dotnet.microsoft.com/download/dotnet/8.0)

## Run / build
```powershell
dotnet run -c Release
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
# fully standalone (no .NET install needed on target PC):
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```
Settings live in `%APPDATA%\SLIDE\settings.json` (edge, sizes, animation speed, enter/collapse delay, opacity, pinned state, fullscreen hiding).

## Using it
- Move the cursor to the black sliver on the edge → it expands.
- Move away → it collapses after the auto-collapse delay (default 450 ms).
- Click the notch, or the pin button → pinned (stays open). Click again to unpin.
- Right-click → Pin, Switch screen edge, Exit.

## Phase 1 design notes
| Piece | File | Notes |
|---|---|---|
| Window shell | `Views/NotchWindow*` | Borderless, transparent, topmost, tool-window (no taskbar/Alt-Tab), `WS_EX_NOACTIVATE` + `WM_MOUSEACTIVATE` so it never steals focus. Transparent pixels are click-through. |
| State machine | `Interaction/NotchController.cs` | Collapsed / Expanded / Pinned; drives animation; fullscreen + topmost watchdog. |
| Hover | `Interaction/HoverDetector.cs` | Cursor polling at 25 ms (no global hooks), debounced enter/exit, ignores drags (button held). Expanded zone has a 20 DIP safety margin. |
| Motion | `Motion/SpringAnimator.cs` | Damped spring that keeps velocity when retargeted → interruptible, no jumps. Runs only while moving (`CompositionTarget.Rendering` is detached when settled). |
| Screens | `Services/ScreenService.cs` | Primary-monitor geometry in physical pixels, PerMonitorV2 DPI, display/taskbar change handling, fullscreen detection (caption-less window covering the monitor; normal maximised windows are not "fullscreen"). |
| Settings | `Services/SettingsService.cs` | JSON, atomic write, validated. |

## Roadmap
- Phase 2: expanded interface layout & components
- Phase 3: clock+calendar, CPU/RAM/GPU/battery/network, calculator, stopwatch, timer, notes, notifications
- Phase 4: tray icon, start with Windows, multi-monitor selection, settings UI
- Phase 5: testing, profiling, installer (WiX / Inno Setup / MSIX)

## Known Phase 1 limitations
- Expanded surface is translucent dark, not true blurred acrylic (planned via `SetWindowCompositionAttribute` in Phase 2).
- Context menu uses the default Windows style (to be themed dark in Phase 2).
- Primary monitor only until Phase 4.
# Notch
