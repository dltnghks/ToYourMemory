$ErrorActionPreference = 'Stop'
$measurementProject = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$measurementRoot = Join-Path $measurementProject 'ProfilerCaptures'
$measurementRuns = foreach ($measurementMode in @('before','after')) {
    foreach ($measurementRun in 1..3) {
        $measurementStem = 'VFX_AB_2026-10-18_{0}_{1:D2}' -f $measurementMode,$measurementRun
        $measurementAnalysis = Get-Content -LiteralPath (Join-Path $measurementRoot ($measurementStem + '.vfx-analysis.json')) -Raw | ConvertFrom-Json
        $measurementRuntime = Get-Content -LiteralPath (Join-Path $measurementRoot ($measurementStem + '.runtime.json')) -Raw | ConvertFrom-Json
        $measurementCapture = Get-Content -LiteralPath (Join-Path $measurementRoot ($measurementStem + '.capture-status.json')) -Raw | ConvertFrom-Json
        if ($measurementRuntime.phase -ne 'completed' -or $measurementCapture.phase -ne 'saved' -or !$measurementCapture.triggerRetained -or $measurementRuntime.effectsPlaying -ne 2) {
            throw "Incomplete or invalid capture: $measurementStem"
        }

        [ordered]@{
            stem = $measurementStem
            mode = $measurementMode
            run = $measurementRun
            firstFrameRenders = $measurementAnalysis.trigger.vfxRenders
            runtimeCameraCount = $measurementRuntime.cameraFrames[0].renders
            firstFrameMs = $measurementAnalysis.trigger.mainMs
            nextFrameMs = $measurementAnalysis.nextFrame.mainMs
            firstRenderThreadSpanMs = $measurementAnalysis.trigger.renderThreadMs
            eventWindow0To500Ms = $measurementAnalysis.eventWindow0To500Ms
            positiveGpuWindowMs = $measurementAnalysis.positiveGpuWindow
            gpuMissingWindowFrames = $measurementAnalysis.gpuMissingWindowFrames
            eventWindowSaveMs = $measurementAnalysis.eventWindowSaveMs
            totalFrames = $measurementAnalysis.totalFrames
            triggerRetained = $measurementCapture.triggerRetained
            environment = [ordered]@{
                scene = $measurementRuntime.scene
                item = $measurementRuntime.item
                width = $measurementRuntime.width
                height = $measurementRuntime.height
                actualQualityIndex = $measurementRuntime.quality
                graphicsApi = $measurementRuntime.graphicsApi
                gpu = $measurementRuntime.gpu
                vSyncCount = $measurementRuntime.vSyncCount
                targetFrameRate = $measurementRuntime.targetFrameRate
                product = $measurementRuntime.product
            }
        }
    }
}

$measurementBefore = @($measurementRuns | Where-Object { $_.mode -eq 'before' } | ForEach-Object { $_.firstFrameMs } | Sort-Object)
$measurementAfter = @($measurementRuns | Where-Object { $_.mode -eq 'after' } | ForEach-Object { $_.firstFrameMs } | Sort-Object)
$measurementSummary = [ordered]@{
    date = '2026-10-18'
    method = 'Six fresh Windows Development Mono Player processes, interleaved before/after, same binary and saved Chap_01 snapshot; only same-frame VFX guard is bypassed in before mode.'
    analysis = 'First main-thread frame containing VFX Render Camera samples; 0 to 500ms event window. Nearest-rank percentiles. GPU statistics exclude zero/missing counters.'
    sourceScriptSha256 = (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'BeforeReuse\UIParticleEffect.cs.txt') -Algorithm SHA256).Hash
    benchmarkAssemblySha256 = (Get-FileHash -LiteralPath (Join-Path $measurementProject 'Builds\VFXRenderDedup\2026-10-18_benchmark\ToYourMemory_Data\Managed\Assembly-CSharp.dll') -Algorithm SHA256).Hash
    firstFrameMedianBeforeMs = $measurementBefore[1]
    firstFrameMedianAfterMs = $measurementAfter[1]
    firstFrameMedianReductionPercent = 100.0 * (1.0 - $measurementAfter[1] / $measurementBefore[1])
    firstFrameRenderReductionPercent = 50
    sourceUnsavedScenePreserved = $true
    limitations = @(
        '3 runs per mode; first before run may have colder driver caches. Runs 2 and 3 still show the reduction.',
        'Controlled popup display in the chapter opening state with its dialogue UI present; not the original manual item-pickup position or a fully warmed long gameplay session.',
        'Original exploratory 30-34ms captures are a different workload and cannot be compared as a controlled baseline.',
        '500ms-window median stays near 6.1ms. Frames above16.667ms increase from 1 to 2 per run, while frames above33.333ms drop from 1 to 0.',
        'Actual runtime QualitySettings index is 2; saved graphics setting qualityLevel=1 maps to index2.',
        'Native Graphics Jobs prevents detailed GPU timing; counter values do not prove shader/driver root cause.',
        'Existing RoundStool non-convex MeshCollider/Rigidbody diagnostic appears in all runs.',
        'Benchmark-only camera counting and capture-status polling add small instrumentation overhead equally to both modes.'
    )
    runs = @($measurementRuns)
}
$measurementSummary | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $measurementRoot 'VFX_AB_Comparison_2026-10-18.json') -Encoding UTF8
[PSCustomObject]@{BeforeMedianMs=$measurementBefore[1];AfterMedianMs=$measurementAfter[1];ReductionPercent=$measurementSummary.firstFrameMedianReductionPercent;Runs=$measurementRuns.Count;Valid=$true} | ConvertTo-Json -Compress
