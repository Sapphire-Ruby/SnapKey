# Read-only sample of a running copy. Keep the panel closed during an idle test.
[CmdletBinding()]
param(
    [ValidateRange(5,3600)] [int] $Seconds = 60,
    [string] $CsvPath,
    [int] $ProcessId
)
$ErrorActionPreference = 'Stop'
if ($ProcessId) {
    $app = Get-Process -Id $ProcessId
    if ($app.ProcessName -notlike 'SnapKey*') { throw 'Select the SnapKey tray process.' }
} else {
    $matchesFound = @(Get-Process -Name 'SnapKey-v0.3.0' -ErrorAction SilentlyContinue)
    if ($matchesFound.Count -ne 1 -or $matchesFound[0].MainWindowHandle -ne 0) {
        throw 'Start SnapKey v0.3.0 and close the panel to the tray before sampling.'
    }
    $app = $matchesFound[0]
}

$timer = [Diagnostics.Stopwatch]::StartNew()
$cpu = $app.TotalProcessorTime.TotalMilliseconds
$rows = for ($n=0; $n -le $Seconds; $n++) {
    $wait = $n*1000 - $timer.ElapsedMilliseconds
    if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
    $counter = Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Filter ("IDProcess=" + $app.Id)
    $app.Refresh()
    if (!$counter -or $app.HasExited) { throw 'The selected process exited.' }
    [pscustomobject]@{
        Seconds = [math]::Round($timer.Elapsed.TotalSeconds,3)
        ProcessId = $app.Id
        PrivateWorkingSetMiB = [math]::Round($counter.WorkingSetPrivate / 1MB,4)
        WorkingSetMiB = [math]::Round($counter.WorkingSet / 1MB,4)
        PrivateCommitMiB = [math]::Round($counter.PrivateBytes / 1MB,4)
        CpuMilliseconds = $app.TotalProcessorTime.TotalMilliseconds - $cpu
        Handles = $counter.HandleCount
    }
}
if ($CsvPath) { $rows | Export-Csv -LiteralPath $CsvPath -NoTypeInformation -Encoding UTF8 }
$rows | Measure-Object -Property PrivateWorkingSetMiB,WorkingSetMiB,PrivateCommitMiB,Handles -Minimum -Average -Maximum |
    Select-Object Property,Count,Minimum,Average,Maximum
$singleCore = $rows[-1].CpuMilliseconds / ($rows[-1].Seconds*10)
Write-Output ("SnapKey process {0}, elapsed {1:F2} s, CPU time {2:F3} ms, CPU {3:F5}% of {4} logical processors" -f
    $app.Id, $rows[-1].Seconds, $rows[-1].CpuMilliseconds, ($singleCore/[Environment]::ProcessorCount), [Environment]::ProcessorCount)
