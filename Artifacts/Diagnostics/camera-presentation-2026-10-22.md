# Chapter 1 camera presentation

## Implemented scope

- `CH01_Player.prefab`: a scene-local presentation director and a focus extension on
  the existing Cinemachine camera. Player orbit, zoom and authored lens settings
  are not overwritten; removing the focus weight restores the normal pipeline.
- `CH01_Map.prefab`: first-entry previews on all 10 puzzle objects, covering all
  13 controllers including the Mirror and TreasureChest sequence children.
  Objects: Curtain, MovingDrawer, TreasureChest, HeightChart, Mirror, MusicBox,
  Polaroid, Ladder, Door and the repair towel. Each preview blends in over 0.45
  seconds. Reopening the same object in the scene session skips that preview;
  a sequence's next stage does not cause a second introduction.
- `PuzzleController.RequestOpenPuzzle` is the shared user-entry route, used by
  pointer interaction. It reserves the pending puzzle during the preview,
  rejects duplicate/competing opens, rechecks requirements after the blend and
  reports actual opening through a callback. Cancellation releases the
  reservation without consuming requirements or publishing an opened flow event.
- As requested on 2026-10-23, all completion zooms and completion holds are
  removed. Closing a puzzle starts the normal 0.35-second return immediately,
  whether solved or not. Completion events and closing other UI cannot queue
  another zoom.
- Ladder crafting, inventory-use installation and saved placement restoration
  do not request camera presentation. The completion-only camera markers were
  removed; all 10 first-entry camera poses and focus markers are preserved.
- Featured Sebastian groups: `ch01.room.curtain`, `ch01.room.guide_after`,
  `ch01.room.repair_suit`, `ch01.room.repair_suit_fail`. Each group is framed once
  per scene session, only when Sebastian is active. Nearby Lolo is included in
  the framing calculation. Other dialogue groups keep the normal view.
- Cutscene input locks are released before the normal puzzle-opening code runs.
  Cancellation, disabled/missing camera, destroyed requester and scene transition
  clean up the camera and any game-state lock owned by this director.

## Integration findings fixed during Play Mode validation

Cinemachine's runtime extension registration order differed from component order
in the prefab. The existing gameplay collision resolver could overwrite a focus
pose after the new extension had applied it. During an active focus, that resolver
now defers to the focus extension's own obstruction check. A real Play Mode test
verifies both registration orders and the return to normal gameplay collision.

Occlusion fading uses the presentation target and excludes the focused prop,
so the object being presented is not itself faded out.

HeightChart and Polaroid originally aimed from inside their backing wall. The
focus obstruction sphere cast consequently started overlapped with that wall
and collapsed the shot to the target. Their focus markers were moved into the
room, preserving the wall collision check. Asset regression tests enforce this
room-side offset for both wall-mounted objects.

Inventory inspection found no general inventory-to-puzzle opening route:
`InventoryItemUseRequest` currently installs the ladder. This change preserves
that mechanic rather than adding a new tool/target mapping. Other future user
entry points can call `RequestOpenPuzzle`; `OpenPuzzle` remains the immediate
primitive for internal/debug callers when no preview is reserved.

## Entry-only revision validation — 2026-10-23

The revised camera checks cover first entry, reopen, close/cancel, immediate
return without a completion hold, all three completed states without entry,
completion after closing, dialogue priority and the authored entry-only markers.
Ladder checks verify installation still consumes one item and restores the door
gate without camera presentation.

| Check | Result |
| --- | --- |
| CameraPresentationTests (Edit Mode) | 33 passed |
| ChapterOneLadderPlacementTests (Edit Mode) | 13 passed |

Compilation completed without errors. The following earlier checks and captures
are retained as historical validation; the installed-ladder completion shot no
longer exists in the revised feature.

## Earlier extension validation — 2026-10-22

Unity 6000.4.2f1, Cinemachine 3.1.6, Windows Editor.

| Check | Result |
| --- | --- |
| CameraPresentationTests (Edit Mode) | 31 passed |
| ChapterOneLadderPlacementTests (Edit Mode) | 13 passed |
| PuzzleWorldStateTests (Edit Mode) | 10 passed |
| DoorPuzzleReentryTests (Edit Mode) | 10 passed |
| UnlockedTreasureChest_ClutterOpensAndReopensWithoutDoorknob | 1 passed |
| CameraPresentationPlaybackTests (enters Play Mode) | 1 passed |
| CameraCollisionTests (earlier prototype validation) | 15 passed |
| CameraCollisionPlaybackTests (earlier prototype validation) | 1 passed |
| CameraOcclusionTests (earlier prototype validation) | 8 passed, 1 failed in unchanged legacy CH1Map |

The earlier extension checks total 66 passing cases. The camera playback run's
Pipeline status remained `running` after domain reload; Unity's freshly written
TestResults.xml confirmed the single test passed. This is not a project-wide
clean test result.

The legacy failure is `CH1_AllCollidersHaveExplicitLocalMappingOrExclusion`:
`Winder_MusicBoxProp` has no expected CameraOccluder ancestor in
`Assets/04.Prefabs/Chapter01/CH1Map.prefab`. That prefab was not changed here.

An initial broader `PlaybackTests` filter also selected audio and activation-guard
tests: 13 total, 9 passed and 4 failed. Its per-test results were incomplete after
domain reloads. These broader failures were not investigated or classified as
pre-existing; they are not evidence of a clean project-wide test run. Both camera
playback classes were subsequently rerun separately and passed.

The earlier prototype captured Mirror, MusicBox and Sebastian and verified
restored orbit yaw, pitch, zoom and the original 60-degree lens. The extension
capture covers all 10 authored puzzle-entry shots plus the installed ladder.
The probe calls the presentation API without solving live puzzles or granting
rewards; installed-ladder visibility is temporarily switched and restored. A
temporary fill light is used for visual inspection before the dark-room opening
is completed; these captures are not final lighting QA. Local probe output is
in `Temp/AllPuzzleCameraShots.json` and `Temp/AllPuzzleCameraShots.png`.

After the wall-marker fix, all 11 captured views reached their requested camera
positions (maximum offset below 0.000001 world units), requested field of view,
and a focus projection at viewport (0.5, 0.5). Visual inspection confirmed both
wall-mounted props, the other entry targets and the installed ladder were framed
without the earlier wall-collapse artifact. At probe completion the presentation
weight was zero, game state was Playing, background execution was restored to
false and no temporary probe object remained.

Temporary objects, the fill light and background-execution override were restored.
Play Mode was stopped. Unity still reports the previously observed RoundStool
dynamic-Rigidbody/non-convex-MeshCollider error in the authored scene; it was not
changed as part of this feature.

## Limits / next playtest

This is Editor validation, not a release-build validation. Only first-entry and
featured-dialogue framing remains; completion never requests camera framing.
Session-only preview and dialogue history resets when the scene reloads. The camera preview does not
alter rewards, puzzle progress, inventory requirements or puzzle ordering.

Check pacing through actual first-time play, particularly consecutive sequence
stages, normal camera return on puzzle close and Sebastian's nearby
two-character composition. Inspector fields
on PuzzleCameraPresentation and CameraPresentationDirector expose the framing,
featured groups and durations for further tuning.
