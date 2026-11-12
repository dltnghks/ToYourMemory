# 이동 및 아이템 획득 VFX

## 적용 범위

| 효과 | 적용 대상 | 재생 시점 | 종료 시점 |
| --- | --- | --- | --- |
| 이동 연기 | CH01_Map의 Box01, Box02, Box03, RoundStool, Ladder 하단 | 잡은 상태에서 실제 수평 이동이 감지될 때 | 이동/잡기 종료 시 방출 중단, 남은 입자는 자연 소멸 |
| 발밑 연기 | PlayerLolo/Character | 이동 오브젝트의 연기와 함께 | 이동/잡기 종료 시 방출 중단 |
| 획득 중앙 효과 | ItemAcquiredPopup 최상단 자식 AcquisitionBurst | 팝업 진입 애니메이션 완료 후 1회 | 재생 완료 또는 팝업 닫기 |
| 아이콘 글로우 | 아이템 아이콘 바로 앞 형제 IconGlow | 팝업 진입 애니메이션 완료 후 반복 | 팝업 닫기 |

일시 정지, 대화, 다른 팝업 표시 중에는 이동 연기를 정리한다. 비활성화 시에도 남은 연기를 제거한다. 발밑 연기는 오브젝트를 옮길 때만 재생한다.

## 구성

- `MovableObject`의 기존 이동 판정과 `MovementDustVfx`를 연결한다. 입력만 있고 실제 이동이 없는 경우에는 방출하지 않는다.
- 연기는 msVFX의 Stylized Smoke 2를 프로젝트 전용 프리팹으로 조정했다. URP용 셰이더는 원본 텍스처의 검은 배경을 투명하게 처리한다.
- 획득 효과는 Lana Studio의 Flash_ellow, 글로우는 Shine_ellow를 사용한다. 원본 에셋은 수정하지 않았다.
- `ItemAcquiredPopupVfx`는 팝업의 VisibilityChanged를 구독한다. `UIParticleEffect`는 원본 ParticleSystemRenderer와 머티리얼을 VFX 전용 카메라로 렌더링하고, RenderTexture 출력을 RawImage로 팝업 Canvas에 표시한다.
- UI 파티클은 비스케일 시간을 사용한다. 출력 RawImage는 입력을 가로채지 않으며, 닫기·비활성화 시 생성한 RenderTexture, 합성 머티리얼, 카메라 및 파티클 인스턴스를 정리한다. 추가 패키지는 없다.

## UI 렌더링

`UIParticleEffect`의 UI 렌더링 경로는 **원본 ParticleSystem → VFX Camera → RenderTexture → RawImage**다. 원본 에셋의 파티클 머티리얼, Stretched Billboard와 렌더러 설정을 네이티브 카메라 렌더링에 사용한다. 메시 Bake나 파티클 머티리얼 교체는 하지 않으며, 이전 UI 조정에서 제외했던 글로우의 Shadow와 제한했던 maxParticles도 원본 값으로 복원했다.

카메라는 검은 배경과 흰 배경의 RenderTexture 두 장을 렌더링한다. 검은 배경 결과에는 효과의 색이, 두 결과의 차이에는 배경이 통과하는 비율이 담긴다. UI 합성 셰이더는 이를 이용해 알파 혼합과 가산 혼합이 함께 있는 효과를 팝업 배경 위에 표시한다. RawImage의 형제 순서로 중앙 효과는 최상단, 글로우는 아이콘 뒤에 둔다.

합성 셰이더는 `ToYourMemory/UI/ParticleCameraComposite`, 머티리얼은 `Assets/06.UI/Materials/VFX/UIParticleCameraComposite.mat`이다. 출력 해상도는 기본 최장 변 512픽셀이고 출력 영역의 종횡비를 유지한다. 글로우는 확장된 촬영 영역의 표현을 보완하기 위해 1024픽셀을 사용한다. HDR ARGBHalf RenderTexture를 사용하며, 해상도를 높이면 작은 입자의 표현과 RenderTexture 메모리·렌더링 비용이 함께 증가한다.

