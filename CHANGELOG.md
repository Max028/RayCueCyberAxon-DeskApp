# Changelog

Published versions are on the [releases page](https://github.com/Max028/RayCueCyberAxon-DeskApp/releases). Between the
published versions the app went through several internal versions (0.6.1–0.9.4, then 0.9.6–0.9.8): each was installed
and tested on a real D3 but not released. They are listed here so the history is complete. Version numbers follow the
usual rule: new features raise the middle number, fixes the last one. From 1.0.0 the app is stable (tags `vX.Y.Z`);
the versions before it were betas (tags `beta-vX.Y.Z`).

## 1.0.0 (stable, 2026-12-06)

Published. The first stable version: it contains everything from the internal versions 0.9.6, 0.9.7 and 0.9.8 below,
reviewed, plus:

- The version number is shown only in *Settings → About* (no longer at the bottom of the window).
- **OBS and Discord actions are still being tested**: they may not work in every case. The key editor says so under
  each of them, and problems can be reported from *Settings → Report a problem*.
- Clean-up: unused strings and code removed; translations checked in all 13 languages.
- Day names on clock keys and numbers in messages follow the app's language, not Windows' (an English app on an
  Italian Windows showed "dom 6" and "1,5 s"); Arabic dates stay in the Gregorian calendar.
- README checked from top to bottom and its screenshots taken again.
- Installer: Setup closes a running copy by itself (through a new Quit event of the app; older versions are ended)
  instead of asking you to; an existing installation is updated in its folder without asking which folder to use; the
  desktop shortcut is offered ticked; *Uninstall CyberAxon Desk* is in the Start menu as well.
- Releases: stable tags `vX.Y.Z` build `CyberAxonDesk-Setup-X.Y.Z.exe`; the in-app update check finds both these and
  the old beta tags. The README has a code signing policy and privacy section, for the code-signing request to the
  SignPath Foundation (releases are not signed yet).

## 0.9.8 (internal)

- **Discord**: push-to-mute (while the finger rests on the key), voice activity on/off, streamer mode, overlay and
  overlay lock, all through Discord's own keybinds, and a key that opens a channel or chat from its "Copy Link".
- **Profiles**: several sets of pages, each with its own keys; switch from the menu above the pages or with a key
  (*Switch to a profile*, *Next profile*). The main profile stays in profile.json, the others in `profiles\`; all of them
  go into the keys' export.
- **Night brightness**: a lower level between two times; meanwhile the slider and the brightness keys change it.
- **Long-press time**: 0.3, 0.4, 0.5, 0.7 or 1 s (Settings → Keys); only these can be chosen.
- **Themes**: dark, soft light (grey-green, not white), and dark or light glass on Windows 11 (the window's acrylic
  backdrop blurs what is behind it). Applied at the next start; the D3's screen and keys stay dark in every theme.
- **What's new** lists everything since the version last opened, so an update from 0.9.5 shows 0.9.6 and 0.9.7 too.

## 0.9.7 (internal)

- **Screen off when the PC is idle**: after 5–60 minutes without mouse or keyboard (Settings, off by default) the
  D3's screen turns off; the next input on the PC or touch on the D3 lights it again, and that touch runs nothing.
- **OBS**: the on/off keys (source, filter, source audio, studio mode, virtual camera, replay buffer) turn green while
  on in OBS, red for a muted source, polled every 3 s over one connection; a new key chooses the transition.
- **Now playing**: a key with the title and cover of what is playing in Windows (Spotify, browsers, players); a tap
  pauses or resumes it. Read from Windows' media session directly, without adding the Windows SDK to the app.
- Tried and not built: keys spanning several slots. The D3's gaps between keys are uneven (16 px between columns,
  about 8 between rows), and the background behind the keys is the last screensaver shown, which cannot be chosen.
  Details in docs/protocol.md.

## 0.9.6 (internal)

- **Key look**: each key can have its own colour, icon and text colour, and small, normal or large text.
- **Icon library**: about 110 ready-made icons (*Change icon → Icon from the library*), besides your own pictures.
- **New live keys**: CPU use, RAM use or temperature; a note with an optional daily or dated reminder (the key turns
  red and rings until tapped); the weather in a city (Open-Meteo, only the city's name is sent).
- **Microphone key**: red while the microphone is muted, also when another program mutes it.
- **13 languages**, those of the official app: German, Spanish, French, Portuguese, Polish, Russian, Japanese,
  Korean, Simplified and Traditional Chinese and Arabic (right to left) join Italian and English.

## 0.9.5 (beta, 2026-12-03)

Published. It contains everything from 0.6.1 to 0.9.4 below, plus:

- **New actions**: carousel (one action per press, round and round, any number of actions), D3 brightness up and
  down (keep changing while held), stop the sounds the keys play, a program's own volume up, down and mute (as in
  Windows' Volume Mixer), Discord push-to-talk (you talk while your finger rests on the key).
- **New live keys**: world time (16 cities, daylight saving included) and countdown to a date (days, then hours).
- **Arranging keys and pages**: drag a key onto another to swap them; copy, cut, paste and clear keys (right-click,
  or Ctrl+C, Ctrl+X, Ctrl+V, Del); duplicate a page or move it left or right (right-click its number).
- **Settings**: a shortcut that opens the app from any program; reset settings to how they were at first start.
- **What's new**: the first time the window opens after an update, a short list of what changed.
- `--screenshot` can also render the Settings and What's new windows, and runs beside an open copy of the app.

## 0.9.4 (internal)

- Waking the D3's screen on the screensaver is clean: no flash of the keys or of the GIF. While the screen is still off,
  the app sends `MOD '2'`, `STP`, `MOD '1'`, then `DIS`.
- Keys reached from the screensaver have a black background again. They used to show the frozen screensaver: `CLE FF`
  is the only clear for the key background and must stay.

## 0.9.3 (internal)

- Waking the D3's screen on the GIF is clean: the key icons are sent while the screen is still off, then `DIS`. The
  keys no longer flash before the GIF.
- After a lock or sleep the D3 comes back on the screen you left. The start screen setting applies only when the app
  starts.

## 0.9.2 (internal)

- The D3's screen really turns off while the PC is locked or asleep (`HAN`), and back on when you unlock (`DIS`).
  `LIG 0` was tried first: it only dims the screen.
- Swiping to the keys after the screen comes back on redraws them: they were missing.

## 0.9.1 (internal)

- **Hold to repeat**: volume up and down keep going while the key is held, also when the same action is the key's
  long-press action.

## 0.9.0 (internal)

- **Live keys**: clock (time, with seconds, or date), stopwatch and timer (tap to start or stop, hold to reset; the
  timer rings), page number; OBS's record and stream keys show the running time while active.
- **Long press**: holding a key for half a second runs a second action of its own.
- **Folders**: *Back* returns to the previous page, so *Go to page* plus *Back* make folders.
- **A page per program**: a page linked to a program comes up while that program is in front.
- **More OBS actions**: pause recording, replay buffer on/off, chapter marker, show/hide a source, filter on/off,
  media control, studio mode, transition, OBS screenshot, scene collection, profile.
- **The D3's screen goes dark while the PC is locked** (a first version that only dimmed it, fixed in 0.9.2).
- **Keyboard access** in the action library: Tab, Enter and Space.
- The main window's code was split into smaller files.

## 0.8.1 (internal)

- The language menu showed empty boxes instead of text: menus and tooltips now use the app's font.

## 0.8.0 (internal)

- **Settings window** (gear in the title bar or the notification-area menu): language, start with Windows, close to
  the notification area, update check, data and log folders, export and import of the keys, about.
- **Updates from the app**: at most once a day, if left on, it asks GitHub for a newer release. *Download and install*
  checks the installer's size and SHA-256 before running it, then installs silently and reopens the app.

## 0.7.0 (internal)

- **Log for bug reports** (`CyberAxonData\logs`), with your user folder hidden; errors nobody caught are logged and
  shown instead of closing the app.
- **Automatic tests** (no device needed) and GitHub builds: every push is built and tested, and a `beta-vX.Y.Z` tag
  builds the installer for the release.

## 0.6.1 (internal)

- The action groups' icons are drawn again: some code points were missing from the icon font.

## 0.6.0 (beta, 2026-11-30)

Published. OBS Studio actions through OBS's own WebSocket server, Discord mute and deafen through its keybinds, sound
devices (choose or cycle the audio output and input), the official app's toolbox (close a program, mouse click or
wheel, type text, type a stored password, alternate two shortcuts…), action groups that fold, and *Start with
Windows* through a Startup-folder shortcut (Windows 11 skips the registry entry of unsigned programs; the old entry is
moved over on update).

## 0.5.0 (beta, 2026-11-29)

Published. First release: key pages and actions, the three screensavers, the GIF, brightness, orientation, the start
screen and the notification area, in Italian and English.
