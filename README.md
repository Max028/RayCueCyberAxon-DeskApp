# CyberAxon Desk

**An unofficial, open-source Windows app for the touchscreen of the RayCue CyberAxon D3 dock**: its 12 keys, its three
screensavers, its GIF, its brightness and orientation. It is one small app that replaces the official one.

> [!NOTE]
> **Version 1.0.0, stable.** The official software had problems from the very first step: GIFs never reached the
> device, uploads froze the screen, screensaver slots got corrupted. All of it was rebuilt from scratch by watching USB
> traffic, and every feature below was checked on a real D3. It has run on one PC with one D3 so far, so please
> [report](../../issues/new/choose) what works and what does not on yours.

> [!WARNING]
> **The OBS and Discord actions are still being tested** and may not work in every case (different OBS versions,
> Discord keybinds, setups). Everything else is stable. If one of them misbehaves, a report with the log helps.

Free (MIT licence), independent, **not affiliated with RayCue, Mirabox or HotSpot**.

| Keys | Screensavers | GIF |
| :---: | :---: | :---: |
| ![Keys](docs/screenshot-keys.png) | ![Screensavers](docs/screenshot-screensavers.png) | ![GIF](docs/screenshot-gif.png) |

## Contents

- [Why: the official app really sucks](#why-the-official-app-really-sucks)
- [What CyberAxon Desk does](#what-cyberaxon-desk-does)
- [Supported devices](#supported-devices), including the [CyberAxon D5](#cyberaxon-d5-untested-off-by-default)
- [Install, update, uninstall](#install-update-uninstall)
- [Using it](#using-it)
- [Troubleshooting](#troubleshooting)
- [What we found inside the D3](#what-we-found-inside-the-d3)
- [How it was reverse-engineered](#how-it-was-reverse-engineered)
- [Building from source](#building-from-source)
- [Work on it yourself](#work-on-it-yourself)
- [Contributing](#contributing)
- [Code signing policy and privacy](#code-signing-policy-and-privacy)
- [Licence and notices](#licence-and-notices)

## Why: the official app really sucks

The D3 is sold with *RayCue CyberAxon* 3.10, which is Mirabox's old *Stream Dock* app (Qt 5 plus an embedded Chromium)
with RayCue's name on it. It really sucks, and not in subtle ways. Everything below was observed on version 3.10.192
and, where it is about USB, confirmed in captures:

**It cannot upload a GIF, at all.**
- It converts the GIF into a temporary `output.mov` written **into its own install folder under `Program Files`**, which
  a normal user cannot write to. The conversion fails and the only message is *OpenFileError*. Running it as
  administrator gets further, which is not a fix.
- When it does get to send, it pushes ~160 packets and then waits 10 s for an answer the device never sends. The device
  drops the transfer and the app sits at **99 %** until it times out.
- It gives **every GIF frame 60 seconds**. A 1.2 s GIF became a **20-minute video**, and the GIF screen froze on it.

**Its screensaver uploads fail too.**
- It times out at 99 % on screensavers as well: it waits 3 s for an answer to the header (which the D3 never sends),
  then ~20 s after the data, resends the whole picture up to 7 times and gives up.
- The D3 needs pauses its documentation never mentions. Getting them wrong (applying straight after the
  acknowledgement) corrupts the screensaver slots: a black screen and frozen swipes, until all three are rewritten.
  CyberAxon Desk waits for the device.

**It gets in the way.**
- Closing it **switches the D3's screen off.** You have to kill it from Task Manager to keep the screen on.
- It cannot start on the screensaver: there is no "start screen" option, and it does not remember one.
- It starts with Windows and stays resident: a splash screen and a full Qt + Chromium stack for a 2.4" screen. On the
  test PC it and MiraBox Craft (another Mirabox app, for another device) ran **46 processes and about 2.3 GB of RAM**
  together.
- It is a generic Mirabox app, so it has a device picker and options meant for Mirabox's whole range.
- The Italian translation is machine-made: the orientation option is *"Giusto"* ("correct") for *Right*.
- It writes its log into `Program Files` too, so the log is empty.

**Updates are a mystery.**
- It offers updates from Mirabox's channel, not RayCue's (3.10.194 and 3.10.204 here), with no way to tell whether they
  are meant for the D3.
- It ships a `FirmwareUpgradeTool.exe` next to itself. CyberAxon Desk never runs it, imitates it or sends firmware: a
  failed firmware write can brick the dock.

**What CyberAxon Desk does instead**, measured on the same PC:

| | CyberAxon Desk | Official app |
| :--- | :--- | :--- |
| GIF upload | works, no admin rights, keeps the GIF's own timing | *OpenFileError*, or 99 % timeout, or a 20-minute video |
| Screensaver upload | works, slots never corrupted | 99 % timeout, retries |
| Window ready | ~0.7 s, no splash | splash screen |
| Processes / RAM | 1 / ~180 MB | Qt + Chromium (46 / ~2.3 GB together with MiraBox Craft) |
| Closing the app | screen stays on | screen goes off |
| Start screen | screensaver, keys or GIF, your choice | no option |
| Install | per user, no admin rights | `Program Files (x86)`, admin |

## What CyberAxon Desk does

- **Keys.** 12 keys per page, as many pages as you like. Drag an action onto a key, give it a label or your own
  picture. Actions run on a real tap only: a swipe that starts on a key never runs it.
  - **Arrange**: drag a key onto another to swap them; right-click a key (or Ctrl+C, Ctrl+X, Ctrl+V, Del) to copy, cut,
    paste or clear it. Right-click a page number to duplicate the page or move it left or right.
  - **Look**: a key can have its own colour, icon and text colour, and small, normal or large text; *Change icon*
    offers your own picture or a ready-made icon from the library (about 110, from the Segoe Fluent Icons font that
    comes with Windows).
  - **Long press**: holding a key for half a second (0.3–1 s, set in Settings) can run a second action of its own.
  - *CyberAxon D3*: next/previous page, go to page, back to the previous page (with *go to page*, this makes folders),
    brightness up/down (keeps changing while held), show the screensaver, show the GIF.
  - *Live keys*, redrawn by themselves: clock (time, with seconds, or date), world time (16 cities, daylight saving
    included), countdown to a date (days, then hours), stopwatch and timer (tap to start or stop, hold to reset; the
    timer rings), page number, CPU use, RAM use or temperature (red from 90), a note with an optional reminder (daily
    or on a date: the key turns red and rings until tapped), the weather in a city, and what is playing in Windows
    (title and cover from Spotify, a browser or a player; a tap pauses or resumes it). OBS's record and stream keys
    turn red with the running time while OBS records or streams, and the microphone key turns red while the
    microphone is muted, by any program. Only keys whose picture changed are sent to the D3.
    The weather comes from [Open-Meteo](https://open-meteo.com) (free, no account): only the city's name is sent, at
    most every 15 minutes and only while a weather key is on the page shown. The temperature is the one Windows gets
    from the motherboard: on some PCs it is fixed or missing.
  - *Audio and media*: play/pause, next, previous, stop, volume up/down, mute, microphone on/off, play a sound,
    stop the sounds the keys play, choose the audio output or input device, or switch to the next output, and one
    program's own volume up/down or mute (as in Windows' Volume Mixer, while it plays).
  - *Windows and tools* (the official app's "toolbox"): open a program, file or folder, close a program (or the window in
    front), open a website, keyboard shortcut, alternate two shortcuts, mouse click or wheel, type text, type a password
    (stored encrypted by Windows for your account only), show desktop, lock, screenshot, Task Manager, File Explorer,
    Calculator, Windows Settings.
  - *OBS Studio*: start/stop recording, pause recording, start/stop streaming, virtual camera, save replay, replay
    buffer on/off, chapter marker, switch scene, show/hide a source, filter on/off, media control, studio mode,
    transition, choose the transition, OBS screenshot, switch scene collection or profile, mute/unmute a source. The
    on/off keys (source, filter, source audio, studio mode, virtual camera, replay buffer) turn green while on in OBS,
    red for a muted source. Through OBS's own WebSocket server (OBS 28 or later), no OBS plugin needed.
  - *Discord*: mute, deafen, push-to-talk and push-to-mute (while your finger rests on the key), voice activity,
    streamer mode, overlay and overlay lock, through Discord's own keybinds, and a key that opens a channel or chat
    from its link (Discord lets only approved apps control it directly).
  - *Workflow*: multi-action (several actions in sequence, with waits), toggle (alternates two actions) and carousel
    (one action per press, round and round, as many as you like).
  - The groups fold and unfold; the app remembers which ones you closed. With the keyboard: Tab to a group or an
    action, Enter or Space to fold, Enter to put an action on the selected key.
  - Every plugin of the official app (28 built in, plus the Mirabox store ones), action by action, with what CyberAxon
    Desk does instead: [docs/official-plugins.md](docs/official-plugins.md).
- **Profiles.** Several sets of pages ("Work", "Games"…), each with its own keys: switch from the profile menu above
  the pages or with a key (*Switch to a profile*, *Next profile*); new, duplicate, rename, delete. Exported with the keys.
- **A page per program.** Link a page to a program (the link button next to the page numbers): it comes up while that
  program is in front, and the page you had comes back when it is not.
- **The D3's screen turns off while the PC is locked or asleep**, and comes back on at unlock on the screen you left,
  with no flash of the other screens (the `HAN`/`DIS` commands, verified on the D3; can be turned off in Settings).
  It can also turn off after 5–60 minutes without mouse or keyboard (Settings, off by default): it comes back with the
  next input on the PC or the next touch on the D3, and that touch runs nothing.
- **Screensavers.** The three pictures stored in the D3 (swipe between them on the device). Pick a slot, then a picture
  from the gallery or any file: it is cropped to 320 × 240 and turned for the panel.
- **GIF.** Any GIF, optimised or of any size, becomes the Motion-JPEG video the D3 plays, with its frame timing kept.
- **Galleries.** Every screensaver and GIF you use is kept (one copy each) so you can switch back with a click.
  Right-click a thumbnail to remove it.
- **Screen brightness**, 5–100 %, applied live and restored whenever the D3 connects. Optionally a lower night level
  between two times (Settings → Night brightness); in those hours the slider and the brightness keys change it.
- **Start screen.** Screensaver, keys or GIF when the app starts (usually with the PC). After a lock, sleep or the D3
  powering back on, it returns to the last screen you were on.
- **Orientation.** Screen on the left (the usual way) or on the right (the D3 turned round).
- **A live drawing of the D3** shows what its screen shows. The open tab follows the device: swipe on the D3 and the
  app follows; pick a tab and the D3 follows.
- **Notification area.** Closing the window keeps the keys working; *Start with Windows* starts it hidden there.
  Nothing is sent to the D3 on exit, so the screen stays on.
- **Settings** (gear in the title bar, or the notification-area menu):
  - language (the system's or one of 13) and theme;
  - *Start with Windows*, the D3's screen off while the PC is locked or after some idle minutes, and whether closing
    the window keeps the app running or exits it;
  - night brightness (a lower level between two times) and the long-press time;
  - a **shortcut to open the app** from any program (for example Ctrl+Alt+D), off until you set one;
  - **updates**: at most once a day, and only if left on, the app asks GitHub whether a newer release is out (no
    personal data is sent; *Check now* asks straight away). A dot on the gear and a notification announce it.
    **Download and install** runs only when you click it: it downloads the installer from this repository's release,
    checks its size and the SHA-256 GitHub publishes for it (a mismatch is deleted, nothing runs), then installs it
    without questions, keeping settings and keys, and reopens the app. A release without a checkable installer just
    opens its page;
  - data and log folders, and **export/import of the keys** (a `.zip` with every page and custom icon; importing first
    saves the current keys in `CyberAxonData\backups`);
  - **reset settings** to how they were at first start (keys, pictures and *Start with Windows* stay);
  - version, licence, and links to GitHub, bug reports and release notes.
- **What's new**: the first time the window opens after an update, a short list of what changed.
- **13 languages**, the official app's: Italian, English, German, Spanish, French, Portuguese, Polish, Russian,
  Japanese, Korean, Simplified and Traditional Chinese, Arabic (laid out right to left, the D3's keys excepted). It
  follows Windows unless chosen in Settings. Italian and English are written by hand; the others were translated with
  an AI assistant, so corrections from native speakers are welcome.
- **Look**: dark, green neon, from RayCue's own CyberAxon artwork; or a soft light theme (grey-green, not white), and on
  Windows 11 a dark or light **glass** theme, where what is behind the window shows through blurred, like the D3's clear
  case (Settings → Theme, applied at the next start). The D3's own screen and keys stay dark in every theme.

What it cannot do, because the D3 does not offer it:
- switch the LEDs (only the dock's button does);
- pick which of the three screensavers is showing (only a swipe does, and the D3 does not report it);
- read back the pictures it holds (the previews are the ones sent from the app).

The dock itself (USB ports, network, card reader) does not need any app. The D3's button turns off
the LEDs and then only the touchscreen controller; everything plugged into the dock keeps working (checked with two
USB sticks in use).

## Supported devices

| Device | USB identity | Status |
| :--- | :--- | :--- |
| **RayCue CyberAxon D3** (13-in-1 stream control dock) | `0600:3002`, product `HOTSPOTEKUSB HID DEMO`, model `20GBA9901`, vendor HID interface `MI_00`, 1024-byte output and 512-byte input reports | **Tested on real hardware**: keys, taps, long presses, swipes, screensaver and GIF uploads, orientation, brightness, start screen, screen off and on |
| **RayCue CyberAxon D5** | unknown | **Not enabled.** Off by default; owners can opt in (below) |

The app opens only the D3's vendor interface (exact VID, PID and report sizes). Its keyboard interface and every other
Mirabox or HotSpot device are left alone, so it can run next to other Mirabox hardware.

### CyberAxon D5 (untested, off by default)

RayCue's [D3 product page](https://www.raycue.com/it/products/cyberaxon-d3-13-in-1-multifunctional-stream-control-dock)
presents the D5 as the same dock with a different screen, which shows **real-time data** (system information) instead of keys. Nobody has tried it with
this app. So:

- **What may already work.** If the D5 uses the same controller, its USB transport, brightness, screensavers,
  orientation and GIF may behave like the D3's. That is a guess until someone tries it.
- **Who drives its screen.** The official D3 app knows no D5, and no D5 app could be found (November 2026). Listings
  say its screen shows charging power, connected ports and devices, and monitor resolution and refresh rate, all known
  to the dock's own chips, so the dock most likely drives that screen by itself (inferred, not confirmed). It may then
  offer no USB channel for an app at all, or only part of the D3's.
- **What will not.** The real-time display almost certainly uses commands the D3 does not have. They are not known yet,
  and this app does not implement them.
- **Why it is off.** Sending D3 commands to an unknown device is a risk the owner should choose to take. The app never
  opens it unless you ask.

**Trying a D5 (owners):**

1. Close CyberAxon Desk (tray icon → Exit) and end the RayCue app in Task Manager.
2. In *Device Manager*, find the D5's *USB input device* whose hardware ID has `MI_00`, open *Details → Hardware IDs* and
   note `VID_xxxx&PID_yyyy`.
3. Add it to `CyberAxonData\settings.json` next to the exe (installed: `%LOCALAPPDATA%\Programs\CyberAxon Desk\CyberAxonData`):
   `"ExtraDevices": ["xxxx:yyyy"]`. Or start the app once with `CyberAxonDesk.exe --device=xxxx:yyyy`.
4. The app opens that ID only if its HID reports have the D3's sizes (1024 out, 512 in), and the status then says
   *experimental model*. Try one thing at a time: brightness, then a screensaver on slot 3, then the GIF, then the keys.
5. If the screen freezes, the D5's button turns it off and on (press twice, then twice again).
6. Open a [*Device test report*](../../issues/new/choose) with the hardware ID and what worked.

**Making the D5 work, and contributing it.** Everything used on the D3 is in this repository, so that a D5 owner can
repeat the work by hand or with an AI assistant:

- [docs/porting-a-new-model.md](docs/porting-a-new-model.md): the step-by-step guide. Identify (read-only), try the D3
  commands, capture the official app (the real-time screen above all), verify each finding, and only then change code.
  It includes the device safety rules.
- [tools/](tools): USB capture script, capture decoder, a command-line tool for every known command, and a finder that
  names the official app's commands from its own debug symbols (see [tools](#tools)).
- [docs/protocol.md](docs/protocol.md): everything known about the D3, with how each fact was verified.
- [CLAUDE.md](CLAUDE.md): instructions an AI coding assistant (Claude Code, for example) reads on its own: code map,
  build and check commands, safety rules. Open the repository in it and ask it to follow the porting guide.
- [CONTRIBUTING.md](CONTRIBUTING.md): how to send it back.

## Install, update, uninstall

**Installer (recommended).** Download `CyberAxonDesk-Setup-<version>.exe` from
[Releases](../../releases) and run it.
- It installs for your user only, **without administrator rights**, under `%LOCALAPPDATA%\Programs\CyberAxon Desk`.
- It adds a Start menu entry. *Start with Windows* is on by default.
- When it finds the RayCue app starting with Windows, it offers to stop that (recommended: two apps fight over the D3).
- Windows SmartScreen may warn because the installer is not code-signed (see
  [below](#code-signing-policy-and-privacy)): *More info → Run anyway*. Each release lists the installer's SHA-256.

**Update.** From 0.9.5: *Settings → Updates → Download and install*, which checks the installer before running it.
Or run the new installer by hand. Either way it closes the running app and keeps your settings, keys and galleries.
What changed in each version: [CHANGELOG.md](CHANGELOG.md).

**Uninstall.** Use *Settings → Apps*. This also deletes `CyberAxonData` (your settings, keys and galleries).

**Portable.** `CyberAxonDesk.exe` from `dotnet publish` (below) runs from any folder. It keeps its data in
`CyberAxonData` next to itself, or in `%LOCALAPPDATA%\CyberAxonDesk` when that folder is not writable.

Requirements: Windows 10 or 11, 64-bit. Nothing else: .NET is inside the exe (hence its ~50 MB size), and no driver is
needed.

## Using it

1. **End the official RayCue app first** (Task Manager → *End task*). Closing it normally turns the D3's screen off.
   CyberAxon Desk shows a warning while it runs, with a button that ends it without turning the screen off.
2. Connect the D3 with a **data** USB-C cable. The status turns green and the D3 shows your start screen.
3. **Keys tab.** Drag an action from the right onto a key, or select a key and double-click an action. Edit its label,
   picture and settings below the grid. Add pages with *New page*; right-click a key or a page number for copy, paste,
   duplicate and move.
4. **Screensavers tab.** Click one of the three slots, then a gallery picture or *Add* (or drop a file on the slot).
   The upload takes about 12 seconds on purpose; see [timing](#what-we-found-inside-the-d3).
5. **GIF tab.** Pick a GIF from the gallery or add one. The D3 restarts and plays it.
6. Left panel: orientation, brightness, start screen. Everything about the app itself (language, start with Windows,
   updates, backups) is under the gear in the title bar.

Settings are in `CyberAxonData\settings.json`, key pages in `CyberAxonData\profile.json` (other profiles in
`CyberAxonData\profiles`), galleries in `CyberAxonData\gallery`.

**Log.** The app keeps a small log in `CyberAxonData\logs\cyberaxon.log`: start and exit, the D3 connecting and
disconnecting, uploads, failed actions and unexpected errors. It never records passwords, typed text or picture names,
and your Windows user folder appears as `%USERPROFILE%`. Open its folder from the notification-area icon → *Open the log
folder*, and attach the file to bug reports.

## Troubleshooting

| Problem | What to do |
| :--- | :--- |
| Status stays "waiting" | Use a data cable, not a charging-only one. End the RayCue app. Press the dock's button until the screen is on. |
| The screen froze (no swipes) | Press the dock's button twice (screen off), then twice again (on). Usually after another app left an upload half-way. |
| Keys are missing from the swipe rotation | The D3 drops an empty key screen. Open the Keys tab: the app resends the icons. |
| Everything is upside down | Left panel → orientation. The setting is stored in the D3 itself. |
| The screen went off after closing an app | That was the official app (it switches the screen off when it closes). Press the button twice. |
| Two apps at once | Only one program can drive the D3. Remove the RayCue app from *Task Manager → Startup apps*. |
| Something went wrong | Notification-area icon → *Open the log folder*: `cyberaxon.log` says what happened. Attach it to a [bug report](../../issues/new/choose). |
| Does not start with Windows | Recent Windows 11 builds skip registry startup entries of unsigned programs, so from 0.6.0 the app starts from a shortcut in the Startup folder. Check that *CyberAxon Desk* is enabled in *Task Manager → Startup apps*. |
| The D3 stays dark after unlocking the PC | Press the dock's button twice, then twice again, and attach the log to a [bug report](../../issues/new/choose). To keep the screen on while locked, turn off *Settings → D3 screen off while the PC is locked*. |

## What we found inside the D3

The D3 came with no documentation. The protocol below was reconstructed from USB captures of the official app and
checked command by command on the device. Full byte layouts and evidence: [docs/protocol.md](docs/protocol.md).

**Hardware.**
- USB `0600:3002`, a composite device: interface 0 is a vendor HID channel (1024-byte output reports, 512-byte input,
  usage page `0xFFA0`); interface 1 is a HID keyboard, not used.
- The 2.4" touchscreen is one 320 × 240 panel with three screens: the 12 keys (4 × 3), the screensavers, the GIF.
- The button turns off the LEDs on the first press. On the second press it turns off the screen, which removes only the
  `0600:3002` controller from USB; the hub, ports, network and card reader stay connected.
- The LEDs are hardware only. The `LBLIG` command the official app has for other Mirabox devices does nothing on the D3.

**Commands** (1024 bytes: `CRT\0\0` + a three-letter name + arguments; single values at byte 10).

| Command | Does |
| :--- | :--- |
| `CONNECT` | keep-alive, every 10 s |
| `DIS`, `QUC` | the official app's opening handshake (copied as is); `DIS` also wakes the screen after `HAN` |
| `HAN` | screen off; the controller stays on USB and keeps taking commands |
| `MOD '1'/'2'/'3'` | show the screensaver / keys / GIF |
| `SET 01/00` | orientation, stored in the device; the device flips the whole scene itself |
| `LIG 0–100` | backlight; 0 is the dimmest level, not off |
| `CLE <key or FF>` | clear one key or all; only `FF` clears the key screen's background |
| `BAT <len> <key>` | key icon (JPEG 64 × 64 follows) |
| `LOG <len> <slot>` | screensaver for slot 1–3 (JPEG follows) |
| `STP` | apply |

**Replies and touch** (512 bytes: `ACK\0\0` + kind).
- `OK <key> 01/02/00` is finger down / moving / up. A tap is `01` then `00` with no `02`. A swipe is `01`, several
  `02`, no `00`, and then the screen it switched to (`OK '1'/'2'/'3'`). Only taps run actions.
- Swipes between the three screensavers send nothing, so no app can know which one is showing.

**Pictures.**
- Every picture is a baseline JPEG **turned 90° anticlockwise**: icons 64 × 64, screensavers and GIF frames 240 × 320
  on the wire.
- After `MOD '2'` the key screen stays blank until the icons are sent again.
- The screensaver and the keys seem to share one drawing surface; the GIF does not. Showing the screensaver erases the
  key icons, and keys reached from it show the frozen screensaver behind them unless `CLE FF` clears it first. So the
  app sends `CLE FF` and the icons whenever the D3 reports a swipe to the keys.

**Screen off and on** (used while the PC is locked or asleep).
- `HAN` turns the screen off and empties the key screen. `MOD '3'` turns it back on by itself, even after `HAN`.
- On the GIF: the icons are sent while the screen is off (no `MOD`), then `DIS`. The screen comes back straight on the
  GIF, with the keys ready behind it.
- On the screensaver: `MOD '2'`, `STP`, `MOD '1'` while the screen is off, then `DIS`. The screensaver comes back clean
  and the keys are redrawn when you swipe to them. Icons sent while off would be drawn over the screensaver picture.

**Timing matters**, and this is where the official app fails.
- **Screensaver**: wait ~3 s after the `LOG` header before the data, and ~8 s after the data before `STP`. The device
  acknowledges "received", not "stored"; applying earlier corrupted the slots.
- **GIF**: an `M_V` handshake, the file length, then the video in **windows of 8 packets** (the window the device
  announces), each waiting for the device. Then `STP`, and the D3 restarts on the new GIF. The video is a QuickTime
  `.mov` of Motion-JPEG frames with per-frame durations, written by the app itself (no ffmpeg).
- **Changing screen after drawing the keys**: a `MOD` sent straight after the icons' `STP` is ignored; ~1 s later works.

**Firmware: there is none to get.** The official app's firmware updater is ArtInChip's upgrade tool (so the screen
controller is most likely an ArtInChip chip), and its RayCue configuration points to a firmware list on Mirabox's
server. That file does not exist, nor does RayCue's app update file, and Mirabox's generic list has no D3 entry. The
installer sold today is byte-identical to version 3.10.192 from June 2025, installs per machine and sets itself to
start with Windows without asking. The official app knows no D5. CyberAxon Desk never writes firmware; the addresses
are kept, switched off, for reference. Details: [docs/protocol.md](docs/protocol.md#firmware-and-the-official-software-static-analysis-2026-11-30).

**In the official app but not used here**: `GUI` (Windows/Mac mode of Mirabox's K1 Pro keyboard), `fix`, `KEYNUM`,
`sleep` (the "screen off" key action, most likely `HAN` on the wire), `LBLIG` (LED bar of other models). There is no command to
choose the visible screensaver.

## How it was reverse-engineered

1. **Identify.** USB IDs, HID report sizes and the official app's configuration, read-only.
2. **Capture.** USBPcap recorded the official app doing one thing at a time (a key icon, a screensaver, the GIF,
   orientation), with notes of what was clicked when.
3. **Decode.** A decoder pulled every `CRT` command, reply and embedded JPEG or video out of the captures.
4. **Name.** The official app ships its own debug symbols (`.pdb`), which name the functions behind each command.
5. **Verify on the device.** Every command was sent on its own from a script and the screen was checked by eye. That
   is how the timing problems, the rotation, the tap/swipe rules and the orientation values were found.
6. **Only then** did it go into the app.

The process cost a few screen freezes and a corrupted set of screensaver slots along the way, all recovered with the
dock's button and by rewriting the slots with the right timing. Hence the safety rules in the porting guide.

### Tools

In [tools/](tools) (Python 3, `pip install -r tools/requirements.txt`; Wireshark and USBPcap for captures):

| Tool | Does |
| :--- | :--- |
| `d3tool.py` | Every known command from the command line: `info`, `listen`, `brightness`, `mode`, `orientation`, `keytest`, `screensaver`, `gif`, `raw`, `unstick`. `--vid`/`--pid` for another model. |
| `capture.ps1` | Records USB traffic with USBPcap until you press Enter (asks for administrator rights). `-List` shows the hubs. |
| `decode_capture.py` | Turns a capture into a readable list of commands and replies, and saves the pictures and videos inside. |
| `find_commands.py` | Names the official app's functions behind each command from its debug symbols. |
| `hid_caps.py` | Prints a device's HID interfaces and report sizes (read-only). |
| `check_firmware.py` | Reads the official firmware and update lists and says whether anything for the D3 or D5 is published. Never downloads or writes firmware; see [what to do if one appears](docs/protocol.md#if-a-d3-firmware-is-ever-published). |

USB captures contain every device on your PC: keep them local, never attach them to issues.

## Building from source

Requirements: .NET 9 SDK; Inno Setup 6 for the installer.

```powershell
dotnet build CyberAxonDesk.sln -c Debug   # must stay at 0 warnings, 0 errors
dotnet test CyberAxonDesk.sln             # tests that need no D3 (tests/CyberAxonDesk.Tests)
cd CyberAxonDesk
dotnet publish -c Release      # bin\Release\net9.0-windows\win-x64\publish\CyberAxonDesk.exe
cd ..\installer
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" CyberAxonDesk.iss   # dist\CyberAxonDesk-Setup-<version>.exe
```

**Tests** (xUnit, in the test project only; the app has no dependencies) check what can be checked without the device:
the protocol's byte layouts, the tap, long-press and swipe rules, the GIF video container, the OBS password answer,
stored passwords, live keys, update checks, key backups, pages and profiles, night hours, themes, that every text is
translated in every language, and the action list (every icon exists in the font, every action is handled).

**GitHub Actions.** Every push and pull request is built with warnings as errors and tested
(`.github/workflows/build.yml`). A `vX.Y.Z` tag (`beta-vX.Y.Z` for the betas before 1.0.0) builds the installer from
that commit and attaches it to the release with its SHA-256 (`.github/workflows/release.yml`); it refuses a tag that
does not match the app's and the installer's version.

The published exe is self-contained, single-file, **uncompressed and precompiled (ReadyToRun)**. That makes it larger
but its window is ready in under a second, with no splash screen.

Checking the interface without a device:
`CyberAxonDesk.exe --screenshot=shot.png --tab=keys|saver|gif|settings|whatsnew [--select=n] [--lang=it|en]` renders
the window (or that dialog) to a PNG and quits. It never opens the D3, so it also runs while the installed app is open.

**Code map**

| Area | Files |
| :--- | :--- |
| Wire format, replies | `CyberAxonDesk/Device/D3Protocol.cs` |
| HID open/read/write (Win32 P/Invoke, no packages) | `CyberAxonDesk/Device/D3Transport.cs` |
| Connection, keep-alive, set-up, uploads, tap detection | `CyberAxonDesk/Device/D3Device.cs` |
| Pictures, GIF decoding, MJPEG `.mov` writer | `CyberAxonDesk/Media/` |
| Tap, long-press and swipe rules | `CyberAxonDesk/Device/TouchTracker.cs` |
| Keys, actions, live keys, icon rendering | `CyberAxonDesk/Keys/` |
| Main window (split by area) and themes | `CyberAxonDesk/MainWindow.xaml(.cs)`, `MainWindow.Library.cs`, `MainWindow.Editor.cs`, `MainWindow.Media.cs`, `MainWindow.Live.cs`, `Palette.xaml` (colours), `Theme.xaml` (styles), `Themes.cs` |
| Settings and What's new windows | `CyberAxonDesk/SettingsWindow.xaml(.cs)`, `WhatsNewWindow.xaml(.cs)` |
| Strings and release notes (Italian, English) | `CyberAxonDesk/L.cs`; the other languages in `CyberAxonDesk/Lang/*.json`, keyed by the English text |
| Settings, updates, log, open-app shortcut | `CyberAxonDesk/AppSettings.cs`, `UpdateCheck.cs`, `Log.cs`, `GlobalHotkey.cs` |
| Tests | `tests/CyberAxonDesk.Tests/` |
| Installer | `installer/CyberAxonDesk.iss` |

No NuGet packages: WPF, a WinForms tray icon and Win32 calls only.

## Work on it yourself

Anyone can take a copy of this project and test or change it on their own PC, with an AI assistant or by hand.

**With [Claude Code](https://claude.com/claude-code)** (or any other coding assistant): clone the repo and start it in the folder.

```bash
git clone https://github.com/Max028/RayCueCyberAxon-DeskApp.git cyberaxon-desk
cd cyberaxon-desk
claude
```

The repo includes a [CLAUDE.md](CLAUDE.md) with the project's rules, which Claude Code reads on its own. Then ask in plain
words, for example *"build the app and render the keys tab to a PNG"* or *"explain how a GIF is uploaded to the D3"*.
In the browser you can also fork the repo and open your fork at [claude.ai/code](https://claude.ai/code):
reading and editing work there, but building and running a WPF app needs Windows, so test your changes locally.

**By hand**: open the folder in Visual Studio 2022, Rider or VS Code with the C# Dev Kit, build as in
[Building from source](#building-from-source), and check the interface without a device with `--screenshot`.
Anything that talks to the dock has to be tested on a real D3.

To share a change, push it to your fork and open a pull request.

## Contributing

Reports are as welcome as code, above all from **D5 owners**, from anyone running a D3 on a different PC, and from OBS
and Discord users (those actions are still being tested). See [CONTRIBUTING.md](CONTRIBUTING.md). The short version:
- Use the *Device test report* issue form.
- Never attach raw USB captures.
- Test device code on a device.
- Record new device facts in `docs/protocol.md` with how they were verified.

## Code signing policy and privacy

**Releases are not code-signed.** Free signing from the [SignPath Foundation](https://signpath.org) was requested in
December 2026 and declined for now: the Foundation signs projects that already have wide public use, and this one is
still new. It will be requested again later. Meanwhile each release lists its installer's SHA-256, and the app's own
updater checks it before installing.

The policy below is the one signing will follow once it is in place:

- **What is signed**: only the installer and program built by this repository's GitHub Actions workflow
  (`.github/workflows/release.yml`) from the tagged source, never a file built on a personal PC.
- **Team roles**
  - Committers and reviewers: [Max028](https://github.com/Max028) (owner). Changes from anyone else arrive as pull
    requests and are reviewed before merging.
  - Approvers: [Max028](https://github.com/Max028) approves each signing request by hand.
- **Privacy**: this program will not transfer any information to other networked systems unless specifically requested
  by the user or the person installing or operating it. In detail:
  - *Update check* (Settings → Updates, on by default, can be turned off): at most once a day it asks GitHub's public
    API for this repository's latest release. Nothing about you or your PC is sent beyond what any web request carries.
  - *Weather key*: only if you add one, the city name you type is sent to [Open-Meteo](https://open-meteo.com) at most
    every 15 minutes, while that key is on screen ([Open-Meteo's terms](https://open-meteo.com/en/terms)).
  - *OBS keys* talk only to the OBS address you enter (normally this PC). *Website* and *Discord channel* keys open the
    address you give them in your browser or in Discord.
  - No telemetry, no analytics, no accounts. The log (`CyberAxonData\logs`) stays on your PC until you attach it to a
    report yourself.

## Licence and notices

MIT, see [LICENSE](LICENSE). The RayCue icon and wordmark, and the Orbitron font (SIL OFL), are covered separately:
see [NOTICE.md](NOTICE.md). "RayCue" and "CyberAxon" belong to their owner and are used only to name the hardware this
app works with.
