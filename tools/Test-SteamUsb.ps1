#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$BuildDirectory,
    [ValidateRange(32, 5000)][int]$Samples = 1024
)
$ErrorActionPreference = 'Stop'
$folder = (Resolve-Path -LiteralPath $BuildDirectory).Path
foreach ($library in 'Tappy.Core.dll', 'Tappy.Windows.dll') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $folder $library))
}
# Only read direct USB. No file writes, MIDI ports, device configuration or input injection.
$usb = [Tappy.Windows.Input.SteamUsb]::Open()
try {
    $perf = [Tappy.Core.Joyride.WiredPerformance]::new([Tappy.Core.Joyride.SteamMidi]::DefaultMap, 1, 100, $true, $null, $false)
    $messages = 0
    $other = 0
    $timer = [Diagnostics.Stopwatch]::StartNew()
    for ($i = 0; $i -lt $Samples; $i++) {
        $packet = $usb.ReadAsync([Threading.CancellationToken]::None).GetAwaiter().GetResult()
        if ($packet[0] -ne 0x42) { $other++; continue }
        $report = [Tappy.Core.Joyride.Triton]::Decode($packet, $false, $false)
        $messages += $perf.Process($report).Length
    }
    $timer.Stop()
    $ranges = @{}
    foreach ($entry in $perf.Ranges.GetEnumerator()) {
        $ranges[$entry.Key] = @($entry.Value.Item1, $entry.Value.Item2)
    }
    [pscustomobject]@{
        Samples = $Samples
        States = $perf.Frames
        Other = $other
        Missing = $perf.Missing
        Duplicates = $perf.Duplicates
        ElapsedMs = $timer.ElapsedMilliseconds
        PreviewMessages = $messages
        ButtonCycles = @($perf.VerifiedEdges)
        Ranges = $ranges
    } | ConvertTo-Json -Depth 4
    if (!$perf.Frames -or $perf.Missing -or $perf.Duplicates) { throw 'Inspect state count and sequence continuity.' }
}
finally { $usb.DisposeAsync().AsTask().Wait() }