`capturePadding`은 출력 사각형의 각 변에 추가할 UI 단위 여백이다. 카메라 촬영 범위와 RawImage 크기를 함께 넓혀 `effectScale`과 팝업 배치를 유지한다. 글로우는 520×520 영역에 각 변 400의 여백을 더해 1320×1320으로 촬영·표시하며, 원래 크기에서 잘리던 입자 가장자리를 담는다.

```csharp
effect.Configure(prefab, compositeTemplate, scale, prewarm, resolution: 512, padding: 0f);
```

팝업 진입 완료 시점에만 재생하며, 글로우의 1초 예열과 일시 정지 중 재생을 유지한다. 중앙 효과와 글로우는 각각 자체 카메라·RenderTexture 수명을 관리한다. 변경 후 실제 색상·투명도·늘어진 입자와 화면 해상도별 결과는 아래 검증 상태를 확인한다.

## 조정 위치

| 항목 | 위치 / 초기값 |
| --- | --- |
| 오브젝트 연기 | Assets/07.VFX/Movement/ObjectMovementDust.prefab — 입자 크기 0.168~0.3, 초당 14개 |
| 로로 연기 | Assets/07.VFX/Movement/LoloMovementDust.prefab — 입자 크기 0.112~0.2, 초당 9개 |
| 연기 수명 | 0.45~0.7초, World 공간, 최대 48개 |
| 색상 / 투명도 | Assets/07.VFX/Materials/MovementDust.mat |
| 오브젝트 발생 반경 | 각 MovementDustAnchor 아래 파티클의 Shape — Box03 0.16, RoundStool 0.24, 나머지 0.28 |
| 중앙 효과 크기 | 팝업 AcquisitionBurst의 UIParticleEffect.effectScale = 28 |
| 글로우 크기 / 예열 | 팝업 IconGlow의 effectScale = 22, prewarmSeconds = 1 |
| 글로우 촬영 여백 / 해상도 | 팝업 IconGlow의 capturePadding = 400, textureResolution = 1024 |

현재 저장된 팝업 프리팹은 중앙 효과와 글로우의 `effectScale`이 모두 55로 조정되어 있다. 위 표는 재적용 메뉴의 초기값이다.

메뉴 `ToYourMemory > Setup > VFX > Apply Movement and Pickup Effects`로 초기 구성을 다시 적용할 수 있다. 이 메뉴는 전용 프리팹과 설정을 초기값으로 다시 저장하므로, 유지할 튜닝은 `Assets/01.Scripts/Editor/VfxSetup.cs`에도 반영한다.

UI 효과만 다시 연결할 때는 `ToYourMemory > Setup > VFX > Apply Pickup Camera Effects` 메뉴 또는 `VfxSetup.ApplyPickupEffects()`를 사용한다. 이동 연기 설정은 건드리지 않는다.

새 이동 오브젝트에는 MovementDustVfx와 바닥 위치의 MovementDustAnchor를 추가하고 ObjectMovementDust의 ParticleSystem을 연결한다.

## 글로우 사각형 잘림 수정 검증 (2026-10-12)

