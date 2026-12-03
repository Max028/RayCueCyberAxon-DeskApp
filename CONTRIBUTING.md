# Contributing

Thanks for helping. The most useful contributions are reports and support for other models (the CyberAxon D5 first).

## Report what works

Open a **Device test report** issue (template provided). Include the hardware ID of the `MI_00` input device and what
you tried. A short report is fine. Do not attach raw USB captures (`.pcap`): they contain every USB device of your PC;
paste the text output of `tools/decode_capture.py` instead.

## Report a bug

The app is a beta. Use the **Bug report** form: version (bottom of the left panel), device, what you did and what the
app and the D3's screen did. Say whether the official RayCue app was running: two apps at once fight over the device.

## Add a model

Follow [docs/porting-a-new-model.md](docs/porting-a-new-model.md): identify, try the D3 commands, capture the official
app, verify, then change the code. If you work with an AI assistant, point it at [CLAUDE.md](CLAUDE.md): it holds the
code map, the build commands and the device safety rules.

## Pull requests

1. Build with 0 warnings and 0 errors and pass the tests: `dotnet build CyberAxonDesk.sln -c Debug`, then
   `dotnet test CyberAxonDesk.sln`. GitHub Actions runs both on every pull request.
2. Test on the hardware you have, and say in the pull request what you tested on which device. A change to device code
   that was not run on a device is a draft.
3. Keep the D3 working: if you cannot test on a D3, keep your change behind the model it is for.
4. New user-visible text goes in `L.cs`, in Italian and English.
5. New device facts go in `docs/protocol.md`, with how they were verified.
6. No firmware commands, no new runtime dependencies, nothing sent to the device on exit.

By contributing you agree that your contribution is licensed under the MIT License of this repository.
