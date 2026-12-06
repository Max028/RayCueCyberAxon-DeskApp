# The official app's plugins, and what CyberAxon Desk does with them

Every action of the official *RayCue CyberAxon* app (Mirabox Stream Dock 3.10.192) is a plugin. This page lists all of
them — the 28 built into the app and the 21 Mirabox store plugins installed on the test PC — with what each action
does and its status in CyberAxon Desk. Read on 2026-11-30 from the plugins' `manifest.json` and language files, and from
the strings of the app itself, without running anything. Plugin code was looked at only to see which interface it uses.

**Status in CyberAxon Desk**

| Mark | Meaning |
| :--- | :--- |
| ✅ | Available: a dedicated action, or the named general action (e.g. *Keyboard shortcut*) does the same job |
| ➕ | Not yet; simple to add with what the app already has |
| 🧩 | Not yet; needs **live keys** (an icon redrawn every second or so: clocks, timers, weather, animations). The D3 can take it (`BAT` per key), the app has no live-key mechanism yet |
| ✖ | Not applicable to the D3 (knobs, Mirabox's other hardware, macOS Touch Bar), or not possible without permission from a third party |

## How plugins work in the official app

- **Format.** A plugin is a folder `<id>.sdPlugin` with a `manifest.json` (actions, icons, states, controllers,
  minimum app version), icons and one language file per language (`en.json`, `it.json`, …). This is Elgato's Stream
  Deck plugin format, renamed: the app calls `connectElgatoStreamDeckSocket(...)` and starts plugins with Elgato's
  arguments (`-port`, `-pluginUUID`, `-registerEvent`, `-info`).
- **Protocol.** Each plugin connects to the app over a local WebSocket. It receives events (`keyDown`, `keyUp`,
  `willAppear`, …) and sends commands (`setImage`, `setTitle`, `setState`, …). Most plugins also have a *property
  inspector*: an HTML settings page the app shows when a key is selected.
- **Three runtimes**:
  - **JavaScript**, run by the app's bundled Node.js (`node\node20.exe`), e.g. Discord, OBS Studio, Premiere;
  - **HTML pages**, run in the app's embedded Chromium (CEF), e.g. weather, calendar, clocks;
  - **native programs**, e.g. *Switch audio devices* (`bin\streamdockSwitchAudio.exe`).
- **Built-in plugins** (in `Program Files (x86)\RayCue_CyberAxon\plugins`) hold only a manifest and icons: their logic
  is inside the app.
- **Controllers.** `Keypad` = a key; `Knob` = a rotary knob (other Mirabox models); `Information` and `SecondaryScreen` =
  the info strip or second screen of other Mirabox models. The D3 has keys only.
- **Store.** Plugins come from Mirabox's store at `space.key123.vip` (Mirabox account) and are unpacked into
  `%APPDATA%\HotSpot\StreamDock\plugins`. The store does not offer CyberAxon-specific plugins.

**Why CyberAxon Desk does not host these plugins.** It would need a WebSocket server, Node.js, and a browser engine
(WebView2) for the HTML plugins and every settings page: the app would become as heavy as the official one, and still
depend on Mirabox's store and account for the plugins. Instead, the useful actions are written into the app directly
(OBS, sound devices, toolbox…), and the rest are covered by its general actions. Hosting Stream Dock/Elgato plugins
remains possible later as an opt-in experiment; see *Possible next steps* below.

## Built-in plugins (28)

| Plugin | Action (official name) | What it does | CyberAxon Desk |
| :--- | :--- | :--- | :--- |
| Browser | Back, Forward, Refresh, Collect | Browser navigation; *Collect* = bookmark the page | ✅ *Keyboard shortcut* (Alt+Left, Alt+Right, F5, Ctrl+D) |
| Brightness | Brightness | Device screen brightness (key or knob) | ✅ brightness slider, and *Brightness +/−* keys (repeat while held) |
| | devsleep | Turns the device screen off | ➕ probably the `sleep` command (not verified on the D3) |
| K1ProLEDLight | LED+, LED−, LEDSPEED±, LEDMODECHANGE, WinqMac | Lights and Win/Mac mode of Mirabox's K1 Pro keyboard | ✖ other hardware; the D3's LEDs follow only its button |
| Mouse event | Mouse event | Click or wheel | ✅ *Mouse event* |
| Multi Action | Multi Action | Several actions in order | ✅ *Multi-action* |
| | Multi Action LunBo | Each press runs the next action of a list (carousel) | ✅ *Carousel* |
| | Multi Action Toggle | Alternates actions | ✅ *Toggle* |
| | ActionWheel, ActionTrigger | Knob variants | ✖ knob |
| | Delay | Pause between steps | ✅ *Wait* |
| Network | UDP | Sends a UDP message (home automation, lighting…) | ➕ |
| OBS Studio (v2) | Record, Stream, Virtual camera, Scene | | ✅ OBS Studio group |
| | Audio Mixer | Mute/unmute a source | ✅ *Source audio on/off* |
| | Source Visibility, Studio Mode, Screenshot, Transition | | ✅ OBS Studio group |
| | 绿幕背景图 UP / DN | Green-screen background up/down (OBS hotkeys) | ✅ *Keyboard shortcut* bound to the OBS hotkey |
| Pages | Previous page, Next page, Go to page | | ✅ |
| | Page Indicator | Key showing the page number | ✅ *Page number* (live key) |
| | change page | Knob | ✖ knob |
| Text (plain.text) | Text | Text on a secondary screen | ✖ other hardware |
| Go back / Create Folder | Go back, Create Folder | A key that opens a sub-page of keys, and the way back | ✅ *Go to page* in, *Back (previous page)* out |
| Scene Shift | Scene Shift | Switches to another saved profile | ➕ (one profile per D3 here; pages cover most uses) |
| Quick Control | Sleep | Sleep or hibernate the PC | ➕ |
| | Switch screen | Win+P | ✅ *Keyboard shortcut* |
| | Speech recognition | Win+H | ✅ *Keyboard shortcut* |
| | Display desktop, Mute, Lower/Increase the volume, Microphone | | ✅ |
| Quick Tool | Calculator, Task Manager | | ✅ |
| | Emoticons | Win+. (emoji panel) | ✅ *Keyboard shortcut* |
| | Mail | Default mail app | ✅ *Open program or file* with `mailto:` |
| | Music | Default music app | ✅ *Open program or file* |
| | Home page | Browser home page | ✅ *Open website* |
| | Notification, Search bar | Win+N, Win+S | ✅ *Keyboard shortcut* |
| | Control panel | | ✅ *Open program or file* with `control.exe` |
| Soundboard | Play Audio | | ✅ *Play a sound* |
| | Stop Audio | Stops all sounds | ✅ *Stop sounds* |
| KnobOperatingGroup | KnobOperatingGroup | Knob | ✖ knob |
| close | Close | Closes an app | ✅ *Close program* |
| Hotkey | Hotkey | | ✅ *Keyboard shortcut* |
| HotkeySwitch | HotkeySwitch | Alternates two shortcuts | ✅ *Alternate two shortcuts* |
| Multimedia | Multimedia | Play/pause, tracks, stop | ✅ |
| | SystemVolume | Knob | ✖ knob (volume keys ✅) |
| Open | Open, OpenApps | App, file or folder | ✅ *Open program or file* |
| Password | Password | Types a stored password | ✅ *Type password* (encrypted with Windows DPAPI) |
| Super Hotkeys | Super Hotkeys | A sequence of shortcuts | ✅ *Multi-action* of shortcuts |
| Text (system.text) | Text | Types a text | ✅ *Type text* |
| Website | Website | | ✅ *Open website* |
| Touchbar | Dispatch Center, Siri, Launchpad, Dictation, DND Mode, … (25 actions) | macOS Touch Bar functions | ✖ macOS; the Windows equivalents (screenshot, show desktop, lock, media, volume) ✅ |
| vMix | Shortcut | vMix shortcut | ✅ *Keyboard shortcut* bound in vMix; vMix's HTTP API ➕ |
| YouTube | Chat Message, Viewers | Posts to a live chat; shows the viewer count | ✖ needs a Google/YouTube API account and sign-in; Viewers also 🧩 |

## Store plugins installed on the test PC (21)

| Plugin (author, version) | Runtime | Actions | CyberAxon Desk |
| :--- | :--- | :--- | :--- |
| Discord (MiraBox 1.0.260804) | JavaScript | Mic mute, Deafen | ✅ through Discord keybinds |
| | | Push to talk, Toggle voice activation | ✅ *Discord push-to-talk* (held while the finger rests on the key); voice activation ➕ through its keybind |
| | | Voice channel, Text channel, Notifications, User volume, Volume, Soundboard, Set audio devices, Camera on/off, Screen share on/off | ✖ these use Discord's local RPC (`discord-ipc` pipe, OAuth scopes `rpc.voice.read/write`) with **Mirabox's Discord-approved client ID**. Discord grants those scopes only to approved applications; this project would need its own approval (borrowing Mirabox's ID is not an option) |
| obs studio (MiraBox 1.0.260826) | JavaScript | record, record pause, stream, virtual camera, replay buffer save, scene, audio mixer | ✅ |
| | | chapter marker, replay buffer on/off, scene collection, profile, source visibility, media source control, studio mode, transition, filter, screenshot | ✅ OBS Studio group |
| | | scene transition (choose the transition) | ➕ one obs-websocket request |
| Switch audio devices (Mirabox 1.0.260814) | native program | Switch audio devices | ✅ *Set audio output/input*, *Next audio output* |
| pr — Premiere Pro (Mirabox 1.0.1) | JavaScript | Copy, Paste, Cut, Play, Delete, Undo, Add Edit, Effects panel, Full screen, Razor, Pen, Rectangle, Ripple edit, Add marker, timeLine | ✅ *Keyboard shortcut* with Premiere's shortcuts (Premiere support was left out on purpose) |
| ETS2 Hotkey (hotspot 1.0.0) | built-in hotkeys | 15 Euro Truck Simulator 2 controls (ignition, cruise, lights, wipers, gears, indicators…) | ✅ *Keyboard shortcut* with the game's keys |
| emoji (MiraBox 1.0.0) | JavaScript | emoji, emoji send | ✅ *Type text* types emoji too |
| Emoticons (MiraBox 1.0.0) | JavaScript | Library, Select | ➕ pictures to paste in chats |
| lyrics (MiraBox 1.0.0) | JavaScript | Lyrics display | 🧩 and a lyrics source |
| musicalrhythm (MiraBox 1.0.0) | JavaScript | Spectrum 1–5 (图谱) | 🧩 audio spectrum on the keys |
| MusicalRhythm (MiraBox 1.0.0) | HTML | MusicalRhythm | 🧩 |
| Useful notes (HotSpot 1.0.2) | HTML | Remember things, Record to-do | ✅ *Note or reminder* live key |
| calendar / Calendar (HotSpot 2.0.0, two copies) | HTML | Today's date | ✅ *Clock* live key, date format |
| DateTime (MiraBox 2.0.0) | HTML | Date and time | ✅ *Clock* live key |
| Time (MiraBox 1.0.0) | HTML | Time, Stopwatch, Timer | ✅ live keys |
| Time Options (HotSpot 2.0.1) | HTML | World time, Timer, Countdown | ✅ live keys (*World time*, *Timer*, *Countdown to a date*) |
| Weather query (MiraBox 2.0.260818) | HTML | Weather for a city | ✅ *Weather* live key (Open-Meteo) |
| Screensaver (MiraBox 1.0.260313) | HTML | Animated pictures across the keys | 🧩 (not the D3's own screensavers, which the app already handles) |
| Eat Gold Coins, Water tank, Pigment mixing (MiraBox) | HTML | Small animations and games on the keys | 🧩 |

## Possible next steps

In order of usefulness for the D3, each independent of the others:

Done in 0.9.5: the other OBS actions, folders (*Go to page* + *Back*), and live keys (clock, stopwatch, timer, page
number, OBS recording/streaming state, world time, countdown to a date), brightness keys, stop sounds, Discord
push-to-talk, carousel, and a program's own volume (up, down, mute: not in the official app).

Done in 0.9.6: weather, notes with reminders, CPU/RAM/temperature and the microphone's state as live keys, each key's
colours and text size, a library of ready-made icons, and the official app's 13 languages.

Done in 0.9.8: Discord push-to-mute, voice activity, streamer mode, overlay and overlay lock (all through Discord's own
keybinds) and a key that opens a channel or chat from its link.

Done in 0.9.7: OBS's on/off keys show their state, a key chooses OBS's transition, and a "Now playing" key (title and
cover from Windows' media session, which the official app has no plugin for). Live keys are one mechanism
(`Keys/LiveKeys.cs`), so more of the 🧩 rows are each a new face there.

Still open, each independent of the others:

1. **Small additions**: UDP message. (PC sleep and shutdown keys were left out on purpose: too easy to press by mistake.)
2. **Hosting Stream Dock/Elgato plugins** (opt-in, experimental): only if people ask for it, for the reasons above.
