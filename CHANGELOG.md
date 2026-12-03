# Changelog

Published versions are on the [releases page](https://github.com/Max028/RayCueCyberAxon-DeskApp/releases). Between
0.6.0 and 0.9.5 the app went through several internal versions: each was installed and tested on a real D3 but not
released. They are listed here so the history is complete. Version numbers follow the usual rule: new features raise
the middle number, fixes the last one.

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
- *Start with Windows*: an app that still had the registry entry used before 0.6.0 moves it to the Startup-folder
  shortcut by itself when it starts, keeping it on or off as it was (Windows 11 skips the registry entry of unsigned
  programs).

## 0.6.0 (beta, 2026-11-30)

Published. OBS Studio actions through OBS's own WebSocket server, Discord mute and deafen through its keybinds, sound
devices (choose or cycle the audio output and input), the official app's toolbox (close a program, mouse click or
wheel, type text, type a stored password, alternate two shortcuts…), action groups that fold, and *Start with
Windows* through a Startup-folder shortcut.

## 0.5.0 (beta, 2026-11-29)

Published. First release: key pages and actions, the three screensavers, the GIF, brightness, orientation, the start
screen and the notification area, in Italian and English.
