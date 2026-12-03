# RayCue CyberAxon D3 — USB protocol

Reconstructed in November 2026 from USB captures of the official app (RayCue CyberAxon 3.10.192, a rebranded Mirabox
Stream Dock) and verified command by command on a D3. "Verified" below means tried on the device with the result seen
on its screen; everything else says how sure it is. How to repeat any of this: [porting-a-new-model.md](porting-a-new-model.md).

## Device

- USB `0600:3002`, product string `HOTSPOTEKUSB HID DEMO`, model `20GBA9901` (official app config), firmware/version `0x0002`.
- Composite: interface 0 = vendor HID (usage page `0xFFA0`, output reports 1025 bytes, input 513, report ID 0;
  EP OUT `0x03`, EP IN `0x82`), interface 1 = a HID keyboard (not used).
- The 2.4" touchscreen is one 320 × 240 panel showing one of three screens: the 12 keys (4 × 3), the screensavers, the GIF.
- The dock's button: first press turns the LEDs off, second press turns the screen and touch off, which removes only
  the `0600:3002` controller from USB. Verified by logging USB devices every second: hubs, USB-A/USB-C ports (two sticks
  plugged in), network and card reader stayed connected and working with the screen off and no app running.
- The LEDs follow only the button. `LBLIG <value>` (found in the official app next to a "Led:" log line) did nothing on the D3.

## Firmware and the official software (static analysis, 2026-11-30)

Read from the official installer and the installed app without running either; the two small JSON files below were
fetched once, read-only. No firmware was downloaded, nothing was sent to the device.

- **Installer.** `RayCue_CyberAxon-Installer_Windows.exe` from RayCue's store (Shopify delivery) is an Advanced
  Installer bootstrapper, signed by *Shenzhen An Rui Xin Technology Co., Ltd.*, version 3.10.192.0530, files dated
  2025-06-20. Its MSI and CAB sit in the overlay with the first 512 bytes of each XORed with `0xFF`. All 1,078 distinct
  file contents are byte-identical to the installed 3.10.192 (SHA-256): same build, no update. The MSI installs per
  machine (`ALLUSERS=1`, `Program Files (x86)`), writes the HKCU Run value `RayCue CyberAxon` = `--RunInBackground`
  with no opt-out, and registers Mirabox's `.sdPlugin`, `.SDProfile`, `.streamDockProfile`, `.SDICON` and
  `streamdock://`. Only standard Advanced Installer custom actions; no driver, no service, no firmware step.
- **Firmware updater.** `FirmwareUpgradeTool.exe` is ArtInChip's *Upgrade Command Line Tool* (Qt GUI, libusbK/HID):
  it writes a local AIC `.img` image chosen by the user and has no URL of its own. So the D3's screen controller is very
  likely an **ArtInChip** SoC; Mirabox's other ArtInChip dock image is named `d13x_…`, i.e. the D13x family (inferred).
- **Where firmware would come from.** The main app embeds one `SDCoreConfiguration.json` per reseller brand (45 brands
  in its Qt resources: AJAZZ, Redragon, fifine, …). RayCue's entry supports only `CyberAxonD3` and points to
  `https://cdn1.key123.vip/Custom/RayCue/firmware/firmware-version-check.json` (firmware) and
  `…/Custom/RayCue/version/app-version-check-Windows.json` (app). `cdn1.key123.vip` is Mirabox's Alibaba Cloud OSS
  bucket in Shenzhen. On 2026-11-30 **both RayCue files returned 404**: RayCue publishes neither firmware nor app
  updates. Mirabox's generic list (`/StreamDock/firmware/firmware-version-check.json`) names only MBox-N1
  (`d13x_N1-HID_01.011.img`) and VSD K1 Pro, not the D3. No public D3 firmware exists that we could find.
- **No D5.** The official app knows no CyberAxon model other than the D3 (no `D5` in its device tables, images or brand
  configuration), and no D5 app could be found. The D5's screen is most likely driven by the dock itself (inferred,
  see [porting-a-new-model.md](porting-a-new-model.md)).
- Internal build path in the app's debug info: `D:\StreamDock6.12\sdproject\release\RayCue_CyberAxon\` (Mirabox's
  Stream Dock code base, branch 6.12).

These addresses are kept, switched off, in `CyberAxonDesk/Device/FirmwareSource.cs`. Nothing in the app reads them.

## Host → device (EP 0x03)

1024-byte payloads. Commands: `43 52 54 00 00` (`CRT\0\0`), a three-letter ASCII name at bytes 5–7, arguments from
byte 8, zero padding. Single values sit at byte 10.

