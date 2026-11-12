param(
    [Parameter(Mandatory=$true)][ValidateSet('baseline','prepared','warm')][string]$Mode,
    [Parameter(Mandatory=$true)][ValidateRange(1,99)][int]$Run
)
$ErrorActionPreference = 'Stop'
if (Get-Process -Name 'ToYourMemory' -ErrorAction SilentlyContinue) { throw 'The preceding Player must exit first.' }
$measurementRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$measurementStem = 'VFX_Warmup_2026-10-18_{0}_{1:D2}' -f $Mode,$Run
$measurementPrefix = Join-Path (Join-Path $measurementRoot 'ProfilerCaptures') $measurementStem
$measurementConnection = 'VFXWarmup{0}{1:D2}' -f $Mode,$Run
if ((Test-Path -LiteralPath ($measurementPrefix + '.runtime.json')) -or (Test-Path -LiteralPath ($measurementPrefix + '.data'))) {
    throw 'This run already exists. Choose a new run number.'
}
$measurementArguments = @(
    '-connection-id',$measurementConnection,
    '-profiler-maxusedmemory','536870912',
    '-vfx-mode',$Mode,
    '-vfx-report',('"{0}"' -f ($measurementPrefix + '.runtime.json')),
    '-vfx-capture-status',('"{0}"' -f ($measurementPrefix + '.capture-status.json')),
    '-logFile',('"{0}"' -f ($measurementPrefix + '.player.log'))
)
$measurementProcess = Start-Process -FilePath (Join-Path $measurementRoot 'Builds\VFXRenderDedup\2026-10-18_warmup_benchmark\ToYourMemory.exe') -ArgumentList $measurementArguments -PassThru
[PSCustomObject]@{ ProcessId=$measurementProcess.Id; Stem=$measurementStem; Connection=$measurementConnection } | ConvertTo-Json -Compress
