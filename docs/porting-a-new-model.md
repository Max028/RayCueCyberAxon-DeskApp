# Adding a new model (the CyberAxon D5, or another RayCue / Mirabox dock)

This is how the D3 was made to work, step by step, so that whoever owns another model can do the same, by hand or
with an AI assistant (see [CLAUDE.md](../CLAUDE.md)), and send the result back. Expect an afternoon.

RayCue says the **D5** is the D3's dock with a different screen: a real-time display (system data) instead of keys.
So the USB side may be identical, the screen protocol probably differs in part. Nothing below assumes either.
What is known (2026-11-30): the D3's official app (3.10.192) knows no D5 at all, and no D5 app could be found online
(RayCue's site and store listings offer none). Listings describe the D5 screen as showing charging power, port and
connected-device status, and the resolution and refresh rate of connected monitors: all things the dock's own chips
know without a PC. So the D5's screen is most likely driven by the dock itself (an inference, not confirmed). If so, the
D5 may expose no `MI_00` vendor interface at all, or one that accepts only part of the D3's commands. Step 1 below
answers that first; if RayCue does supply an app with the D5, capture it.

## What you need

- The device, the official RayCue app installed (it is the reference: everything is copied from what it sends).
- Windows 10/11, the .NET 9 SDK, Python 3.
- Wireshark + USBPcap for captures: `winget install WiresharkFoundation.Wireshark`, `winget install desowin.USBPcap`,
  then restart Windows once (the USBPcap driver loads at boot).
- `pip install -r tools/requirements.txt`

## Rules that keep the device safe

1. **Never touch firmware.** The official app ships `FirmwareUpgradeTool.exe`: do not run it from scripts, do not send
   anything you saw near it. No command found so far writes firmware; keep it that way.
2. **One program talks to the device at a time.** Close CyberAxon Desk (tray icon → Exit) and the RayCue app (end it in
   Task Manager: closed normally it turns the screen off) before running a tool, unless you are capturing the RayCue app itself.
3. **Copy, then vary.** Send exactly what the official app sent, with its timing, before changing anything.
4. **If the screen freezes**: `python tools/d3tool.py unstick`, else the dock's button twice (screen off) and twice
   (on). A device left half-way through an upload waits for data until it gets `STP` or a restart.
5. **Storage takes time.** On the D3 a screensaver needs ~3 s after its header and ~8 s after its data before `STP`;
   faster corrupted the slots (they were rewritten to recover). Treat every new upload kind as slow until proven otherwise.

## 1. Identify it (read-only)

- Device Manager → the model's *USB input device* entries → *Details → Hardware IDs*: note `VID_xxxx&PID_yyyy` and
  which one has `MI_00`. The D3 is `0600:3002`, product `HOTSPOTEKUSB HID DEMO`.
- `python tools/hid_caps.py xxxx:yyyy` prints each interface's report sizes. The D3's vendor interface is MI_00, usage
  page `0xFFA0`, **in=513 out=1025** (report ID included). Same sizes = same transport, a very good sign.
- The official app's config shows how it names the model: `%APPDATA%\HotSpot\StreamDock\config\StreamDockConfig.ini`
  (`DeviceUUID=CyberAxonD3`, model `20GBA9901` in the profile `manifest.json`).

## 2. Try what the D3 does

The app can open the model as an experiment: add `"ExtraDevices": ["xxxx:yyyy"]` to `CyberAxonData\settings.json` or
start it with `--device=xxxx:yyyy`. It opens the ID only if the report sizes match, and says *experimental model*.
Or, closer to the metal, `python tools/d3tool.py --pid yyyy <action>`:

| Check | Command | Expected on a D3 |
| :--- | :--- | :--- |
| Brightness | `brightness 20`, then `100` | screen dims and comes back |
| Touch events | `listen 60`, then tap and swipe | `OK <key> 01/00` per tap; swipes `01, 02…` then `OK '1'/'2'/'3'` |
| Screen modes | `mode screensaver` / `keys` / `gif` | the screen switches |
| Orientation | `orientation right`, then `left` | whole scene flips 180° |
| Key icons | `keytest` | numbers 1–12 left to right, top to bottom, arrows up |
| Screensaver | `screensaver pic.jpg 3` | `acknowledged`, slot 3 shows it (swipe) |
| GIF | `gif video.mov` | device restarts and plays it |

Write down what each did. Whatever does not behave like the D3 is what the captures in step 3 must explain.

## 3. Capture the official app

For each feature of the official app (especially the real-time display on the D5):

```powershell
powershell -ExecutionPolicy Bypass -File tools\capture.ps1 -Out d5-realtime.pcap
# use ONE feature in the RayCue app for a minute, then Enter
python tools\decode_capture.py d5-realtime.pcap --pid yyyy --out decoded-realtime
```

The decoder prints every `CRT` command with its argument bytes and every reply, and saves the images or videos inside
`BAT` / `LOG` / `M_V` transfers. If it says the descriptor is missing, re-plug the dock while recording, or pass `--addr`
(from `tools\capture.ps1 -List`). Keep notes with timestamps of what you clicked: the gaps tell commands apart.

What to look for:

- **New command names** (three letters after `CRT\0\0`) and where their values sit (the D3 puts single values at byte 10).
- **Repeated packets** at a steady rate: live data is likely streamed, like the GIF frames or the key icons.
- **Timing**: pauses the app makes before data, and what the device answers (`ACK…`).
- `python tools\find_commands.py` names the official app's function behind each command (it ships its debug symbols),
  e.g. `SDDeviceDisplayWidget::onShowTransferMode` for `fix`. Useful to guess meanings.

## 4. Verify, then put it in the app

Reproduce each finding with `d3tool.py raw "CRT\0\0XYZ" 10=value` before writing app code. Then:

| What | Where |
| :--- | :--- |
| Command bytes, report parsing | `CyberAxonDesk/Device/D3Protocol.cs` |
| USB matching (VID/PID, report sizes) | `CyberAxonDesk/Device/D3Transport.cs` (`AcceptedIds`, `Match`) |
| Connection, set-up, uploads, timings | `CyberAxonDesk/Device/D3Device.cs` |
| Picture rotation and sizes | `CyberAxonDesk/Media/ScreenImage.cs`, `GifVideo.cs`, `MjpegMov.cs` |
| Window, tabs, the device drawing | `CyberAxonDesk/MainWindow.xaml(.cs)` |
| Every user-visible string (Italian, English) | `CyberAxonDesk/L.cs` |
| What was found | `docs/protocol.md` (add a section for the model) |

A model that is confirmed goes from the opt-in list to a built-in entry next to the D3 (`D3Transport.AcceptedIds`),
with its differences kept in one place rather than spread as `if` statements. Features it lacks (a D5 may have no keys)
should hide, not fail.

## 5. Send it back

Open a *Device test report* issue first (even "brightness works, keys do nothing" helps), then a pull request — see
[CONTRIBUTING.md](../CONTRIBUTING.md). Do **not** attach raw `.pcap` files: they hold every USB device of your PC.
Paste the decoder's text output, and the device's hardware ID.