| Command | Arguments (from byte 8) | Meaning | Status |
| :--- | :--- | :--- | :--- |
| `CONNECT` | — | keep-alive; the official app sends it every 10 s | verified |
| `DIS` | — | wakes the screen; sent with `QUC` when the official app opens the device | verified (after `HAN`, 2026-12-02) |
| `HAN` | — | **screen off**; the controller stays on USB, touch and commands keep working, `DIS` brings it back | verified (2026-12-02, below) |
| `QUC` | `4D 44 11 11 00 11 00 11` | opening handshake of the official app, meaning unknown | copied as is |
| `MOD` | `00 00 <'1' / '2' / '3'>` | screen: screensaver / keys / GIF | verified |
| `SET` | `00 00 00 <01 / 00>` | orientation stored in the device: `01` screen on the left (usual), `00` turned round; the device flips the whole scene itself | verified |
| `LIG` | `00 00 <0–100>` | screen backlight in percent; **0 is the dimmest level, not off** (verified 2026-12-02: with `LIG 0` sent on Windows+L and on sleep, the screen stayed lit, dimmed) | verified |
| `CLE` | `00 00 00 <key 1–12 / FF>` | clear one key / all keys | verified |
| `BAT` | `<length, 4 bytes big-endian> <key 1–12>` | key icon: the JPEG follows in raw 1024-byte packets, last one zero-padded | verified |
| `LOG` | `<length, 4 bytes big-endian> <slot 1–3>` | screensaver stored in the device: the JPEG follows in raw packets | verified (timing below) |
| `STP` | — | apply; after a GIF upload the device restarts on it | verified |

