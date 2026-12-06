# CyberAxon Desk — notes for Claude (and other assistants)

Unofficial Windows app (C#/WPF, .NET 9, single exe) for the touchscreen of the **RayCue CyberAxon D3** dock: key pages
and actions, three screensavers, the GIF, brightness, orientation. It replaces the official RayCue app (a rebranded
Mirabox Stream Dock 3.10). Read [README.md](README.md) for features and [docs/protocol.md](docs/protocol.md) for
everything known about the device before touching device code.

## Likely task: making another model work (the CyberAxon D5)

Follow [docs/porting-a-new-model.md](docs/porting-a-new-model.md). The user owns the hardware and does the physical
steps (tapping, swiping, watching the screen, pressing the dock's button); you run the tools and read the results.
Work in this order: identify (read-only) → try the D3 commands → capture the official app → verify each finding with
`tools/d3tool.py raw …` → only then change app code. Ask the user what the screen did after each step; the device
rarely answers over USB.

## Device safety (non-negotiable)

- **Never run, script or imitate the firmware updater** (`FirmwareUpgradeTool.exe` in the RayCue folder) or anything
  sent near it. No firmware writes, ever.
- Before sending anything to the device, tell the user what will be sent and what they should see; for uploads, say
  which slot gets overwritten. Prefer slot 3 for experiments.
- One program on the device at a time: CyberAxon Desk and the RayCue app must be closed before tools run (end the RayCue
  app in Task Manager: closing it normally turns the screen off). Capturing the RayCue app is the exception.
- Uploads are slow on purpose (see protocol.md: 3 s after `LOG`, 8 s before `STP`, GIF in windows of 8 packets).
  Do not "optimise" timings without testing on the device; too fast corrupted the D3's screensaver slots.
- A frozen screen: `python tools/d3tool.py unstick`, else ask the user to press the dock's button twice and twice again.
- USB captures contain every device on the PC: keep them local, never paste them whole into issues or commits.

## Code map

| Area | Files |
| :--- | :--- |
| Wire format, replies | `CyberAxonDesk/Device/D3Protocol.cs` |
| HID open/read/write (Win32, no packages), accepted IDs | `CyberAxonDesk/Device/D3Transport.cs` |
| Connection, keep-alive, set-up, uploads, touch → tap | `CyberAxonDesk/Device/D3Device.cs` |
| Images, GIF decoding, MJPEG .mov writer | `CyberAxonDesk/Media/` |
| Key model, actions, rendering | `CyberAxonDesk/Keys/` (`ActionCatalog` lists them, `ActionRunner` runs them; OBS in `ObsClient`, sound devices in `AudioDevices`, one program's volume in `AppVolume`, live faces in `LiveKeys`, Windows' now-playing session in `NowPlaying` (WinRT by hand: vtable slots read from WinMetadata), CPU/RAM/temperature in `SystemStats`, weather in `Weather`, ready-made icons in `IconLibrary`, stored passwords in `Secret`) |
| The official app's plugins vs ours, and what to add next | [docs/official-plugins.md](docs/official-plugins.md) |
| UI | `CyberAxonDesk/MainWindow.xaml(.cs)` (start, device, grid with copy/paste/drag, pages), `MainWindow.Library.cs`, `MainWindow.Editor.cs`, `MainWindow.Media.cs` (screensavers, galleries, GIF), `MainWindow.Live.cs` (live keys, Back, page per program, dark when locked), `SettingsWindow.xaml(.cs)`, `WhatsNewWindow.xaml(.cs)` (once after an update; notes in `L.NotesFor`), `GlobalHotkey.cs` (shortcut to open the app), `Palette.xaml` (colours) + `Theme.xaml` (styles), loaded in code by `Themes.cs` with the chosen theme's colours first (styles read colours while loading) |
| Strings (Italian + English, `T(it, en)`) | `CyberAxonDesk/L.cs` — every visible string goes here. The 11 other languages are `CyberAxonDesk/Lang/<code>.json`, keyed by the English text: a new or changed string needs its line in every file (`LanguageTests` fails otherwise) |
| Settings (portable, next to the exe) | `CyberAxonDesk/AppSettings.cs` — `ExtraDevices` is the opt-in for untested models |
| Installer (Inno Setup, per user) | `installer/CyberAxonDesk.iss` |
| Log for bug reports (`CyberAxonData\logs`), unexpected-error handling | `CyberAxonDesk/Log.cs`, `App.xaml.cs` |
| Tap/swipe rules | `CyberAxonDesk/Device/TouchTracker.cs` |
| Tests, CI | `tests/CyberAxonDesk.Tests/`, `.github/workflows/` (release: tag `vX.Y.Z` must equal the csproj and .iss versions; `beta-vX.Y.Z` with `X.Y.Z-beta` for the old betas) |
| Investigation tools | `tools/` (see docs/porting-a-new-model.md) |

## Build and check

```powershell
dotnet build CyberAxonDesk.sln -c Debug                 # must stay at 0 warnings, 0 errors
dotnet test CyberAxonDesk.sln                           # no device needed; add a test with every fix that allows one
cd CyberAxonDesk
bin\Debug\net9.0-windows\win-x64\CyberAxonDesk.exe --screenshot=shot.png --tab=keys|saver|gif|settings|whatsnew [--select=n] [--lang=en]
dotnet publish -c Release                               # then: ISCC installer\CyberAxonDesk.iss
```

`--screenshot` renders the window to a PNG without opening the device: use it to check UI changes, and look at it.
`--select` counts keys from 1. It runs beside an open copy; anything else is single-instance: close the running copy
(tray → Exit) before starting another or building over its exe. Add release notes for each version in `L.NotesFor`.

## Conventions

- Match the existing style: small classes, comments that say *why* (often a device finding with its evidence).
- No new dependencies for the app; Win32 through P/Invoke as in `D3Transport.cs`.
- Never send anything to the device on exit (the screen must stay on).
- Record every new device fact in `docs/protocol.md` with how it was verified.
- Commits and pull requests only when the user asks.
