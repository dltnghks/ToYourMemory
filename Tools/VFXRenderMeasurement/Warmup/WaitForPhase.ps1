param(
    [Parameter(Mandatory=$true)][string]$Stem,
    [Parameter(Mandatory=$true)][ValidateSet('ready_for_capture','completed')][string]$Phase
)
$ErrorActionPreference = 'Stop'
$measurementRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$measurementReportPath = Join-Path (Join-Path $measurementRoot 'ProfilerCaptures') ($Stem + '.runtime.json')
$measurementDeadline = [DateTime]::UtcNow.AddSeconds(50)
do {
    if (Test-Path -LiteralPath $measurementReportPath) {
        try { $measurementReport = [IO.File]::ReadAllText($measurementReportPath) | ConvertFrom-Json } catch { $measurementReport = $null }
        if ($measurementReport -and $measurementReport.phase -eq 'failed') { throw $measurementReport.error }
        if ($measurementReport -and $measurementReport.phase -eq $Phase) {
            $measurementReport | Select-Object phase,mode,preparation,effectsPlaying,sameResourcesOnReopen,texturesDestroyedOnSceneExit | ConvertTo-Json -Depth 5 -Compress
            exit 0
        }
    }
    Start-Sleep -Milliseconds 200
} while ([DateTime]::UtcNow -lt $measurementDeadline)
throw ('Expected phase {0}; latest phase: {1}' -f $Phase,$measurementReport.phase)
