# 챕터별 소프트 툰 적용

`Assets/00.Scenes/Chap_01.unity`의 배경·소품·플레이어에 소프트 툰 재질을 적용했다. 렌더러 173개의 재질 슬롯 200개에 복제 재질 100개를 연결했다. 원본 재질과 `CH01_Map`, `CH01_Player` 프리팹은 유지한다. 챕터 2 적용 내역은 아래에 기록한다.

유리 등 반투명 재질과 별도 셰이더를 사용하는 슬롯 5개는 변환에서 제외했다. Canvas 아래의 퍼즐 UI도 대상에서 제외한다. 텍스처·색·노멀맵·AO·발광 값을 복사하고, 기존 상호작용 아웃라인과 카메라 가림에 따른 투명화를 지원한다.

## 적용 및 복원

편집 모드에서 Unity 메뉴를 사용한다. 메뉴 실행 시 챕터 1을 열고 씬을 저장한다.

- 적용: `ToYourMemory > Look Dev > Chapter 1 > Apply Soft Toon`
- 복원: `ToYourMemory > Look Dev > Chapter 1 > Restore Original Materials`

복제 재질은 `Assets/02.Art/Chapter01/Materials/SoftToon`에 있다. 재적용할 때 기존 복제 재질을 재사용하므로 Inspector에서 조절한 툰 표현을 유지한다. 명암 경계·부드러움·환경광 세기는 [Shader Graph 편집 안내](SoftToonGraph.md)를 참고한다.

원본 연결 정보는 `Assets/01.Scripts/Editor/LookDev/ChapterOneSoftToonMap.asset`에 저장한다. 복원 기능을 유지하려면 이 파일도 함께 보관해야 한다. 씬의 렌더러 ID와 슬롯별 원본·툰 재질 참조를 사용하며, 사용자가 이후 다른 재질로 바꾼 슬롯은 복원·재적용 시 덮어쓰지 않는다. 복원 메뉴는 생성한 툰 재질 파일을 삭제하지 않는다.

현재 복제 재질 100개는 `SoftToon.shadergraph`를 사용한다. 텍스처·기존 조절값·재질 GUID와 씬 연결을 유지했다. 학습·비교용 씬과 재질, 비교용 구버전 코드 셰이더는 2026-11-08 정리했다. 게임용 적용·복원 메뉴와 그래프 열기 메뉴는 `ChapterSoftToonSetup`에서 제공한다.

## 검증

2026-10-25, Unity 6000.4.2f1 / URP 17.4 / Direct3D12에서 확인했다.

- `SoftToonMaterialTests` 5개 통과: 텍스처 좌표·색·발광 보존, glTF 기본 발광 처리, 반투명·커스텀 UV 제외, 카메라 투명화와 원본 복원.
- 재질 200개 슬롯을 원본으로 복원한 뒤 씬을 다시 열어 일치를 확인했다. 다시 적용하고 씬을 재로드해도 200개 슬롯이 일치했고, 복제 재질 수는 100개로 유지됐다.
- 원본 재질과 원본 맵·플레이어 프리팹의 의존성 해시가 바뀌지 않는 것을 확인했다.
- Play 모드 GPU 캡처에서 커튼 아웃라인과 플레이어 투명화의 화면 변화를 확인했다. 커튼의 열림·닫힘 시각 오브젝트를 임시로 전환해 캡처한 뒤 복구했으며, 퍼즐 진행 상태는 바꾸지 않았다. 퍼즐 완료 흐름 전체를 검증한 것은 아니다.
- 캡처: `Temp/ChapterOneToonOutline.png`, `Temp/ChapterOneToonOpen.png`, `Temp/ChapterOneToonFade.png`. `Temp` 파일은 Git에 포함하지 않는다.
- `CameraOcclusionTests`는 9개 중 8개 통과했다. 기존 `CH1_AllCollidersHaveExplicitLocalMappingOrExclusion` 실패는 레거시 `CH1Map.prefab`의 `Winder_MusicBoxProp` 매핑 누락이며 이번 재질 변경과 별개다.

최종 Play 검증에서 새 셰이더·렌더링 오류는 없었다. 기존 `RoundStool/Collision`의 동적 Rigidbody와 비볼록 MeshCollider 조합 오류는 남아 있다. 앞선 즉시 씬 재로드·캡처 검사에서는 URP Volume/Render Graph 초기화 오류가 있었으나, 이후 Play 모드에서는 재현되지 않았다.

대상 플랫폼 빌드, GPU 성능 측정, 전체 챕터 플레이는 수행하지 않았다. 라이트맵·APV·조명 레이어를 사용하는 표현은 이 셰이더의 통합 검증 범위에 포함하지 않는다.

2026-11-08 학습·비교 자산 정리 검증: Unity 6000.4.2f1에서 컴파일 완료, `SoftToonMaterialTests`의 게임용 검사 6개 통과. 제거한 구버전 셰이더로부터의 전환 비교 검사는 함께 제거했다. 유지 자산 1,621개의 직접 의존성에서 삭제 대상 참조가 없음을 확인했고, 게임용 재질 100개의 그래프 연결과 기존 변경을 포함한 보호 파일 212개의 SHA-256 일치를 확인했다. 이번 정리에서는 게임 씬·프리팹을 저장하거나 재적용하지 않았으며 플레이 화면·대상 플랫폼 빌드는 새로 검증하지 않았다.

## 챕터 2 적용 (2026-11-14)

