# Curtain shadow investigation

- Observed in the user's active Chapter 1 Play Mode session with the curtain Completed: both closed curtain renderers were inactive; the open model cast two-sided shadows.
- The scene had one lightmap asset but no active renderers assigned to it. Active lights had no cookies.
- Temporarily disabling the open model's shadows preserved the old cross-shaped ceiling pattern.
- Temporarily disabling shadows on CH01_BG_WindowFrame_01 and the two CH01_PROP_window renderers removed the cross pattern. Original modes were restored after each diagnostic capture.
- Applied Cast Shadows Off to those three legacy window renderers in CH01_Map.prefab and the active runtime instance. Renderers remain visible; no collider or puzzle state changes were made.
- Current open curtain renderer still casts two-sided shadows. The user's Completed state and running Play Mode session were preserved.
- [Before](before.png) / [after](after.png) captures show the verified result. No build or new automated test run was performed for this asset-only correction.
