# Hint checklist automatic completion feedback

## Behavior

- Newly completed goals on the currently presented checklist page queue one automatic opening.
- The drawer opens using its existing slide, emphasizes the matching label and draws the existing checkmark.
- After the batch finishes, an automatically opened drawer holds for 1.5 seconds and closes. A manually opened drawer stays open.
- Goals completed while dialogue, puzzles, another popup, pause, loading or restore block presentation remain pending until normal gameplay resumes.
- The menu can be inactive during completion: tracking is initialized before it first hides and is disposed when the menu is destroyed.
- Simultaneous and consecutive goals are presented without closing and immediately reopening the drawer. Page ordering and saved presented-check history are unchanged.
- Explicitly closing the drawer dismisses the current automatic batch; unfinished checks remain available when manually reopened.
- Applied AutoHint OFF suppresses automatic notification. Re-enabling it does not replay goals completed while disabled.
- Initial saved progress, session restore and scene changes establish a new observation baseline instead of automatically replaying old goals.
- Player movement and game state are unaffected by the notification.

## Event handling

- `HintChecklist` has no `Update()` method. Progress events observe new completions; game-state, dialogue and popup-stack events request presentation refreshes.
- A one-shot, zero-delay DOTween callback combines requests from the same action and runs after the other event subscribers update their state.
- Completion-sequence callbacks refresh the page and schedule one unscaled 1.5-second delayed call to close an automatically opened drawer.
- New completions cancel the current close reservation. Manual ownership, disabling, scene/chapter changes and destruction also cancel pending callbacks.
- Inactive checklists retain progress subscriptions until disposal so hidden-parent completions can be presented when the menu becomes available again. Subscriptions are initialized once and removed on destruction.

## Files

- `HintChecklist.cs`: event subscriptions, pending observations, automatic ownership, one-shot callbacks, presentation gating and lifetime cleanup.
- `HintChecklistItem.cs`: brief label emphasis with cancellation/resting-scale restoration.
- `InGameMenu.cs`: initialize/dispose tracking even if the checklist never becomes visible.
- `HintChecklistTests.cs`: ownership, batching, hidden-parent/dialogue, pause/puzzle/cutscene, popup, settings, restore and subscription regressions.
- `HintChecklistPlaybackTests.cs`: enter Play Mode and run the new behavior cases with runtime DOTween animation callbacks, using isolated services.

## Validation

- Unity 6000.4.2f1 compilation completed with zero errors after the event conversion.
- `HintChecklistTests`: 28 passed, 1 pre-existing failure. Automatic/manual ownership, batching, hidden-parent/dialogue, pause/puzzle/cutscene, popup, settings, restore and subscription cases passed. Tests execute the scheduled callbacks instead of invoking `Update()`.
- `HintChecklistPlaybackTests`: 2 passed. The runtime callback test repeats the notification scenarios in Play Mode; the elapsed-time test verifies visible checks, a 1.5-second hold, automatic closing, unchanged time scale and a manually opened drawer remaining open past the automatic hold.
- Playback tests temporarily disable the live core and substitute isolated services. Unity Test Framework handles entering/exiting Play Mode and restoring the Editor scene.
- The open-drawer capture in `Temp/HintChecklistAutoOpen.png` was inspected: the completed duster objective displays its checkmark and the existing drawer layout renders correctly.
- `PuzzlePresentationGateTests`: 12 passed, covering locked controls, unlock, reset and saved completion.
- Total: 42 passed, 1 pre-existing failure. The remaining failure is `Mirror_ControllersCompleteCleaningAndRotationSeparately_AndRestoreCompletedViews`: its old harness sends drag input without opening the popup/controller, while the current mirror requires both to be open. The same failure was reproduced using the unmodified HEAD test source under `Temp/`; the mirror runtime was not changed here.
- Editor console error query returned zero entries after these runs. Validation covers Editor and Editor Play Mode; a player build was not run.
