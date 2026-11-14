# Gameplay prefabs

## Chapter 1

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

## Chapter 2 메시 충돌 및 카메라 정책

아래 계측과 Play 검증은 작업 트리의 맵 80%·가구 크기 조정 환경에서 수행했다. 크기·배치 조정은 별도 변경이며, 이번 커밋은 충돌과 카메라 정책을 포함한다.


일반 가구·소품은 시각 MeshFilter와 같은 메시를 사용하는 정적 비볼록 MeshCollider로 설정했다. Props의 기존 충돌체 82개를 제거하고 메시 충돌체 242개를 연결했다. 기존에 충돌이 없던 작은 장식·손잡이·화분 잎도 같은 원칙으로 메시 충돌을 갖는다. 현재 CH2에는 Rigidbody가 없으며, 향후 동적으로 움직이는 물체를 만들 때는 비볼록 메시를 그대로 동적 Rigidbody 아래에 두지 않도록 별도 검토해야 한다.

| 분류 | Camera Collision | Fade Enabled | 물리 충돌 |
| --- | --- | --- | --- |
| 일반 가구·소품 41개 그룹 | Ignore | 꺼짐 | 시각 메시와 같은 MeshCollider |
| RoomGeometry (계단 난간 제외), 문 2개, 벽·천장 몰딩 8개 그룹 | Block | 꺼짐 | 구조·문의 기존 충돌 유지, 계단·몰딩은 메시 충돌 |
| `CH02_PROP_Stair_hoding` | Ignore | 꺼짐 | 시각 메시와 같은 MeshCollider |

CameraOccluder는 최초 52개 그룹에 정책과 렌더러 연결을 명시했고, 아래 난간 개별 설정을 더해 현재 53개다. Ignore는 카메라 boom/volume 보정을 우회하며 플레이어 이동용 물리 충돌을 끄는 옵션이 아니다. Fade는 별도 설정이며 CH1의 고정 가구처럼 꺼뒀다. 기존 CH1 전체가 단일 정책인 것은 아니므로 CH1의 상호작용·이동 물체 설정을 일괄 변경하지 않았다.

최초 적용에서는 벽·창문·바닥·문·계단의 기존 충돌체 84개와 계단 경사면·발판 4개를 보존했다. 이 시점의 충돌체는 BoxCollider 81개, MeshCollider 245개였으며, 이후 계단 변경은 아래에 기록한다. 현재 맵에는 별도 Ceiling 오브젝트가 없으며 새 보이지 않는 천장을 추가하지 않았다. 기존 상부 구조와 몰딩은 Block 정책을 따른다. 앞서 적용한 맵 80%와 가구 크기·배치는 유지한다.

Unity 6000.4.2f1에서 `ChapterTwoCollisionTests` 3개와 기존 `CameraCollisionTests` 15개를 Editor fixture 직접 호출로 통과했다. 저장한 프리팹의 정책·메시 참조·계단 램프 보존, 물리 Raycast, 카메라 차단/무시와 Fade 독립성을 검사했다. 변경 전후 Transform·Renderer·MeshFilter·Light 직렬화 블록 894개가 일치했다. 중첩 프리팹의 렌더러 참조·새 컴포넌트 연결 때문에 stripped 참조 레코드 196개가 추가되며, 기존 시각 오브젝트가 새로 복제된 것은 아니다. 최초 직렬화 검사는 새 레코드를 모두 새 컴포넌트로 가정해 실패했고, 실제 중첩 참조인지 구분하는 검사로 보완했다.

메인이 시작한 CH2 Play 세션에서 실제 MeshCollider 소품을 분리한 물리 진단을 실행했다. 물리 Raycast는 소품에 적중했고 실제 CameraMinimumDistanceResolver의 카메라 쿼리는 소품을 무시해 뒤쪽 Block 장애물에 적중했다. CameraOcclusionFader가 소품 재질을 교체하지 않는 것도 확인했다. 최초 진단은 런타임 Transform 이동 후 Bounds를 동기화 전에 읽어 실패했으며, `Physics.SyncTransforms` 뒤 Bounds를 읽도록 진단 코드를 수정해 통과했다. 기존 이동 입력 API를 통해 계단을 왕복하고 상승·하강 각 3개 경유점의 도달·접지를 확인했다. 입력·아날로그·백그라운드 실행 설정을 복구한 뒤 검증 소유 Play만 종료했다.

