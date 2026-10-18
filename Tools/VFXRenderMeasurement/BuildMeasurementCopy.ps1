param([string]$EditorPath)
$ErrorActionPreference = 'Stop'
$measurementSource = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$measurementCopy = Join-Path $measurementSource 'Builds\VFXRenderDedup\2026-10-18_build_project'
$measurementPlayer = Join-Path $measurementSource 'Builds\VFXRenderDedup\2026-10-18_after_isolated\ToYourMemory.exe'
$measurementVersionLine = Get-Content -LiteralPath (Join-Path $measurementSource 'ProjectSettings\ProjectVersion.txt') | Where-Object { $_ -match '^m_EditorVersion: ' } | Select-Object -First 1
$measurementVersion = $measurementVersionLine -replace '^m_EditorVersion: ', ''
$measurementEditor = if ($EditorPath) { (Resolve-Path -LiteralPath $EditorPath).Path } else {
    Join-Path $env:ProgramFiles ('Unity\Hub\Editor\{0}\Editor\Unity.exe' -f $measurementVersion)
}
if (-not (Test-Path -LiteralPath $measurementEditor)) { throw 'Unity Editor was not found. Supply -EditorPath with its full executable path.' }

if (Test-Path -LiteralPath $measurementCopy) {
    throw 'Measurement project already exists; preserve it and choose a new directory.'
}

New-Item -ItemType Directory -Path $measurementCopy | Out-Null
foreach ($measurementFolder in @('Assets', 'Packages', 'ProjectSettings')) {
    & robocopy (Join-Path $measurementSource $measurementFolder) (Join-Path $measurementCopy $measurementFolder) /E /R:1 /W:1 /NFL /NDL /NJH /NJS
    if ($LASTEXITCODE -gt 7) { throw "Copy failed: $measurementFolder ($LASTEXITCODE)" }
}

$measurementLibrary = Join-Path $measurementSource 'Library'
# Rebuild asset and script mappings for this project path; do not copy a live
# ArtifactDB, SourceAssetDB, ScriptMapper, ScriptAssemblies, or Bee database.
foreach ($measurementCache in @('PackageCache', 'ShaderCache')) {
    & robocopy (Join-Path $measurementLibrary $measurementCache) (Join-Path $measurementCopy ('Library\' + $measurementCache)) /E /R:1 /W:1 /NFL /NDL /NJH /NJS
    if ($LASTEXITCODE -gt 7) { throw "Cache copy failed: $measurementCache ($LASTEXITCODE)" }
}

$measurementEditorFolder = Join-Path $measurementCopy 'Assets\Editor\VFXMeasurement'
New-Item -ItemType Directory -Path $measurementEditorFolder -Force | Out-Null
$measurementBuildSource = @'
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class VfxMeasurementBuild
{
    [Serializable]
    private sealed class Result
    {
        public string result;
        public string unityVersion;
        public string outputPath;
        public string sourceProject;
        public string sceneSource;
        public string[] scenes;
        public string startedUtc;
        public string endedUtc;
        public double durationSeconds;
        public ulong sizeBytes;
        public int errors;
        public int warnings;
        public string[] messages;
    }

    public static void Run()
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string output = Path.GetFullPath(Path.Combine(project, "../2026-10-18_after_isolated/ToYourMemory.exe"));
        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        string started = DateTime.UtcNow.ToString("O");
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development | BuildOptions.ConnectWithProfiler | BuildOptions.DetailedBuildReport
        });
        BuildSummary summary = report.summary;
        Result result = new Result
        {
            result = summary.result.ToString(),
            unityVersion = Application.unityVersion,
            outputPath = output,
            sourceProject = project,
            sceneSource = "Saved project files; unsaved original Editor scene preserved separately",
            scenes = scenes,
            startedUtc = started,
            endedUtc = DateTime.UtcNow.ToString("O"),
            durationSeconds = summary.totalTime.TotalSeconds,
            sizeBytes = summary.totalSize,
            errors = summary.totalErrors,
            warnings = summary.totalWarnings,
            messages = report.steps.SelectMany(step => step.messages)
                .Where(message => message.type == LogType.Error || message.type == LogType.Exception || message.type == LogType.Warning)
                .Select(message => message.type + ": " + message.content).ToArray()
        };
        File.WriteAllText(Path.Combine(project, "measurement-build-result.json"), JsonUtility.ToJson(result, true));
        Debug.Log("VFX_MEASUREMENT_BUILD_RESULT: " + result.result);
        EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
'@
[System.IO.File]::WriteAllText((Join-Path $measurementEditorFolder 'VfxMeasurementBuild.cs'), $measurementBuildSource, [System.Text.UTF8Encoding]::new($false))

$measurementMetadata = [ordered]@{
    Source = $measurementSource
    Copy = $measurementCopy
    Output = $measurementPlayer
    CopiedUtc = [DateTime]::UtcNow.ToString('O')
    VfxScriptSha256 = (Get-FileHash -LiteralPath (Join-Path $measurementCopy 'Assets\01.Scripts\UI\Effects\UIParticleEffect.cs') -Algorithm SHA256).Hash
    SavedChapterSceneSha256 = (Get-FileHash -LiteralPath (Join-Path $measurementCopy 'Assets\00.Scenes\Chap_01.unity') -Algorithm SHA256).Hash
    PreservesOriginalUnsavedScene = $true
}
$measurementMetadata | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $measurementCopy 'measurement-source.json') -Encoding UTF8
$measurementProcess = Start-Process -FilePath $measurementEditor -ArgumentList @('-batchmode', '-nographics', '-quit', '-projectPath', ('"{0}"' -f $measurementCopy), '-executeMethod', 'VfxMeasurementBuild.Run', '-logFile', ('"{0}"' -f (Join-Path $measurementCopy 'batch-build.log'))) -WindowStyle Hidden -PassThru
[PSCustomObject]@{ ProcessId=$measurementProcess.Id; Copy=$measurementCopy; Player=$measurementPlayer; Log=(Join-Path $measurementCopy 'batch-build.log') } | ConvertTo-Json -Compress
