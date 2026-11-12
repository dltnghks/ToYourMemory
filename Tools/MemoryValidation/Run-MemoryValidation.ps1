param(
    [Parameter(Mandatory = $true)][string]$BuildPath,
    [Parameter(Mandatory = $true)][string]$ConfigPath,
    [int]$TimeoutSeconds = 360
)
$ErrorActionPreference = 'Stop'
$testExecutable = (Resolve-Path -LiteralPath $BuildPath).Path
$testConfigPath = (Resolve-Path -LiteralPath $ConfigPath).Path
$testConfiguration = Get-Content -LiteralPath $testConfigPath -Raw | ConvertFrom-Json
$testOutput = [IO.Path]::GetFullPath($testConfiguration.outputDirectory)
if (Test-Path -LiteralPath (Join-Path $testOutput 'memory-samples.csv')) {
    throw 'This output already contains a run. Choose a new outputDirectory in the config.'
}
[IO.Directory]::CreateDirectory($testOutput) | Out-Null
$testLog = Join-Path $testOutput 'Player.log'
$testArguments = @(
    '-screen-fullscreen', '0', '-screen-width', '1920', '-screen-height', '1080',
    '-logFile', ('"{0}"' -f $testLog),
    '--memory-test-config', ('"{0}"' -f $testConfigPath)
)
$testProcess = Start-Process -FilePath $testExecutable -ArgumentList $testArguments -PassThru -WindowStyle Hidden
$testProcessId = $testProcess.Id
$testStarted = [DateTime]::UtcNow
@{
    processId = $testProcessId
    executable = $testExecutable
    config = $testConfigPath
    startedUtc = $testStarted.ToString('o')
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $testOutput 'launcher.json') -Encoding UTF8
$testSamples = [Collections.Generic.List[object]]::new()
Write-Output ("MEMORY_PLAYER_STARTED pid={0} output={1}" -f $testProcessId, $testOutput)
$testNextProgress = 20
while (-not $testProcess.HasExited) {
    $testProcess.Refresh()
    $testElapsed = ([DateTime]::UtcNow - $testStarted).TotalSeconds
    if ($testElapsed -gt $TimeoutSeconds) {
        $testCurrent = Get-Process -Id $testProcessId -ErrorAction SilentlyContinue
        if ($testCurrent -and [string]::Equals($testCurrent.Path, $testExecutable, [StringComparison]::OrdinalIgnoreCase)) {
            Stop-Process -Id $testProcessId
        }
        throw 'The owned memory-test Player exceeded its time limit.'
    }
    try {
        $testCurrent = Get-Process -Id $testProcessId -ErrorAction Stop
        $testSample = [PSCustomObject]@{
            utc = [DateTime]::UtcNow.ToString('o')
            elapsedSeconds = [Math]::Round($testElapsed, 3)
            workingSetBytes = $testCurrent.WorkingSet64
            privateBytes = $testCurrent.PrivateMemorySize64
        }
        $testSamples.Add($testSample)
        $testSample | Export-Csv -LiteralPath (Join-Path $testOutput 'process-memory.csv') -Append -NoTypeInformation -Encoding UTF8
        if ($testElapsed -ge $testNextProgress) {
            Write-Output ("MEMORY_OS_SAMPLE elapsed={0:F0}s workingSet={1:F3}GiB private={2:F3}GiB" -f $testElapsed, ($testCurrent.WorkingSet64 / 1GB), ($testCurrent.PrivateMemorySize64 / 1GB))
            $testNextProgress += 20
        }
    }
    catch [Microsoft.PowerShell.Commands.ProcessCommandException] {
        break
    }
    Start-Sleep -Seconds 1
}
$testProcess.WaitForExit()
$testExit = $testProcess.ExitCode
@{
    processId = $testProcessId
    exitCode = $testExit
    endedUtc = [DateTime]::UtcNow.ToString('o')
    samples = $testSamples.Count
    peakWorkingSetBytes = ($testSamples | Measure-Object -Property workingSetBytes -Maximum).Maximum
    peakPrivateBytes = ($testSamples | Measure-Object -Property privateBytes -Maximum).Maximum
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $testOutput 'process-summary.json') -Encoding UTF8
Write-Output ("MEMORY_PLAYER_FINISHED exitCode={0} samples={1}" -f $testExit, $testSamples.Count)
exit $testExit
