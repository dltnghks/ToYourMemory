$ErrorActionPreference = 'Stop'
$measurementRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$measurementCopy = Join-Path $measurementRoot 'Builds\VFXRenderDedup\2026-10-18_build_project'
if (-not (Test-Path -LiteralPath (Join-Path $measurementCopy 'ProjectSettings\ProjectVersion.txt'))) {
    throw 'The isolated measurement project must already exist.'
}
if (Test-Path -LiteralPath (Join-Path $measurementCopy 'Temp\UnityLockfile')) {
    throw 'Close the isolated project Editor before preparing benchmark source.'
}
$measurementFiles = @(
    'Assets\01.Scripts\UI\Effects\UIParticleEffect.cs',
    'Assets\01.Scripts\UI\Effects\ItemAcquiredPopupVfx.cs',
    'Assets\01.Scripts\UI\UIManager.cs',
    'Assets\01.Scripts\Manager\SceneFlowManager.cs',
    'Assets\01.Scripts\Editor\ItemAcquiredPopupVfxTests.cs'
)
foreach ($measurementFile in $measurementFiles) {
    Copy-Item -LiteralPath (Join-Path $measurementRoot $measurementFile) -Destination (Join-Path $measurementCopy $measurementFile) -Force
}
$measurementEncoding = New-Object System.Text.UTF8Encoding($false)
$measurementEffectPath = Join-Path $measurementCopy $measurementFiles[0]
$measurementEffect = [IO.File]::ReadAllText($measurementEffectPath)
$measurementStop = "    public void Stop()`r`n    {`r`n        StopPlayback();`r`n    }"
$measurementBaselineStop = @'
    public void Stop()
    {
        // Baseline keeps the prior release-on-close behavior. All modes keep render deduplication.
        if (VfxMeasurementRunner.Mode == "baseline")
        {
            ReleaseResources();
            return;
        }
        StopPlayback();
    }
'@
if (-not $measurementEffect.Contains($measurementStop)) { throw 'Stop hook did not match production source.' }
$measurementEffect = $measurementEffect.Replace($measurementStop, $measurementBaselineStop)
[IO.File]::WriteAllText($measurementEffectPath, $measurementEffect, $measurementEncoding)
$measurementUiPath = Join-Path $measurementCopy 'Assets\01.Scripts\UI\UIManager.cs'
$measurementUi = [IO.File]::ReadAllText($measurementUiPath)
$measurementEntry = "    public IEnumerator WarmUpItemAcquiredPopup()`r`n    {"
$measurementNewEntry = $measurementEntry + "`r`n        if (VfxMeasurementRunner.Mode == `"baseline`") { yield break; }"
if (-not $measurementUi.Contains($measurementEntry)) { throw 'Preparation hook did not match production source.' }
$measurementUi = $measurementUi.Replace($measurementEntry, $measurementNewEntry)
$measurementUi = $measurementUi.Replace('        CanvasGroup group = popup.GetComponent<CanvasGroup>();', "        VfxMeasurementRunner.BeginPreparation(popup);`r`n        CanvasGroup group = popup.GetComponent<CanvasGroup>();")
$measurementUi = $measurementUi.Replace('            yield return effects.WarmUp();', '            if (VfxMeasurementRunner.Mode == "warm") { yield return effects.WarmUp(); }')
$measurementUi = $measurementUi.Replace('            popup.gameObject.SetActive(false);', "            popup.gameObject.SetActive(false);`r`n            VfxMeasurementRunner.EndPreparation(popup);")
[IO.File]::WriteAllText($measurementUiPath, $measurementUi, $measurementEncoding)
$measurementRuntimeFolder = Join-Path $measurementCopy 'Assets\01.Scripts\Diagnostics'
$measurementEditorFolder = Join-Path $measurementCopy 'Assets\Editor\VFXMeasurement'
New-Item -ItemType Directory -Path $measurementRuntimeFolder,$measurementEditorFolder -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'VfxMeasurementRunner.cs') -Destination (Join-Path $measurementRuntimeFolder 'VfxMeasurementRunner.cs') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'VfxMeasurementBuild.cs') -Destination (Join-Path $measurementEditorFolder 'VfxMeasurementBuild.cs') -Force
Write-Output $measurementCopy
