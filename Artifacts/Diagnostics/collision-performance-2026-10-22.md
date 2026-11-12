# Chapter 1 collision performance investigation

## Result

High contact-movement CPU costs were reproduced for the current RockingHorse,
CH01_PROP_LadderShelf, and ToyTrain collision meshes. This is a measured local
CPU cost issue, not a demonstrated release-build FPS regression. The scene's
idle physics simulation was inexpensive.

No production scripts, collision assets, scene contents, or project settings
were changed during this investigation. Play Mode was stopped afterwards.
The temporary background-execution override was restored to false.

## Environment

- Date: 2026-10-22, Asia/Seoul.
- Unity: 6000.4.2f1, Editor Play Mode, Windows.
- Scene: Assets/00.Scenes/Chap_01.unity.
- CPU: Intel Core i5-13600KF.
- GPU: NVIDIA GeForce RTX 4060.
- Game view: 1920 x 1080.
- Player capsule copied from CH01_Player: scale 0.25, height 1.2, radius 0.52.
- Colliders under test are static non-convex MeshColliders, without Rigidbodies.

## Warm idle scene capture

The game remained in Playing state throughout a 15.011-second capture covering
1,694 actual game frames, with no automated movement. ProfilerRecorders were
disposed afterwards. A prior zero-game-frame capture was rejected, and the first
valid capture included Boot/loading, so neither is used as the warm baseline.

| Marker | Average per game frame | Recorder frame p95 |
| --- | ---: | ---: |
| PlayerLoop | 6.135 ms | 6.752 ms |
| Physics.Simulate | 0.041 ms | 0.098 ms |
| FixedUpdate.PhysicsFixedUpdate | 0.049 ms | 0.119 ms |
| Physics.Raycast | 0.013 ms | 0.015 ms |
| GPU Frame Time | 3.017 ms | 3.252 ms |

These markers overlap; do not add them together. Physics.Simulate does not
include all CharacterController movement and query costs. The memory/query
counter totals were not used: SumAllSamplesInFrame can sum repeated counter
emissions and does not represent a unique memory footprint or query total.

## Isolated contact workload

Temporary collision-only copies were created away from the gameplay scene.
The original colliders and player were left untouched. A capsule with the
authored Lolo settings was settled on a sampled walkable top surface.

Each timed unit performs GroundedCheck followed by MoveCharacter, which calls
CharacterController.Move and GroundedCheck again. Audio is suppressed and no
animation is attached. Stopwatch timings exclude setup, mesh cooking, reset,
Physics.SyncTransforms, and reflection used to prepare jump velocity.

The first small-step run used 5,120 timed units per prop/configuration. A repeat
used 384 units, with essentially the same costs. The gameplay-sized displacement
run used 384 units per prop/configuration, with the current 0.75 m/s speed at
60 Hz, a normalized diagonal, downward grounded velocity plus gravity, and
direction reversed every four calls. Two gameplay-step runs agreed on the
priority order. These are synchronous microbenchmarks, not recorded end-to-end
gameplay frames or an FPS A/B test.

| Prop | Small-step repeat average | 60 Hz step average | Step batch p95 |
| --- | ---: | ---: | ---: |
| RockingHorse | 4.035 ms | 5.507 ms | 5.548 ms |
| CH01_PROP_LadderShelf | 2.591 ms | 4.258 ms | 4.291 ms |
| ToyTrain | 1.495 ms | 2.287 ms | 2.315 ms |
| ToyBox | 0.154 ms | 1.304 ms | 1.310 ms |
| DinosaurToy | 0.484 ms | 0.759 ms | 0.765 ms |
| Ceiling lamp (lamp_grp) | 0.412 ms | 0.548 ms | 0.560 ms |
| Outdoor Lantern 01 | 0.147 ms | 0.289 ms | 0.299 ms |
| Outdoor Lantern 02 | 0.150 ms | 0.282 ms | 0.285 ms |
| BeanBag | 0.062 ms | 0.080 ms | 0.083 ms |

The small-step runs retained support for every timed unit. In the final wider
step run ToyBox retained support for 288/384 units and LadderShelf for 336/384;
other props retained it for all units. Their wider-step averages therefore
include brief unsupported movement and are not pure steady-ground measurements.
The p95 values above are percentiles of 32-call batch averages, not individual
frame-tail latencies.

Replacing only the temporary test geometry with one bounding BoxCollider lowered
the same contact workload to approximately 0.0032 ms per unit. The box is only a
CPU-cost reference: it changes geometry, fills gaps, and is not a validated
gameplay-equivalent replacement. This comparison supports collision geometry
as the dominant cost factor but does not establish the exact low-poly mesh
needed for a production fix.

For the final RockingHorse run, the pre-move ground probe took about 0.209 ms,
while MoveCharacter including its post-move probe took about 5.299 ms. Thus the
cost is not explained solely by the added pre-move grounding checks.

A 60 FPS frame budget is 16.67 ms. A 5.5 ms contact workload is substantial,
but these per-prop costs must not be summed as if a player contacted every prop
each frame, nor added mechanically to the idle capture to predict FPS.

## Separate Console finding

Unity reported a dynamic Rigidbody with a non-convex MeshCollider at
CH01_Map/Props/Room_01_0528/RoundStool/Collision, mesh
CH01_PROP_RoundStool_cushion. This is outside the recently configured prop set.
It is a separate unsupported collider configuration, not confirmed as the cause
of the measured contact costs. It was not changed.

## Recommendation and limits

Prioritize simplifying collision geometry for RockingHorse, LadderShelf, and
ToyTrain, preserving walkable surfaces and meaningful openings. Follow with
ToyBox and DinosaurToy as needed. Reuse these measurements after any change.

Before claiming release performance is acceptable, profile representative
walking/jumping routes in a built player on the minimum target hardware,
including loading/cooking and memory. This investigation did not produce a
release build or a standalone memory/cooking benchmark.

Temporary raw captures and diagnostic scripts are under Temp/CollisionPerformance*
and Temp/ChapterOneCollision*. They are not production files and may be removed
by Unity. This report preserves the conclusions and measurements.
