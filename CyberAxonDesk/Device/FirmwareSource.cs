namespace CyberAxonDesk.Device;

/// <summary>
/// Where the D3's firmware would come from, kept for reference only and switched off: nothing in the app reads these
/// values, downloads from them or writes firmware. Found by static analysis of the official app 3.10.192 (2026-11-30,
/// see docs/protocol.md, "Firmware and the official software"). Project rule: never write firmware to the device.
/// </summary>
static class FirmwareSource
{
    /// <summary>Off by design. Turning it on would not do anything either: there is no code behind it.</summary>
    public const bool Enabled = false;

    /// <summary>The official app's firmware check for RayCue (its SDCoreConfiguration.json). 404 on 2026-11-30 and 2026-12-06.</summary>
    public const string RayCueFirmwareCheck = "https://cdn1.key123.vip/Custom/RayCue/firmware/firmware-version-check.json";

    /// <summary>The official app's own update check for RayCue. Also 404 on 2026-11-30 and 2026-12-06.</summary>
    public const string RayCueAppCheck = "https://cdn1.key123.vip/Custom/RayCue/version/app-version-check-Windows.json";

    /// <summary>Mirabox's generic firmware list: { "CurrentVersion": { model: { Version, md5, downloadURL } } }.
    /// On 2026-11-30 it named MBox-N1 and VSD K1 Pro, on 2026-12-06 MBox-N1 only; never the D3.
    /// tools/check_firmware.py reads these lists (never an image); docs/protocol.md says what to do if the D3 appears.</summary>
    public const string MiraboxFirmwareList = "https://cdn1.key123.vip/StreamDock/firmware/firmware-version-check.json";

    /// <summary>Model name the official app uses for the D3 in that configuration.</summary>
    public const string OfficialModelName = "CyberAxonD3";

    /// <summary>
    /// Images are ArtInChip AIC ".img" files, written over USB by ArtInChip's upgrade tool (the official app's
    /// FirmwareUpgradeTool.exe). The screen controller is most likely an ArtInChip D13x (inferred, not confirmed).
    /// </summary>
    public const string ImageFormat = "ArtInChip AIC .img (FirmwareUpgradeTool.exe)";
}
