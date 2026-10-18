$ErrorActionPreference = 'Stop'
$measurementRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$measurementDirectory = Join-Path $measurementRoot 'ProfilerCaptures'
function Get-Median($Values) {
    $orderedValues = @($Values | Sort-Object)
    if ($orderedValues.Count % 2) { return $orderedValues[[int][Math]::Floor($orderedValues.Count / 2)] }
    return ($orderedValues[$orderedValues.Count / 2 - 1] + $orderedValues[$orderedValues.Count / 2]) / 2.0
}
$measurementRows = foreach ($measurementMode in @('baseline','prepared','warm')) {
    foreach ($measurementRun in 10..12) {
        $measurementStem = 'VFX_Warmup_2026-10-18_{0}_{1:D2}' -f $measurementMode,$measurementRun
        $measurementPrefix = Join-Path $measurementDirectory $measurementStem
        $runtime = [IO.File]::ReadAllText($measurementPrefix + '.runtime.json') | ConvertFrom-Json
        $capture = [IO.File]::ReadAllText($measurementPrefix + '.capture-status.json') | ConvertFrom-Json
        $analysis = [IO.File]::ReadAllText($measurementPrefix + '.vfx-analysis.json') | ConvertFrom-Json
        if ($runtime.phase -ne 'completed' -or $capture.phase -ne 'saved' -or -not $capture.triggerRetained -or
            -not $analysis.trigger.popupVisible -or $analysis.trigger.vfxRenders -ne 4 -or $capture.firstFrameCameraRenders -ne 4 -or
            $runtime.cameraFrames[0].renders -ne 4 -or $runtime.cameraFrames[0].frame -ne $runtime.visibleFrame -or
            $runtime.effectsPlaying -ne 2 -or $runtime.effectsPlayingOnReopen -ne 2 -or -not $runtime.popupHiddenAfterPreparation -or
            -not $runtime.texturesDestroyedOnSceneExit -or $runtime.afterSceneExit.textureBytes -ne 0 -or
            $runtime.afterClose.liveParticles -ne 0 -or $runtime.afterClose.activeSources -ne 0 -or $runtime.afterClose.visibleOutputs -ne 0 -or
            $analysis.eventWindowSaveMs -ne 0) { throw ('Invalid measurement or lifecycle check: ' + $measurementStem) }
        if ($measurementMode -eq 'baseline') {
            if ($runtime.beforePopup.textures.Count -ne 0 -or $runtime.afterClose.textures.Count -ne 0 -or $runtime.sameResourcesOnReopen) { throw 'Baseline did not release resources.' }
        } else {
            if ($runtime.beforePopup.textures.Count -ne 4 -or $runtime.afterClose.textures.Count -ne 4 -or -not $runtime.sameResourcesOnReopen -or
                $runtime.preparation.visibilityEvents -ne 0 -or $runtime.preparation.fadeAlpha -ne 1) { throw 'Preparation or resource retention failed.' }
            if (($runtime.beforePopup.ids -join ',') -ne ($runtime.whilePlaying.ids -join ',')) { throw 'Prepared resources changed before the first popup.' }
            if ($runtime.preparation.warmedEffects -ne $(if ($measurementMode -eq 'warm') { 2 } else { 0 })) { throw 'Warm-up state does not match the mode.' }
        }
        [PSCustomObject]@{
            mode=$measurementMode; run=$measurementRun; stem=$measurementStem
            firstFrameMs=$analysis.trigger.mainMs; nextFrameMs=$analysis.nextFrame.mainMs
            windowMedianMs=$analysis.eventWindow0To500Ms.medianMs; windowP95Ms=$analysis.eventWindow0To500Ms.p95Ms
            windowMaxMs=$analysis.eventWindow0To500Ms.maxMs; above16_667=$analysis.eventWindow0To500Ms.above16_667Ms; above33_333=$analysis.eventWindow0To500Ms.above33_333Ms
            firstFrameGcBytes=$analysis.trigger.gcBytes; firstFrameSwapWaitMs=$analysis.trigger.swapWaitMs
            gpuMedianMs=$analysis.positiveGpuWindow.medianMs; retainedTextureBytes=$runtime.afterClose.textureBytes
            preparationMs=$runtime.preparation.durationMs; preparationFrames=$runtime.preparation.frames
        }
    }
}
$measurementGroups = foreach ($measurementMode in @('baseline','prepared','warm')) {
    $modeRows = @($measurementRows | Where-Object mode -eq $measurementMode)
    [PSCustomObject]@{
        mode=$measurementMode; firstFramesMs=@($modeRows.firstFrameMs)
        medianFirstFrameMs=(Get-Median $modeRows.firstFrameMs)
        medianWindowP95Ms=(Get-Median $modeRows.windowP95Ms)
        medianWindowMaxMs=(Get-Median $modeRows.windowMaxMs)
        medianAbove16_667=(Get-Median $modeRows.above16_667)
        medianRetainedTextureBytes=(Get-Median $modeRows.retainedTextureBytes)
        medianPreparationMs=(Get-Median $modeRows.preparationMs)
        preparationFrames=@($modeRows.preparationFrames)
    }
}
$measurementResult = [PSCustomObject]@{
    createdUtc=[DateTime]::UtcNow.ToString('o')
    groups=@($measurementGroups); runs=@($measurementRows)
    firstFrameReductionPercent=100.0 * (1.0 - $measurementGroups[2].medianFirstFrameMs / $measurementGroups[0].medianFirstFrameMs)
    assemblySha256=(Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $measurementRoot 'Builds\VFXRenderDedup\2026-10-18_warmup_benchmark\ToYourMemory_Data\Managed\Assembly-CSharp.dll')).Hash
}
$measurementResult | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $measurementDirectory 'VFX_Warmup_Comparison_2026-10-18.json') -Encoding UTF8
$measurementGroups | Format-Table mode,medianFirstFrameMs,medianWindowP95Ms,medianAbove16_667,medianRetainedTextureBytes,medianPreparationMs -AutoSize
