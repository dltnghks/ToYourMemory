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

## Chapter 2 가구 크기 조정 (2026-11-14)

`Assets/04.Prefabs/Chapter02/CH02_Map.prefab`에서 CH1의 같은 종류 가구 높이를 기준으로 첫 조정을 적용했다. 양쪽 플레이어의 충돌 높이는 0.30이며 플레이어 크기는 유지한다. 다른 모델이므로 폭·깊이를 강제로 맞추지 않고 균일 비율로 줄였다.

| 대상 (`Props/` 아래) | 기존 높이 | 조정 높이 | 기존 대비 배율 |
| --- | ---: | ---: | ---: |
| `bedside_table_01_root` | 1.010 | 0.621 | 0.6152 |
| `child_stool_02_mesh` | 0.553 | 0.446 | 0.8060 |

협탁과 스툴은 외형의 바닥 중심을 기준으로 줄여 접지 높이를 보존했다. 별도 형제 오브젝트인 협탁 위 `bunch_of_tulips_root`도 협탁의 기준점과 배율로 함께 조정해 상판에 붙어 있도록 했다. 자식 충돌체는 부모 배율을 따라 줄어든다. 프리팹 내 세 Transform의 위치·크기만 변경했으며 CH2 씬의 툰 재질 오버라이드는 유지된다.

기존 `CH02_PROP_Stool`은 높이 0.427로 CH1 스툴과 비슷해 유지했다. 문·창·벽·계단과 다른 가구는 이번 첫 조정에 포함하지 않았다. 특히 문 크기는 개구부·벽과 함께 검토해야 한다.

Editor에서 저장 후 프리팹을 다시 열어 목표 높이와 접지·꽃병 접촉을 확인했다. CH2 씬에서도 협탁 상판과 스툴 좌판 충돌체에 직접 Raycast가 적중하고, 툰 재질 332개 슬롯의 기존 연결과 누락 스크립트 0개를 확인했다. 같은 구도의 Scene View 전후 캡처는 `Temp/ChapterTwoScale/CH2TableBefore.png`, `CH2TableAfter.png`, `CH2StoolBefore.png`, `CH2StoolAfter.png`에 있다. CH1 씬·맵·플레이어와 CH2 씬·플레이어·툰 매핑 6개 파일은 SHA-256이 변경 전과 일치했다.

이번 변경은 Editor 치수·물리 질의·시각 검사까지 확인했다. Play 중 이동·전체 챕터 플레이·빌드는 수행하지 않았다. 다음 확인은 `Chap_02`에서 1층 협탁과 2층 둥근 스툴 옆에 플레이어를 두고 크기 체감과 통행을 비교하는 것이다.

### 일반 가구·소품 추가 조정

첫 조정에 이어 책상·좌석·수납장 등의 크기를 맞췄다. CH1 책상 높이 0.789, 스툴 좌면 높이 0.446, 협탁 높이 0.621을 기준으로 사용했다. 모델이 다른 스탠드·큰 식물·벽 수납장·액자의 80% 배율은 시각 검수용 조정값이며 동일 모델 간 실측 일치를 의미하지 않는다.

| 대상 | 기존 → 조정 후 |
| --- | --- |
| 1층 책상 `CH01_PROP_Under_Desk` | 높이 0.987 → 0.789 |
| 1층 벤치 `interior_furniture/ottoman_001_grp` | 좌면 높이 0.519 → 0.446 |
| 2층 서랍장 `interior_furniture/cabinet_001_grp` | 높이 0.748 → 0.621 |
| 2층 안락의자 `interior_furniture/sofa_001_grp` | 좌면 높이 0.496 → 0.446; 등받이 포함 높이 1.221 → 1.098 |
| 2층 상부 수납장 책상 `CH02_PROP_Desk` | 전체 높이 3.022 → 1.898; 상판 높이는 바닥에서 0.789 |
| 벽 수납장 `victorian_shelf_root/CH01_PROP_Shelf` | 높이 1.299 → 1.040 |
| 바닥 스탠드 `common_table_lamp` | 높이 1.427 → 1.142 |
| `CH_02_Prop_interior_plant_strelizia`, `interior_plant_kentia_root`, `interior_plant_monstera_root` | 각각 기존의 80% |
| 1층 책상 위 벽 액자 `small_wall_frame_root` | 기존의 80%; 그림 앞면의 위치를 보존해 벽에 묻히지 않도록 보정 |