- 기존 520×520 출력에서 `effectScale=55`인 글로우가 카메라 경계를 넘어가 사각형으로 잘렸다. 검은/흰 배경 GPU 캡처에서 1·1.5·3·5·10초 모두 경계 2044픽셀 전체에 색 또는 불투명도가 남아 있었다.
- 저장된 팝업의 IconGlow에 각 변 400의 여백을 적용했다. 같은 randomSeed와 5개 시점에서 확장된 1024픽셀 캡처의 경계 RGB와 복원 불투명도는 모두 0이다.
- 출력 영역과 카메라의 비율은 수평·수직 모두 UI 단위/원본 단위 = 55다. 잘림 수정은 IconGlow의 원래 RectTransform 520×520과 원본 파티클 머티리얼을 유지한다. 최종 프리팹에는 별도 위치 튜닝으로 글로우 Y 좌표 92→100도 반영했다.
- 주 Editor에서 스크립트 컴파일 완료. 별도 임시 Unity 6000.4.2f1 환경에서 EditMode 테스트 **11개 모두 통과**했다. 새 회귀 검증은 정사각형·직사각형 출력에서 여백을 추가해도 입자 크기와 원래 UI 배치를 유지하는지 확인한다. 음수 여백의 범위 제한도 확인했다. 결과: [Tests.xml](../../Artifacts/VFX/GlowPadding/Tests.xml).
- 실제 팝업 프리팹과 드라이버 아이콘을 별도 Preview Scene의 WorldSpace Canvas에 합성해 같은 입자 상태의 [수정 전](../../Artifacts/VFX/GlowPadding/Before.png) / [수정 후](../../Artifacts/VFX/GlowPadding/After.png) 화면을 비교했다. 사각형 경계가 사라지고 글로우가 자연스럽게 이어지는 것을 확인했다. 이 비교는 Play Mode의 실제 아이템 획득 이벤트를 실행한 결과가 아니다.
- 검증용 카메라·Canvas·파티클과 Preview Scene은 정리했다. Player 빌드는 실행하지 않았다.

## UI 렌더러 변경 검증 (2026-10-10)

- UI 렌더러를 네이티브 카메라/RenderTexture 방식으로 변경하는 작업에 맞춰 `ItemAcquiredPopupVfxTests`를 교체했다.
- 새 테스트 범위: 원본 머티리얼·Stretched Billboard 설정 유지, 두 RenderTexture와 RawImage 출력 생성, Stop 후 재생성, 비활성화·반복 정리, 누락 설정·해상도 범위·출력 크기 안전성, EditMode에서 공개 Play 호출 시 생성 방지.
- 주 프로젝트에서 새 스크립트 컴파일과 ShaderUtil 확인을 마쳤으며 새 합성 셰이더의 컴파일 메시지는 없다. 팝업의 중앙 효과·글로우 2개 모두 합성 머티리얼 연결을 확인했다.
- **별도 임시 환경**의 Unity 6000.4.2f1 + 동일 로컬 URP 17.4에서 새 EditMode 테스트 **9개 모두 통과**했다(total 9, passed 9, failed 0, skipped 0). 결과: [IsolatedUiVfxTests.xml](../../Artifacts/VFX/Validation/IsolatedUiVfxTests.xml).
- 위 테스트는 주 프로젝트 Editor에서 실행한 결과가 아니다. 주 Editor의 비동기 TestRunner 이후 main-thread dispatch가 멈춰, 열려 있는 Chap_01 Scene의 저장되지 않은 변경을 보존한 채 별도 환경에서 확인했다.
- 별도 환경에서 동일 randomSeed·시점의 원본 네이티브 렌더와 실제 GPU 합성 셰이더 출력을 5개 샘플로 비교했다: Flash 0.08/0.16/0.30초, Glow 1.00/1.50초.
- 선형 HDR RGB 수치에서 샘플별 평균 RGB 차이의 최댓값은 **4.6938e-05**, 최대 픽셀 RGB 차이는 **0.0151367**이었다. 0~1 범위로 강제 제한하지 않은 수치이며, 이 5개 샘플의 비교 결과로 기록한다.
- 수치 및 배치 완료 근거: [ComparisonResults.json](../../Artifacts/VFX/CameraComparison/ComparisonResults.json), [BatchCompletion.json](../../Artifacts/VFX/CameraComparison/BatchCompletion.json).
- 비교 이미지: Flash 0.08초 [원본](../../Artifacts/VFX/CameraComparison/Flash_0.08_Original.png) / [GPU 합성](../../Artifacts/VFX/CameraComparison/Flash_0.08_Composed.png), Glow 1.00초 [원본](../../Artifacts/VFX/CameraComparison/Glow_1.00_Original.png) / [GPU 합성](../../Artifacts/VFX/CameraComparison/Glow_1.00_Composed.png).
- 별도 WorldSpace Canvas의 실제 RawImage 출력을 6개 케이스로 확인했다: Flash/Glow 각각 alpha 1.0, alpha 0.5, RectMask2D clip. 기준 GPU 합성값과 비교한 선형 RGB 차이는 샘플별 평균의 최댓값 **0.000120261**, 최대 픽셀 차이 **0.00215375**였으며 검증 결과 success=true다.
- Canvas 근거: [Results.json](../../Artifacts/VFX/CanvasValidation/Results.json). 테스트 Canvas 이미지: [Glow alpha 0.5](../../Artifacts/VFX/CanvasValidation/Glow_Alpha0.5.png), [Flash RectMask2D clip](../../Artifacts/VFX/CanvasValidation/Flash_Alpha1.0_Clipped.png).
- 별도 임시 Play Mode의 ScreenSpaceOverlay Canvas에서 **8개 체크 모두 통과**했다. timeScale=0에서 두 public Play 호출 시작, 입력 비차단, 0.4초 뒤 글로우 화면 변화(53,811픽셀), Stop 즉시 상태·소유 참조 해제, deferred Destroy, 일시 정지 중 재개방·유효 RenderTexture 생성, 부모 Canvas 비활성화 시 두 효과 정리를 확인했다.
- 일시 정지 Play Mode 근거: [Results.json](../../Artifacts/VFX/PlayValidation/Results.json).
- 별도 Canvas의 RawImage 합성·일시 정지 재생·정리는 검증했다. **주 프로젝트의 실제 게임 획득 팝업 통합과 해상도별 최종 화면은 아직 검증하지 않았다.** 주 Editor의 응답 제한이 이어지고 있어, 별도 환경의 검증 결과를 실제 게임 팝업 검증으로 확대하지 않는다.
- 2026-10-09의 UI 메시 테스트와 획득 팝업 이미지는 이전 메시 렌더링 구현에 대한 기록이다. 새 카메라 렌더링 방식의 검증 근거로 사용하지 않는다.

