<#
Records the USB traffic of the official app while you use it, to find out what it sends to the dock.
Needs Wireshark and USBPcap (winget install WiresharkFoundation.Wireshark; winget install desowin.USBPcap; restart once).

    powershell -ExecutionPolicy Bypass -File tools\capture.ps1 -Out d5.pcap          # starts (asks for admin), records until Enter
    powershell -ExecutionPolicy Bypass -File tools\capture.ps1 -List                  # lists the root hubs and their devices

All devices on the chosen root hub are recorded, because the dock gets a new USB address whenever its screen restarts.
The file grows fast if a webcam or USB audio is on the same hub: record one feature at a time, a minute or two each.
Then: python tools\decode_capture.py d5.pcap
#>
param([string]$Out = "capture.pcap", [string]$Interface = "\\.\USBPcap1", [switch]$List)

$cmd = "C:\Program Files\USBPcap\USBPcapCMD.exe"
if (-not (Test-Path $cmd)) { throw "USBPcap is not installed (winget install desowin.USBPcap, then restart Windows)." }

if ($List) {
    & $cmd --extcap-interfaces
    & $cmd --extcap-interface $Interface --extcap-config | Select-String 'display=\[' | ForEach-Object { $_.Line -replace '.*display=', '' }
    return
}

$Out = [IO.Path]::GetFullPath($Out)
$stop = "$Out.stop"
Remove-Item $stop -ErrorAction SilentlyContinue
# USBPcap needs administrator rights: an elevated helper records until the stop file appears.
$helper = "`$p = Start-Process '$cmd' -ArgumentList @('-d','$Interface','-A','-o','`"$Out`"') -WindowStyle Hidden -PassThru; " +
          "while (-not (Test-Path '$stop') -and -not `$p.HasExited) { Start-Sleep -Milliseconds 300 }; " +
          "if (-not `$p.HasExited) { Stop-Process -Id `$p.Id -Force }; Remove-Item '$stop' -ErrorAction SilentlyContinue"
Start-Process powershell.exe -Verb RunAs -WindowStyle Hidden -ArgumentList @('-NoProfile', '-Command', $helper)
Write-Host "Recording to $Out. Use the official app now, one feature at a time, then press Enter here."
[void](Read-Host)
New-Item $stop -ItemType File -Force | Out-Null
Start-Sleep 2
Write-Host ("Done: {0:N1} MB" -f ((Get-Item $Out).Length / 1MB))
