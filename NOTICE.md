# Notices

## Independent project

CyberAxon Desk is an independent, free and open-source project. It is **not affiliated with, endorsed by or supported
by RayCue**, by Mirabox, by HotSpot or by the authors of any other app mentioned here. "RayCue" and "CyberAxon" are names
and trademarks of their owner and are used only to identify the hardware this app works with.

## Artwork

`CyberAxonDesk/Assets/app.ico` and `logo.png` are the icon of the official RayCue CyberAxon app (its
`CoreConfiguration/App-logo.png`, resized into a multi-size icon). `raycue-wordmark.png`, shown in the title bar, is the RayCue wordmark. The drawing of the dock in the main window is a new
vector drawing modelled on the device picture of the official app. They remain the property of their owner, are
included only to identify the hardware this app works with, and are **not** covered by this repository's license.
Rights holders who want them removed can open an issue and they will be taken down.

## Font

`CyberAxonDesk/Assets/Fonts/Orbitron-Bold.ttf` is Orbitron Bold by The League of Moveable Type (Copyright 2018 The
Orbitron Project Authors), unmodified, under the SIL Open Font License 1.1 (`Assets/Fonts/OFL.txt`). It is used only for
the "CYBERAXON D3" heading, the closest open font to the lettering on RayCue's product artwork.

## Prior work

The command layout (`CRT` commands, 1024-byte packets) belongs to the Mirabox Stream Dock family, which other projects
have reverse-engineered for other models ([mirajazz](https://docs.rs/crate/mirajazz), mirabox-streamdock-node). No code
from them is used: the D3's commands, timings, touch events and GIF transfer were captured and verified on the device
for this app, which is built on the same structure as Hakugei Desk, Tanchjim Desk and Leteciel Desk.
