param(
    [Parameter(Mandatory=$true)][string]$CaptureStem,
    [string]$CsvSuffix = '.analysis.frames.csv'
)

$ErrorActionPreference = 'Stop'
$measurementRoot = Join-Path (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path 'ProfilerCaptures'
if ($CaptureStem -ne [System.IO.Path]::GetFileName($CaptureStem)) {
    throw 'Use a capture file name without directory separators.'
}

$measurementRows = @(Import-Csv -LiteralPath (Join-Path $measurementRoot ($CaptureStem + $CsvSuffix)))
$measurementTrigger = $measurementRows | Where-Object { [double]$_.'VFX Camera Renders' -gt 0 } | Select-Object -First 1
if ($null -eq $measurementTrigger) { throw 'Capture contains no VFX camera render event.' }
$measurementTriggerTime = [double]$measurementTrigger.elapsed_ms

function Get-MeasurementMetric($Row, [string]$Name) {
    if ($null -eq $Row.$Name -or $Row.$Name -eq '') { return $null }
    return [double]::Parse($Row.$Name, [System.Globalization.CultureInfo]::InvariantCulture)
}

function Get-MeasurementFrame($Row) {
    return [ordered]@{
        Frame = [int]$Row.frame
        RelativeMs = (Get-MeasurementMetric $Row 'elapsed_ms') - $measurementTriggerTime
        MainThreadMs = Get-MeasurementMetric $Row 'Main Thread Span'
        VfxCameraRenders = Get-MeasurementMetric $Row 'VFX Camera Renders'
        SwapChainWaitMs = Get-MeasurementMetric $Row 'SwapChain Wait Ms'
        PresentWaitMs = Get-MeasurementMetric $Row 'Present Wait Ms'
        GpuCounterMs = (Get-MeasurementMetric $Row 'GPU Frame Time') / 1000000.0
        RenderThreadCounterMs = (Get-MeasurementMetric $Row 'CPU Render Thread Frame Time') / 1000000.0
        GcAllocatedBytes = Get-MeasurementMetric $Row 'GC Allocated In Frame'
    }
}

$measurementWindow = @($measurementRows | Where-Object {
    $measurementRelative = (Get-MeasurementMetric $_ 'elapsed_ms') - $measurementTriggerTime
    $measurementRelative -ge 0 -and $measurementRelative -le 500
})
$measurementTimes = @($measurementWindow | ForEach-Object { Get-MeasurementMetric $_ 'Main Thread Span' } | Sort-Object)
$measurementPeak = $measurementWindow | Sort-Object { Get-MeasurementMetric $_ 'Main Thread Span' } -Descending | Select-Object -First 1
$measurementNext = $measurementRows | Where-Object { [int]$_.frame -gt [int]$measurementTrigger.frame } | Select-Object -First 1
$measurementResult = [ordered]@{
    Capture = $CaptureStem
    Method = 'First frame with VFX Render Camera samples; 0 to 500 ms event window; nearest-rank percentiles'
    Trigger = Get-MeasurementFrame $measurementTrigger
    NextFrame = Get-MeasurementFrame $measurementNext
    EventWindow = [ordered]@{
        Frames = $measurementWindow.Count
        MedianMainMs = $measurementTimes[[Math]::Max(0, [Math]::Ceiling(0.5 * $measurementTimes.Count) - 1)]
        P99MainMs = $measurementTimes[[Math]::Max(0, [Math]::Ceiling(0.99 * $measurementTimes.Count) - 1)]
        MaxMainMs = $measurementTimes[-1]
        FramesAbove16_667Ms = @($measurementTimes | Where-Object { $_ -gt (1000.0 / 60) }).Count
        Peak = Get-MeasurementFrame $measurementPeak
    }
}
$measurementOutput = Join-Path $measurementRoot ($CaptureStem + '.vfx-window.json')
$measurementResult | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $measurementOutput -Encoding UTF8
$measurementResult | ConvertTo-Json -Depth 8 -Compress
