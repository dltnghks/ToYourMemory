# Chapter 1 gameplay prefabs

`Assets/04.Prefabs/Chapter01/Gameplay` contains the gameplay objects placed in
`CH01_Map.prefab` as nested prefab instances.

- `Puzzles`: the ten puzzle objects, including their visuals, colliders,
  interaction components, controllers and camera presentation anchors.
- `Movable/CH01_MovableBox.prefab`: common box physics, movement, camera collision,
  dust effects and save component. Its empty visual branch is filled by variants.
- `Movable/CH01_Box01.prefab`, `CH01_Box02.prefab`, `CH01_Box03.prefab`: box variants
  retaining the original meshes, collision shapes and movement settings.

`BoxStack` remains a placement group in the map, containing the Box02 and Box03
instances. Existing hierarchy names are preserved; the towel instance is still
named `CH01_PUZZLE_PROP_towel`, with source asset `CH01_RepairTowel.prefab`.

Edit an object's internal visuals, interaction, physics or camera presentation in
its source prefab. Set its chapter position and rotation on the map instance.
Keep cross-object bindings on the map: the curtain's nine unlock targets, the
ladder's door placement anchor, and the desk's drawer occlusion renderers.

`SaveableWorldTransform.objectId` and its map-relative `reference` belong to each
placement. The existing map IDs are preserved as instance overrides; source
prefabs leave these fields empty. When adding a movable object to Chapter 1, run
`ToYourMemory/Setup/Save/Configure Chapter 1 Movable Objects` and update the chapter
scene's save bindings. Do not apply placement IDs or map references back to source
prefabs.

`ChapterOneGameplayPrefabTests` checks the nested assets, box inheritance, puzzle
connections, placement save IDs and the chapter scene's references.
