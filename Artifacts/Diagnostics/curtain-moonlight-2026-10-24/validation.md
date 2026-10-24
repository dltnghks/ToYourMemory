# Curtain moonlight validation

- Unity 6000.4.2f1 compiled without errors.
- Unity Test Runner: CurtainOpeningGuideTests 9/9, CameraCollisionTests 15/15, ChapterOneGameplayPrefabTests 18/18.
- In Chapter 1 Play Mode, inspected the closed curtain, invoked SolvePuzzle, verified the open model and persistent moonlight, then invoked ResetProgressToAvailable and verified the closed model returned.
- Visual captures: [closed](closed.png), [open](open.png). The runtime preview placed the player at the original room entrance; this preview position was not saved into the scene. Captures exclude overlay UI.
- Autosave was disabled during this runtime check. Exited Play Mode after validation.
- Existing dynamic concave MeshCollider error on RoundStool remains unrelated to this change. Target-platform build and full chapter playthrough were not run.

## Camera placement correction

- Saved the user's corrected chapter scene with the curtain root at local X 2.936 and the focus marker at local X 0.
- A read-only Editor physics probe found no blocking collision from the focus target to the requested camera position; the camera retains its requested 1.64396-unit distance. The previous scene placement at X 3.141 put the focus inside the right-wall collider and reduced the distance to zero.
- The prefab regression check now verifies the curtain-completion rule invokes the unlock action configured on `ChapterOneDialogueFlow`, which unlocks scene puzzle controllers. It no longer requires the removed duplicate `PuzzleCompletionUnlocks` component.
- Commit-time Editor validation: curtain guide 9/9, camera collision 15/15, gameplay prefabs 18/18, ladder placement 13/13, and two focused progression checks 2/2. The progression checks verify dark-room interaction is blocked before the curtain opens and required puzzles become available after the guide. All 57 checks passed; compilation completed without errors.
