# Item-acquisition VFX preparation benchmark

The production change retains rendering resources on Stop, releases them on chapter scene unload / destruction / reconfiguration, and prepares + renders the real effects under the opaque SceneFlow fade.

This directory preserves a same-binary comparison in an isolated project. It does not change the original Editor's scene or the user's desktop Player.

## Modes

| Mode | Stop | During chapter loading |
| --- | --- | --- |
| baseline | Release resources | No preparation |
| prepared | Retain resources | Create popup, camera, material, source particles and textures |
| warm | Retain resources | Prepare resources, then capture and composite each real effect for one frame |

All three modes keep the earlier once-per-frame render guard and both background captures. No quality, shader, particle count, or render resolution changes distinguish modes. Hooks exist only in the isolated project; production has no benchmark mode switches.

## Reproduction

1. Create the isolated project with `../BuildMeasurementCopy.ps1` if it does not exist. That command also starts a normal Development build; wait for it to finish and its batch Editor to exit. Supply `-EditorPath` if Unity is not installed under the default Hub location. Then run `PrepareMeasurementCopy.ps1` while that project's Editor is closed. It installs the runtime runner, replaces the isolated build entry, and adds mode switches only to the copy at `Builds/VFXRenderDedup/2026-10-18_build_project`.
2. Build the copy with `VfxMeasurementBuild.ValidateAndRun` in Unity 6000.4.2f1 batch mode. Confirm zero errors, resolved core scripts, no missing Title scripts, and no null renderer features. Full build is required; do not combine a new DLL with old serialized scene data.
3. Launch `StartMeasurement.ps1 -Mode <mode> -Run <unused-number>`. Wait for runtime report phase `ready_for_capture` before arming the watcher. Preparation and five seconds of normal scene rendering have finished by this point.
4. Run this directory's `VfxProfilerCaptureWatcher.Start(stem, connection)` through the original Editor's Pipeline `run_script` command. Recording must be stopped before arming.
5. The runner waits for recording, opens the authored popup with `attic_duster`, and emits `VFXBenchmark.PopupVisible:<unique-connection>`. The watcher accepts that precise marker frame and records another 0.8 seconds. Profiler marker IDs may be negative; only `-1` means missing.
6. Wait for runtime report phase `completed`. The runner also closes/reopens the popup, checks resource identities and particle cleanup, returns to Title, checks texture destruction, and exits.
7. Run this directory's `VfxCaptureAnalysis.Analyze(stem)`. It selects the unique popup marker, writes JSON + frame CSV, and reports the 0–500 ms event window.
8. Run `Summarize.ps1` for the final run set (10–12 per mode). It refuses captures that fail lifecycle, hidden-popup, marker, camera-count, or save-overlap checks. To summarize a new run set, update its run-number range first.

## Interpretation

- Fresh process per run; identical Player binary. Keep only one Player running. Interleave mode order to reduce ordering bias. Driver caches are not cleared.
- The benchmark uses saved Chap_01 at its opening position with dialogue UI present. It exercises the real item popup but does not grant inventory or use the full acquisition presenter. Results apply to this workload.
- Retained texture memory uses `Profiler.GetRuntimeMemorySizeLong` for the four owned RenderTextures. It is not a measurement of total application memory or all driver allocations.
- Preparation duration is wall time inside the loading fade, including yielded frames. It moves work away from gameplay; it does not remove that work.
- GPU frame counters and thread durations can overlap. Native Graphics Jobs limits detailed GPU attribution. Do not add thread times or claim every wait is GPU shader compilation.
- Setup attempts 01/02 and pre-fix 06/07 remain preserved but are excluded from the final comparison. They exposed capture-start issues and an active, alpha-one prefab that required explicit hidden-state restoration.