## 검증 (2026-10-09)

- Unity 6000.4.2f1 스크립트 컴파일 성공. 두 전용 셰이더의 컴파일 메시지 없음.
- 적용 대상 프리팹 3종의 Missing Script 0개. 맵의 이동 오브젝트 5개와 공통 PlayerLolo 프리팹 연결 확인.
- MovementDustVfxTests 4개 통과: 이동 없는 요청, 실제 이동 시 두 방출기 시작, 해제, 잔여 입자 및 재사용/정리 동작.
- ItemAcquiredPopupVfxTests 3개 통과: UI 메시 좌표/UV/색상, 메시 교체, 정리 및 raycast 설정.
- 실제 아이템 획득 이벤트 경로로 팝업 중앙 효과와 아이콘 뒤 글로우를 Play Mode 화면에서 확인. 시간 정지 상태의 UI 메시도 확인.
- 이동 연기 화면은 저장되지 않는 Preview Scene에서 실제 프리팹을 0.5초 시뮬레이션해 확인. 큰 박스에 가려지는 문제를 발견해 오브젝트별 발생 범위를 넓혔다.
- Play Mode 종료 및 검증 중 제한했던 자동 에셋 갱신 복원 완료. Player 빌드는 실행하지 않았다.

검증 이미지: [이동 연기](../../Artifacts/VFX/MovementDust.png), [획득 팝업](../../Artifacts/VFX/PopupBurst.png).

기존 RoundStool의 동적 Rigidbody와 비볼록 MeshCollider 조합에서 Unity 물리 오류가 발생한다. 의자 이동을 플레이 검증할 때 이 별도 충돌 문제를 확인해야 한다.