Found in the official app (named through its shipped debug symbols, `tools/find_commands.py`) but not used here:
`GUI` + `'W'`/`'M'` (Windows/Mac mode of Mirabox's K1 Pro keyboard), `fix` (`SDDeviceDisplayWidget::onShowTransferMode`),
`KEYNUM` (theme replacement window), `sleep` (the "screen off" key action, most likely `HAN` on the wire: what the
official app sends when it closes, which turns the D3's screen off), `LBLIG` (LED bar of other models). There is **no command to pick which
screensaver is shown**: only a swipe on the device does it, and the device does not report which one is on.

### Screen off and on (verified 2026-12-02)

`LIG 0` only dims the backlight to its lowest level. `HAN` (named after the Mirabox protocol family, where it is the
"sleep" next to the "wake" `DIS`) turns the screen off. Verified with the app closed: `tools/d3tool.py raw "CRT\0\0HAN"`
turned the screen off while `0600:3002` stayed on USB (unlike the dock's button, which removes it); `raw "CRT\0\0DIS"`
turned it back on. Neither sends a reply. The app uses them while Windows is locked or asleep.

### Pictures

- Every picture travels as a baseline JFIF JPEG, 4:2:0, **turned 90° anticlockwise**: key icons 64 × 64, screensavers
  and GIF frames 320 × 240 as seen, i.e. 240 × 320 on the wire (ffmpeg `transpose=2`). Verified for all three.
- Keys are numbered 1–12 left to right, top to bottom, as seen with the screen on the left. Verified with numbered icons.
- After `MOD '2'` the key screen stays blank until the icons are sent again (`BAT`…, `STP`).
- The time off (`HAN`) empties the key screen: after `HAN` then `DIS` alone, swipes went between screensaver and GIF
  only (seen 2026-12-02). Icons sent **while the screen is off**, as `BAT`… `STP` with no `MOD`, are kept: after `DIS`
  the screen came back straight on the GIF it was on, with no flash, and a swipe reached the new icons (verified the
  same day with numbered test icons). Redrawing them after `DIS` through `MOD '2'` flashed the keys over the GIF or
  screensaver instead.
- **That works on the GIF screen only.** On the screensaver, `BAT` with no `MOD` draws the icons over the screensaver
  picture, and after `DIS` they stayed there (seen 2026-12-02 after a lock and unlock on the screensaver).
- On the screensaver, `MOD '2'`, icons, `STP`, `MOD '1'` while the screen is off, then `DIS`: the screensaver comes
  back clean and the key screen stays in the swipe rotation, but **empty** (black): icons sent while off are not
  kept there (verified 2026-12-03 with red numbered test icons). The app redraws them when the user swipes to the keys.
- The same without icons and without pauses (`MOD '2'`, `STP`, `MOD '1'`, `DIS` back to back) gives the same result:
  clean screensaver, key screen reachable both ways, so the screen comes back at once. Adding `CLE FF` while off changes
  nothing. The empty key screen then shows what was left on it (the screensaver picture, reached bottom to top): the
  screensaver and the keys seem to share one drawing surface, the GIF does not (inferred from these tests).
- `MOD '3'` (GIF) turns the screen on even after `HAN`: a GIF, icons, screensaver sequence sent while off was seen on
  screen as a quick flash of all three (2026-12-03).
- Showing the screensaver erases the key icons: icons seen on the key screen were gone after `MOD '1'` and a swipe
  back to the keys (same test). This is also why the app redraws the keys whenever the device reports a swipe to them.
- Connecting with `CLE FF` and no icons leaves the key screen empty, and the device then drops it from its swipe rotation.
- `CLE FF` is the only command that clears the key screen's background. Without it, keys reached from the screensaver
  show the frozen screensaver picture behind the icons, and `CLE <key>` does not clear it (seen 2026-12-03). `CLE FF`
  then the icons, sent as the user swipes to the keys, gave a black background and no jump back in 11 arrivals from
  both directions (verified 2026-12-03 with a script, user watching).
- On 2026-12-02 the D3 twice left the keys for the screensaver ~0.9 s after such a redraw; it did not happen again in
  the test above. It was most likely caused by the state the D3 was in after that evening's screen-off experiments,
  not by `CLE FF` itself (inferred; the earlier note blaming `CLE FF` was wrong).
- A `MOD` sent straight after the icons' `STP` is ignored: the D3 stays on the keys. Waiting ~1 s first works.
  Verified by restarting the app with the screensaver as start screen: without the pause the D3 stayed on the keys,
  with it the screensaver came up at once.

### Screensaver upload (verified)

`MOD '1'` → wait ~0.5 s → `LOG <length> <slot>` → **wait ~3 s** → JPEG packets → device answers `ACK OK 00 00`
0.1–1 s after the last packet → **wait until ~8 s after the last packet** → `STP`.

- The device does not answer the header but needs the pause: data sent at once was lost and left it waiting.
- The acknowledgement means "received", not "stored": `STP` straight after it corrupted the slots (black screensaver
  screen, frozen swipes). They were recovered by rewriting all three with the timing above.
- 2.8 KB to 71 KB pictures worked. The official app waits 3 s for an answer to the header, then ~20 s for one after the
  data, resends the whole picture up to 7 times and gives up at 99 %.

### GIF upload (verified)

1. `MOD '3'`, wait ~0.5 s.
2. Raw packet `4D 5F 56 AA` (`M_V\xAA`) → device answers `ACK OK`.
3. Raw packet `4D 5F 56 00` + file length, 8 bytes big-endian → device answers `ACK TF … 08` (byte 13 = 8: the window).
4. The video in 1024-byte packets, in groups of 8, each followed by a wait of up to 2 s for a reply; while writing the
   device sends `ACK CB OK`.
5. `ACK OK` at the end, then `STP`: the device leaves USB, restarts and plays the new GIF.

The video is a QuickTime `.mov` (`ftyp qt`, `wide`, `mdat`, `moov` at the end) of Motion-JPEG frames (`jpeg`,
240 × 320, yuvj420p) with per-frame durations; both an ffmpeg file and the one `MjpegMov.cs` writes played. Up to
370 KB was tested; the real limit is unknown.

Faults of the official app found on the way: it writes its temporary `output.mov` into its `Program Files` folder
(hence *OpenFileError* without administrator rights); it sends ~160 packets then stalls 10 s waiting for a reply that
never comes, and the device drops the transfer (the 99 % timeout); it gives every frame 60 s (a 1.2 s GIF became a
20-minute video and froze the GIF screen).

## Device → host (EP 0x82)

512-byte payloads: `41 43 4B 00 00` (`ACK\0\0`), a two-letter kind at bytes 5–6, data at bytes 9 and 10.

| Report | Meaning |
| :--- | :--- |
| `OK <key 1–12> 01` | finger down on a key |
| `OK <key> 02` | finger moving (a swipe) |
| `OK <key> 00` | finger up |
| `OK <'1' / '2' / '3'> 00` | the user swiped to another screen (screensaver / keys / GIF) |
| `OK 00 00` | transfer accepted (screensaver data, GIF start, GIF end) |
| `TF … 08` | answer to the GIF length (window of 8 packets at byte 13) |
| `CB OK` | GIF being written |

- A tap is `01` then `00` on the same key with no `02` between; a long press is the same with more time between.
  `01` arrives as the finger touches and `00` as it lifts, with nothing between while it rests (measured 2026-12-02 with
  a listen-only script: holds of 2.3 s and 1.7 s gave `01` then `00` 2265 ms and 1710 ms later; a quick tap 90 ms).
  So "hold to repeat" is timed by the app from the `01` (verified the same day: a held volume key raises the volume
  continuously until the finger lifts).
- A swipe is `01`, several `02`, **no** `00`, then the screen report. Only taps should run actions.
- Swipes between the three screensavers send nothing.