가구의 바닥 접지와 벽에 맞닿는 기준면을 보존하고, 별도 형제 오브젝트인 책·촛대·축음기·화분·탁상등을 받침 가구와 같은 변환으로 옮겼다. `victorian_shelf_root`에는 벽 수납장과 책상 손잡이가 섞여 있어 전체 루트를 줄이지 않고 수납장 자식과 책상 부속을 각 가구에 맞춰 조정했다. 책상등의 별도 `Lighting/Floor_Light`도 함께 옮겨 축소했고 Light Range는 1.63 → 1.024로 맞췄다. 추가 조정은 가구·소품 Transform 29개와 조명 Transform 1개, 해당 Light Range에 한정된다. 문·창·벽·계단·플레이어와 기존 협탁·스툴 조정은 유지한다.

저장 후 프리팹을 다시 로드해 가구·소품 29개의 외형 경계를 확인했다. 자식 BoxCollider 56개의 경계가 부모 변환과 일치했고 최대 오차는 0.000001 미만이었다. CH2 씬에서 56개 충돌체에 직접 Raycast도 적중했다. 툰 재질 332개 슬롯 연결, 플레이어 충돌 높이 0.30, 누락 스크립트 0개를 확인했다. 보호 파일 8개(CH1·CH2 씬, CH1 맵, 양쪽 플레이어, CH2 툰 매핑 및 작업 전부터 수정 중인 높이표 퍼즐 스크립트 2개)는 SHA-256이 유지됐다.

`Temp/ChapterTwoScaleExpansion`에 전후 캡처 4장과 `CH2DeskContactAfter.png` 근접 캡처를 남겼다. 독립 정지 화면 검수 후 난간에 가렸던 책상·스툴 바닥 접점을 가까이서 추가 확인했다. 이번 검증은 Editor 치수·물리 질의·시각 검사이며 Play 입력·전체 챕터·빌드는 수행하지 않았다. CH2 씬을 열어 둔 상태에서 플레이어와 가구의 크기 체감 및 이동 동선을 확인하면 된다.

### 맵 구조 80% 비교

맵 자체가 플레이어 대비 넓다는 검토에 따라 `CH02_Map` 루트 배율을 1 → 0.8로 줄였다. 벽·바닥·문·창·계단·몰딩·러그는 함께 축소하고, 가구·소품은 22개 배치 묶음(Transform 50개)의 배율을 보정해 현재 월드 크기를 유지했다. 책상 위 물건·벽등과 그 조명도 같은 묶음으로 옮겼다. 일반 공간 조명 3개의 위치·범위는 맵에 맞춰 줄이고, 크기를 유지하는 조명 기구의 범위는 유지했다.

| 측정 | 100% | 80% |
| --- | ---: | ---: |
| 1층 바닥 폭 × 깊이 (계단 구역 포함) | 4.038 × 11.940 | 3.231 × 9.552 |
| 2층 바닥 폭 × 깊이 | 4.038 × 7.813 | 3.231 × 6.251 |
| 1·2층 바닥 높이 차이 | 4.178 | 3.343 |

가구 Renderer 233개와 Collider 81개의 월드 치수 오차는 0.000002 미만이었다. `Chap_02.unity`의 `Player/PlayerLolo` 시작 위치는 (1.34, 4.319, -2.805) → (1.072, 3.4552, -2.244)로 옮겼다. 플레이어 크기·이동 수치·카메라 설정은 바꾸지 않았다. 편집 중 카메라 가림 보정으로 생기는 카메라 Transform 미리보기 값은 씬에 추가 저장하지 않았다. 실제 씬 파일 변경은 PlayerLolo 위치 3개 필드뿐이다.