툰 재질 332개 슬롯 및 CH1·CH2 씬, 양 챕터 툰 재질·매핑, CH1 맵·문, CH2 플레이어 등 보호 파일 182개는 변경 전 해시와 일치했다. 새 메시 cooking/물리/카메라 오류는 확인되지 않았다. `Artifacts/Diagnostics/ch2-collision-camera-2026-11-14`에 변경 전 프리팹, 적용 소스, 검사 결과, Play 캡처를 보관한다. 실제 키보드 이벤트·전체 가구 이동 동선·대상 플랫폼 빌드·물리 성능 프로파일링은 수행하지 않았다.

### 계단 경사 충돌체 제거 및 난간 메시 충돌

후속 요청에 따라 `CH02_PROP_Stair/Collision`의 `LowerFlightRamp`, `UpperFlightRamp` BoxCollider 2개를 제거했다. 계단 본체에는 시각 MeshFilter와 같은 정적 비볼록 MeshCollider를 연결하고 RoomGeometry의 Block·Fade 꺼짐을 유지했다. 평평한 `TurningLanding`, `UpperLanding` BoxCollider는 유지한다.

`CH02_PROP_Stair_hoding`의 BoxCollider 32개는 시각 메시와 같은 MeshCollider 1개로 교체했다. 난간 자체 CameraOccluder를 Ignore·Fade 꺼짐으로 지정해 상위 RoomGeometry의 Block보다 우선하도록 했다. 이 시점의 맵 충돌체는 BoxCollider 47개, MeshCollider 247개였다.

수정한 `ChapterTwoCollisionTests` 4개를 Editor fixture 직접 호출로 통과했고, 보호 파일 182개의 해시는 그대로였다. 메인이 시작한 CH2 Play에서 기존 이동 입력 API로 상승을 시도했으나 첫 경유점에 도달하지 못하고 계단 입구 부근(-2.66, 0.10, -2.84)에서 접지 상태로 멈췄다. 앞 절의 계단 왕복 성공은 경사 충돌체가 있던 이전 상태의 결과다. 이번에는 플레이어 이동 수치를 바꾸거나 경사 충돌체를 복원하지 않았다. 실제 메시 계단을 걸어 오르는 처리는 추가 조정이 필요하며 하강·실제 키보드 이벤트는 검증하지 않았다.

새 Console 경고·오류는 없었고 입력·아날로그·백그라운드 실행 설정을 복구한 뒤 검증용 Play를 종료했다. 씬은 저장하지 않았으며 종료 후 dirty=false였다. 변경 직전 프리팹과 적용 소스, 설정 검사 및 상승 실패 결과는 `Artifacts/Diagnostics/ch2-collision-camera-2026-11-14/stair-mesh-update`에 보관한다.

### CH02_PROP_Block 위 플레이어 부유 수정

`CH02_PROP_Block`은 높이가 다른 판자들을 하나의 BoxCollider로 감싸고 있어 낮은 판자 위에서도 가장 높은 판자의 높이로 충돌했다. 대표 지점(-1.955, -5.704)의 실제 표면 Y는 약 2.102인데 기존 박스 상단은 2.224여서 약 0.122의 틈이 생겼다. 해당 BoxCollider 1개를 제거하고 시각 MeshFilter와 같은 정적 비볼록 MeshCollider 1개로 교체했다. RoomGeometry의 카메라 Block·Fade 꺼짐, 플레이어 이동·SkinWidth·계단 발판 설정은 유지한다. 현재 맵 충돌체는 BoxCollider 46개, MeshCollider 248개다.

`ChapterTwoCollisionTests`에 낮은 판자의 실제 충돌 높이를 확인하는 회귀 검사를 추가해 Editor fixture 직접 호출 5개를 통과했다. 변경 전후 각각 메인이 시작한 CH2 Play에서 같은 지점 위로 플레이어를 옮겨 자연 낙하·접지를 확인했다. 플레이어 충돌 바닥 Y는 2.234409 → 2.112197로 내려왔고 Grounded=true였다. 수정 후 중심 Raycast 표면과의 간격 0.010158은 기존 Motor SkinWidth=0.01 수준이며, 전후 Game View에서도 판자 위에 서는 모습을 확인했다. 이는 위치를 직접 설정한 접지 진단이며 실제 키보드로 올라가는 경로·모든 판자 틈·전체 챕터 검증은 아니다.

검증용 Play를 종료하고 백그라운드 실행 설정을 복구했으며 씬은 dirty=false다. CH1·CH2 씬, 플레이어, 재질·매핑 등 보호 파일 182개는 기존 해시와 일치했다. 변경 직전 프리팹, 적용·진단 소스, 전후 화면 및 접지 결과는 `Artifacts/Diagnostics/ch2-block-grounding-2026-11-14`에 보관한다. 경사 충돌체 제거 후 계단 입구에서 상승하지 못하는 앞 절의 문제는 이번 변경 범위에 포함하지 않았다.