`Assets/00.Scenes/Chap_02/Chap_02.unity`의 배경·소품·플레이어에 CH1과 동일한 `SoftToon.shadergraph`를 적용했다. 렌더러 313개의 슬롯 332개에 복제 재질 75개를 연결했다. CH1과 같은 변환기를 사용하며 명암 관련 설정은 같은 그래프 기본값을 사용한다. 원본 텍스처·색·UV·노멀맵·AO·발광 설정을 유지한다.

CH1과 마찬가지로 씬의 재질 오버라이드로 적용한다. 원본 맵·플레이어 프리팹과 원본 재질은 수정하지 않았다. 별도 발광 셰이더를 사용하는 `M_Light_Blue` 슬롯 1개, 파티클 렌더러의 이동 먼지 효과, Canvas 아래 UI는 변환하지 않는다. 일반 변환 규칙도 반투명·커스텀 셰이더를 계속 제외한다.

- 적용: `ToYourMemory > Look Dev > Chapter 2 > Apply Soft Toon`
- 복원: `ToYourMemory > Look Dev > Chapter 2 > Restore Original Materials`
- 복제 재질: `Assets/02.Art/Chapter02/Materials/SoftToon`
- 원본 연결 정보: `Assets/01.Scripts/Editor/LookDev/ChapterTwoSoftToonMap.asset`

CH1의 기존 적용·복원 진입점을 유지하고 챕터별 경로만 분리했다. 서로 다른 씬의 매핑을 사용하면 중단한다. 재적용 시 기존 복제 재질과 GUID를 재사용하고, 사용자가 이후 바꾼 슬롯은 보존한다.

Unity 6000.4.2f1에서 컴파일 오류 없이 완료했다. `SoftToonMaterialTests` 6개는 Editor에서 fixture 메서드를 직접 호출해 통과했다. 실제 CH2의 슬롯 332개를 복원하고 씬을 다시 열어 원본 연결을 확인했으며, 재적용·재로드 후에도 툰 연결이 일치했다. 연속 재적용 시 씬·매핑·복제 재질 내용과 재질 수가 그대로 유지됐다. 보호 파일 158개(CH1의 기존 수정 씬, CH1 툰 재질·매핑·셰이더, CH2 원본 재질과 참조 프리팹)의 SHA-256이 변경 전과 일치했다.

같은 구도의 Scene View 전후 캡처에서 툰 명암과 텍스처를 확인했다(`Temp/ChapterTwoSoftToon/before.png`, `after.png`). 이번에는 Play 모드 입력, 챕터 전체 플레이, 대상 플랫폼 빌드, 성능 측정을 수행하지 않았다. CH2 씬에서 Play해 실제 카메라와 이동 중 표현을 확인할 수 있다.

## CH2 유리 재질 병합·툰 적용 (2026-11-15)

`origin/KSY/Final`의 `27df8999`에서 추가한 `M_Glass_Translucent`와 `T_Glass_Ripple_Amber`를 병합했다. 두 원본과 `.meta`는 원격 내용·GUID 그대로 유지한다. 현재 `CH02_Map.prefab`의 나머지 슬롯은 이미 툰 재질을 사용하므로 새 유리만 같은 SoftToon 그래프로 복제했다. 원격이 지정한 `arched_window_door_root`의 `anchor_001_grp/glass_007_mesh`, `anchor_002_grp/glass_010_mesh`, `glass_017_mesh` 세 슬롯에 연결한다.

새 재질은 `Assets/02.Art/Chapter02/Materials/SoftToon/Toon_19410240bc69b4f48a11f864ff7e5440_2100000.mat`이다. 원본의 Base Map·UV·색·알파 `0.78431374`를 유지하고 Transparent·SrcAlpha/OneMinusSrcAlpha·Queue 3000·ZWrite 꺼짐·Cast Shadows 꺼짐을 적용한다. 원본 Lit의 물리 기반 하이라이트 대신 기존 SoftToon 명암과 하이라이트를 사용한다. 일반 변환기의 반투명 제외 규칙은 유지하며, 이번에 명시적으로 요청한 유리만 별도 변환했다.

씬 재질 오버라이드 충돌은 기존 씬을 유지하고 프리팹의 해당 세 슬롯에 원격 변경을 반영하는 방식으로 해결했다. 실제 Chap_02에서도 세 유리가 새 재질을 상속한다. 맵 프리팹 diff는 재질 GUID 세 줄뿐이며 크기·배치·충돌·Fade와 기존 Desk Deco·축음기 음영 보정은 그대로다. 씬 파일과 기존 툰 재질·셰이더·매핑을 포함한 보호 파일 362개의 SHA-256이 유지됐다.

Unity 6000.4.2f1에서 `SoftToonMaterialTests` 9/9 통과, 셰이더 오류 없음. 실제 CH2 씬을 임시 카메라로 렌더해 원본 Lit 유리와 툰 유리의 무늬·색·투명 표면을 비교했다. 최초 캡처는 뒷면을 바라봐 유리가 렌더되지 않아 유효한 비교에서 제외했고, 반대쪽 카메라의 최종 비교에서 유리 영역만 달라지는 것을 확인했다. 검증용 프리팹 로드의 객체 ID 조회와 그래프 `_CastShadows` 재검증에서 확인한 초기 실패도 보존하고 경로 조회·설정 보완 후 다시 통과했다. 진단 소스·최초 결과·최종 검사·비교 이미지는 `Artifacts/Diagnostics/ch2-final-toon-2026-11-15`에 있다. 원래 Chap_01 씬·dirty=false를 복원했으며 Play 입력·대상 플랫폼 빌드·성능은 이번 범위에서 검증하지 않았다.