좁아진 구조에 걸리던 창가 선반·화분을 받침대 위로 함께 보정하고, 2층 서랍장·화분을 벽에서 약 0.03 안쪽으로 옮겼다. 독립 화면 검수에서 책상 위 소품이 벽 액자를 가리는 것을 확인해 액자의 기존 책상 위 여백도 복원했다. 가구·구조 Collider 81 × 84 비교에서 원본 대비 0.01 이상 깊어진 겹침은 없었고, 서로 다른 가구 묶음 사이의 관통도 없었다. 원본과의 비교는 별도 프리팹 미리보기 인스턴스에서 수행했다.

메인이 시작한 CH2 Play 세션에서 새 스폰의 접지를 확인했고, `StarterAssetsInputs.MoveInput`에 진단 입력을 넣어 기존 이동 처리를 통해 계단 중앙 경로를 왕복했다. 상승·하강 각각 3개 경유점에 도달하고 모든 경유점에서 Grounded를 확인했다. 첫 시도는 백그라운드 실행 비활성화로 진행하지 못했으며, 해당 Play 세션에서만 `Application.runInBackground`를 켠 뒤 재실행해 통과했다. 입력·아날로그 옵션·백그라운드 설정을 복구하고 테스트 Play를 종료했다. 키보드의 실제 이벤트·계단 가장자리·전체 챕터·빌드는 검증하지 않았다.

툰 재질 332개 슬롯과 프리팹 오브젝트 ID 1,527개가 유지됐고 누락 스크립트는 0개였다. CH1 씬·맵·양쪽 플레이어 프리팹·CH2 툰 매핑 및 기존 작업 중인 높이표 스크립트 2개(보호 파일 7개)는 SHA-256이 그대로다.

전후 화면·Play 캡처와 진단 JSON은 `Artifacts/Diagnostics/ch2-map-scale-80-2026-11-14`에 있다. `baseline-100` 폴더는 이번 축소 직전의 맵·씬 복사본이며, 앞서 조정한 가구 크기와 툰 적용을 포함한다. 배율 비교를 되돌릴 때 Git HEAD의 맵과 혼동하지 않는다. 현재 프로젝트에는 80% 비교안을 적용한 상태다.

### CH2 메시 충돌 및 카메라 정책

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

### 남은 에셋 변경 커밋

후속 커밋에는 앞서 적용한 맵 80%·가구 크기와 배치, CH2 재질 참조의 프리팹 반영 및 씬 오버라이드 정리도 포함한다. 현재 작업 트리에서 제거돼 있던 `TurningLanding`은 삭제 상태로 포함하고 `UpperLanding`은 유지했다. 따라서 최종 충돌체는 BoxCollider 45개, MeshCollider 248개이며 구조·문 Block 충돌체는 50개다. 회귀 검사를 이 상태에 맞춰 갱신한 뒤 Unity Edit Mode 검사 5/5를 통과했다. 결과는 `Artifacts/Diagnostics/ch2-collision-camera-2026-11-14/tests-precommit.json`에 보관한다. 이번 커밋 정리에서는 새로운 Play·전체 동선·빌드 검증을 수행하지 않았다.

함께 남아 있던 CH1 씬 Transform 오버라이드, CH1 문 재질과 카메라 Block 정책, 설정창 앵커·색상, 챕터 이동 확인창의 `계속하기` 문구도 현재 편집 상태로 커밋했다. 두 맵·CH1 문·설정창·이동 확인창 프리팹에서 누락 스크립트와 빈 재질 슬롯은 모두 0개였다. 검사 후 기존 Chap_01 씬은 Play 정지·dirty=false였으며, 이 에셋 편집의 전체 Play 검증은 수행하지 않았다.
