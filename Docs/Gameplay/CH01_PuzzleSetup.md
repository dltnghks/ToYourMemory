# Chapter 1 맵 퍼즐 설정

대상: `Assets/04.Prefabs/Chapter01/CH01_Map.prefab`의 `Gameplay`.

## 밤 분위기와 오브젝트 가독성 — 2026-11-15

`Chap_01`은 SkyNight와 기존 창가 달빛을 유지한다. Flat 환경광을 RGB `(0.38, 0.35, 0.32)`로 조정하고, 기존 `Lighting/Main_Light_01`의 강도를 0.18, `Main_Light_02`를 0.14·색상 `(0.64, 0.76, 1)`, `Desk_Light (1)`을 0.23으로 설정한다. 광원 추가나 범위·그림자·위치 변경 없이 어두운 가구 면의 반사광을 보강한다. `CH1MapVisuals`의 같은 세 광원도 일치시킨다.

실제 씬의 `Assets/00.Scenes/Chap_01/Global Volume Profile.asset`에서 Vignette Intensity는 0.23, Bloom Threshold는 0.8·Intensity는 0.35, Contrast는 5다. Color Filter는 `(0.7850908, 0.7502314, 0.9245283)`로 완화하고, Shadows Midtones Highlights의 Midtones는 `(1, 1, 1, 0.2)`, Shadows Start/End는 0/0.12, Highlights Start/End는 0.6/1로 둔다. Shadows와 Highlights의 색상 보정은 덮어쓰지 않는다. 기존 Exposure·Saturation·Tonemapping, 카메라 구도와 재질·셰이더는 유지한다. 이전 커튼 작업 당시 유지했던 실내 광원·빛 번짐 값은 이 절의 현재 값을 따른다.

## 첫 커튼 발견 유도

- `CH01_Player`의 `ThirdPersonCameraController`에서 시작 Pitch는 4도, Yaw Offset은 플레이어 방향에서 25도로 설정한다. `ThirdPersonCameraTarget`의 로컬 Y는 1.8이며, 플레이어의 시작 방향은 유지한다.
- `Chap_01` 씬의 커튼 루트 X는 2.936, 연출 `FocusTarget`의 로컬 X는 0으로 둔다. 초점이 오른쪽 벽 콜라이더 안으로 들어가면 카메라 충돌 보정으로 촬영 거리가 0이 되므로 방 안쪽에 배치한다.
- `CH01_Curtain/Visual/Moonlight`에 푸른 은색 광원을 배치했다. 밝은 선이나 발광 평면을 사용하지 않고 실제 조명과 부드러운 그림자로 커튼 주변에 빛이 새도록 표현한다.
- 닫힌 커튼과 열린 커튼을 약 7.9cm 방 안쪽으로 옮겨 창틀과의 공간을 확보하고, 양면 그림자를 켰다. 광원의 Shadow Near Plane은 0.032로 두어 가까운 천의 그림자가 잘리지 않게 한다.
- 광원은 커튼을 연 뒤에도 유지된다. 기존 `PuzzleWorldState`가 천의 닫힘·열림 상태를 바꾸므로 완료 상태 복원과 초기화에도 같은 조명이 적용된다.
- 창가의 `Lighting/View_Light`는 같은 달빛 색상 `#99C2FF`, Intensity 3, Range 6으로 맞췄다. 중복되던 `Lighting/Spot Light`는 끄고, 나머지 방·책상·바닥 조명과 커튼 뒤의 `Moonlight` 설정은 유지한다.
- `Props/Room_01_0528`의 기존 `CH01_BG_WindowFrame_01`, `CH01_PROP_window` 렌더러는 표시와 충돌을 유지하되 Cast Shadows를 끈다. 교체한 커튼 모델과 별개로 기존 창틀의 십자 그림자가 남는 중복을 제거하며, 닫힌·열린 커튼 모델은 계속 양면 그림자를 만든다.
- 커튼 완료 전 `PuzzlePresentationGate`가 잠긴 동안에는 해당 해제 퍼즐의 윤곽선을 플레이어 거리와 무관하게 표시한다. Playing 상태·활성 콜라이더·대상 레이어·상호작용 가능 상태 및 Nearby Highlights 설정은 계속 요구하며, 대화·팝업 중에는 숨긴다. 실제 클릭 거리는 기존 MouseInteractionSettings의 1m로 유지한다. 커튼 완료 후에는 다른 물체에 기존 거리 규칙을 적용한다.
- 윤곽선 두께는 사용자 요청에 따라 커튼을 포함해 기존 PC/Mobile Renderer의 3px을 유지한다. 개별 폭 설정이나 공통 렌더 경로 변경은 적용하지 않는다. 기존 재질·빛 번짐·시작 카메라 각도도 유지한다.
- `CurtainOpeningGuideTests`는 초기 구도, 광원 위치·색상·그림자, 커튼 상태 복원·초기화와 클릭 Raycast 보존을 검사한다.

## 커튼 팝업 드래그

`CurtainPuzzlePopup`은 누른 위치와 현재 포인터를 누를 때의 이벤트 카메라로 PuzzleArea 로컬 좌표에 변환한다. 실제 첫/마지막 커튼 이미지의 표시 폭 차이로 이동 거리를 계산하므로 화면 해상도나 Canvas 배율에 따라 감도가 달라지지 않는다. 현재 원본 크기에서는 전체 이동 거리가 629 UI 단위다. Inspector의 기존 `dragPixelsToComplete`는 이미지에서 이동 거리를 얻을 수 없을 때의 대체 값으로 유지한다.

원래 닫힌 폭을 캐시하고 Image의 가로 폭을 연속 보간한다. 기존 프리팹의 오른쪽 앵커·Pivot과 높이는 유지하며, 기존 6장 중 현재 경계에 가까운 이미지를 표시한다. 이미지 사이에는 가로 비율 변화가 있고, 원본의 투명 여백 때문에 불투명한 천 끝과 Rect 경계에는 수 px 차이가 있을 수 있다. 마지막 이미지는 기존 95% 완료 판정 후 완전히 열릴 때 표시한다.

놓았다 다시 잡으면 그 위치에서 이어지고 반대 방향으로 끌면 닫힌 위치까지 돌아간다. 미완료 상태에서 닫고 재초기화하면 처음으로, Solved 상태로 다시 열면 완전히 열린 상태로 복원한다. 먼지털이를 집은 뒤 완료·자동 닫힘이 발생하는 기존 규칙은 유지한다. 안내 문구·새 아트·아웃라인 설정은 추가하거나 변경하지 않는다. 검증 기록은 `Docs/Testing/CH1.md`의 2026-11-10 커튼 드래그 항목을 참고한다.

## 키재기판 먼지 청소

먼지털이를 선택하고 마우스 왼쪽 버튼을 누른 채 먼지 위에서 좌우로 움직이면 해당 먼지 이미지 전체가 점점 투명해진다. `HeightChartDustTarget.horizontalDistanceToClean`은 완전히 지우는 데 필요한 가로 이동 거리이며 기본값은 240 UI 단위다. 오른쪽·왼쪽 이동 거리를 모두 누적하고 Canvas 배율을 보정한다. 클릭이나 수직 이동만으로는 지워지지 않는다.

한 번 누른 채 다른 먼지로 옮겨 계속 청소할 수 있다. 먼지 밖으로 나가거나 다른 먼지로 옮기는 이동 거리는 청소량에 포함하지 않는다. 도구 선택 취소·변경, 버튼 해제, 창 닫기와 포커스 상실은 현재 드래그를 종료한다. 실제 청소량이 변할 때 기존 `DustClean` 사운드를 반복 재생하고, 0.12초 이상 움직임이 없거나 드래그가 끝나면 정지한다.

6개 먼지의 기존 완료 ID와 퍼즐 완료·보상 흐름은 유지한다. 완전히 제거한 먼지만 저장되며, 일부만 닦은 먼지는 팝업 재초기화 시 원래 투명도로 복원한다. 기존 프리팹에서는 먼지털이를 소모하지 않는다.

## 퍼즐 연결

### 거울 닦기 완료 연출과 3D 자동 전환

두 얼룩을 모두 닦으면 기존 완료·마일스톤을 저장하고 손수건 선택을 해제한다. 배경 그림에 남은 선·점 표식만 `MirrorCompletionHighlight`와 `MirrorCompletionShimmer` 머티리얼로 강조한다. 원본 배경과 같은 Sprite/Rect를 사용하는 별도 비입력 Image에서 2D 배치와 같은 변환을 적용해 무지개 그라데이션과 흰 반짝임을 재생한다. 원본 PNG와 공유 머티리얼은 실행 중 바꾸지 않는다.

`Attic_MirrorCleaning.AutoClosePopupDelay`는 현재 2초이며 강조 시간과 자동 닫힘 대기를 함께 정한다. 실제 `CH01_Mirror` 시퀀스는 autoOpenNextPuzzle=true다. 시퀀스는 자동 닫힘을 앞당기지 않고 닫기 완료 뒤 3D 회전 퍼즐을 연다. 3D 팝업의 CleaningTransitionOverlay가 같은 구도의 2D 배경을 0.65초 동안 서서히 걷어내며, 이때 회전 입력을 잠깐 막고 이후 활성화한다. 닫기·비활성화·초기화는 강조와 전환을 정리하며 완료 저장을 복원하면 기존 시퀀스처럼 회전 단계부터 시작한다.

자동 다음 퍼즐을 열기 전에는 같은 PuzzleCameraPresentation의 임시 카메라 잠금을 인계한다. 기존 카메라 복귀 블렌드는 계속 진행하고 다음 팝업은 추가 대기 없이 열어, 회전 퍼즐이 카메라 복귀용 Cutscene을 이전 상태로 기억하지 않게 한다. 거울을 닫으면 Playing으로 돌아오며 일반 단독 퍼즐의 복귀 잠금·다른 카메라 소유자·외부 일시정지는 유지한다.

전환용 UIPresentation 프리셋 두 개는 거울 전용 사본이며 다른 퍼즐의 공용 프리셋은 유지한다. 구형 CH1Map 테스트 맵은 변경하지 않고 실제 Chap_01의 CH01_Map 안에 있는 중첩 CH01_Mirror 프리팹에 적용한다.

2D→3D 초기 구도는 1050×730 배경과 MirrorArtworkQuad(6×4.172)를 기준으로 맞춘다. MirrorArtworkProjection.AlignCamera가 회전 전 프레임 중심에 카메라를 정렬하고 직교 크기·화면 비율을 프레임에서 계산한다. 현재 프리팹 카메라는 (0,1.25,-6.51), Orthographic Size=2.086이며 MirrorArtworkBackground의 Scale은 1이다. 시작 각도는 0으로 고정하고 실제 드래그 회전은 유지한다. 선·점은 기존 얼룩 텍스처와 머티리얼을 유지하고, StainOverlay 아래 Line·Dot 오브젝트의 MirrorLineMark·MirrorDotMark 메시에서 각각 표시한다. StainOverlay는 MirrorPivot의 자식으로 함께 회전하며 원본 OctagonalSurface 메시를 수정하지 않는다.

StainOverlay의 로컬 Z는 -0.165이며 거울 표면(-0.160)보다 0.005 앞, 프레임(-0.170)보다 뒤에 둔다. 기존 0.001 간격은 원점에서 10km 떨어진 스테이지의 float 정밀도 때문에 회전 시 깊이 충돌이 발생했다. 표식의 X/Y·크기·2D 연동·회전 범위와 스테이지 위치, 공유 얼룩 재질·셰이더는 유지한다.

`ToYourMemory/Puzzle/Mirror Layout Editor`에서는 3D 선·점의 위치·회전·크기만 조절한다. 2D 미리보기는 3D 배치의 회전 전 초기 모습을 자동으로 따라간다. 독립 2D 조절값과 프레임 정렬을 바꾸는 카메라 위치·화면 FOV·시작 각도 입력은 제거했다. 배치 저장은 팝업·반사 환경 프리팹과 계산된 MirrorMarkingLayout2D 캐시를 함께 백업한다. 외부 저장과 편집 중 값이 충돌하면 다시 불러오기 전까지 저장을 막는다.

2D 배경·완료 강조·3D 진입 오버레이는 MirrorPuzzlePopup 원본의 3D 배치에서 MirrorArtworkProjection으로 계산한 픽셀 매핑을 사용한다. 부모 StainOverlay의 배치·크기와 자식 Line·Dot의 위치·회전·크기, 뒤집힘에 따른 컬링·비활성 상태까지 반영한다. 2D 캐시는 독립 편집 대상이 아니며 프리팹 Inspector에서 3D 배치를 바꿔도 런타임에 원본에서 다시 계산한다. MirrorMarkingBackground 셰이더가 원래 무늬 자리의 유리색을 복원하고 색 차이를 새 위치에 합성하므로 원본 PNG를 수정하지 않는다. IMaterialModifier는 렌더링용 머티리얼만 복제하며 프리팹 Image의 영구 머티리얼 참조는 유지한다. 3D의 두 대각 반사광은 MirrorIllustratedSurface의 Sheen Strength=0으로 제거했다. 2D 원본 그림의 반사광은 유지한다. 전환 중과 종료 시 3D 화면을 갱신해 새 무늬가 첫 회전 전부터 표시되도록 한다.

거울 속 방은 CH01_Map의 현재 렌더러·재질·조명을 CH1MapVisuals에 복사해 만든다. `ToYourMemory/Setup/Mirror/Sync Visuals From CH01 Map`은 벽을 포함한 현재 툰 재질과 Light·URP 추가 조명 데이터를 반영하며, 기존 환경 프리팹의 숨김·숫자 힌트 Transform 오버라이드와 팝업 카메라 구도를 유지한다. 이전 흰 ReflectionFillLight는 비활성화한다. 원본 CH1 맵·씬은 수정하지 않으며 게임플레이 컴포넌트·충돌체는 복제에서 제외한다.

MirrorReflectionCamera.MatchAtmosphere는 실제 메인 카메라의 HDR·후처리 사용 여부·Volume Layer Mask를 따르고 Volume Trigger를 원래 챕터 카메라 위치에서 평가한다. 떨어진 위치에 있는 거울방에서도 같은 챕터 Volume의 색보정·톤매핑을 받도록 한다. 후처리는 반사 카메라에만 적용하며 2D 배경·프레임을 그리는 StageCamera는 기존처럼 후처리를 끈다. 배치 에디터 미리보기도 같은 설정을 사용한다.

### 문고리 설치·고정·재방문

문고리는 설치 후에도 팝업 프리팹의 초기 회전(현재 Z=20°)을 유지한다. 나사 하나만 조였거나 중간에 닫았다 다시 열어도 회전을 바꾸지 않으며, 두 나사를 모두 조인 뒤 Z=0°로 바꾼다. 완료 상태 복원은 0°, 진행 초기화는 초기 회전으로 복원한다.

문 클리어 후에는 `Attic_Door.AutoClosePopupOnComplete`와 `AutoClosePopupDelay`(현재 1초)를 따른다. `SceneFlowManager`는 완료 당시 활성 퍼즐의 `IsPuzzleOpen`이 false가 될 때까지 기다린 뒤 Cutscene·화면 전환을 시작한다. 실제 PopupPuzzleRunner는 닫기 애니메이션이 끝나 Hidden 알림을 받은 뒤 이 상태를 해제한다. 자동 닫힘을 끄면 사용자가 직접 팝업을 닫은 뒤 진행하며, 이미 닫힌 상태에서는 추가 대기하지 않는다.

`ch01.door.miss` 대화 규칙은 `PuzzlePlacement` 조건으로 `attic_door`의 `doorknob → installed` 저장 진행을 확인한다. 인벤토리에 문고리가 있어도 설치하지 않고 닫으면 대화하지 않는다. 설치 후 나사 고정을 끝내지 않고 닫을 때의 기존 대화는 유지한다. Flow 편집기에서 배치 조건의 퍼즐·Piece ID·Slot ID를 편집할 수 있다.

`CH01_Door`의 PuzzleInteractable은 완료 시 비활성화하지 않는다. `completedTravelChapter=Stairs`로 설정돼 있고 현재 다락방 챕터 완료와 문 퍼즐 완료 상태가 모두 충족되면 클릭 시 기존 `SceneFlowManager.TryTravelToChapter`로 계단에 이동한다. 이 경로는 첫 진입 때의 사다리 안내나 문고리 팝업을 다시 열지 않는다. 다른 퍼즐의 이동 대상 기본값은 None이며 기존 상호작용을 유지한다.

| 오브젝트 | 퍼즐 데이터 | 월드 상태 변경 |
|---|---|---|
| Curtain | Attic_Curtains | 닫힌 커튼 → 열린 커튼, 나머지 첫 단계 퍼즐 잠금 해제 |
| MovingDrawer | Attic_DeskLock (`attic_desklock`) | 커튼 완료 후 잠금 해제. 숫자 퍼즐 완료 시 서랍을 로컬 -Z 방향으로 0.25m 열고 편지·태엽 손잡이 지급 |
| CH01_PUZZLE_PROP_towel | Attic_Repair (`attic_repair`) | 커튼 완료 후 잠금 해제. 원단 배치·수선 완료 시 수선된 정장 지급. 모델은 유지하고 보상 후 클릭 비활성화, 초기화 시 재활성화 |
| Ladder | Attic_Ladder | 보상 지급 후 부품 숨김. 문 앞에서 아이템을 설치하면 완성 사다리 표시, 꼭대기에 서 있을 때 문 퍼즐 진입 |
| MusicBox | Attic_Winder → Attic_MusicBox | 태엽 장착 → 리듬 퍼즐, 리듬 완료 후 열린 오르골 표시 |
| Mirror | Attic_Mirror | 완료 후 클릭 영역과 상호작용 비활성화, 월드 모델 유지 |
| HeightChart | Attic_HeightChart | 완료 후 클릭 영역과 상호작용 비활성화, 월드 모델 유지 |
| Polaroid | Attic_Polaroid | 완료 후 클릭 영역과 상호작용 비활성화, 월드 모델 유지 |
| TreasureChest | Attic_TreasureChest → Attic_Clutter | 잠금 해제 → 내용물 정리, 정리 완료 후 상호작용 비활성화 |
| Door | Attic_Door | 손잡이 표시, Leaf를 Y축으로 90° 회전, 충돌체도 함께 이동 |

`Box01`, `BoxStack/Box02`, `BoxStack/Box03`은 각각 `Rigidbody`, `MovableObject`, `RendererInteractionHighlight`로 설정한다. 중력과 보간을 사용하며 회전은 고정한다. 기존 Lolo 전방 상호작용을 통해 밀기·끌기가 가능하다. 물리 충돌체 31개를 유지하고 클릭용 Trigger 11개를 추가했다.

## 완료 전후 설정

`PuzzleWorldState`는 연결된 `PuzzleController`의 상태를 관찰한다. 기존 진행 상태를 복원한 뒤 `Start`에서 월드 모습을 적용하며, 상태 변경 이벤트 및 다시 활성화될 때도 갱신한다.

- `Before Completion Objects`: 미완료 상태에 표시할 자식 오브젝트.
- `After Completion Objects`: Completed 또는 Rewarded 상태에 표시할 자식 오브젝트.
- `Wait For Reward`: 완료했더라도 보상이 실제로 지급될 때까지 이전 모습을 유지한다. 사다리와 수선 오브젝트에 적용한다.
- `Disable On Completion`: 완료 후 비활성화할 상호작용 컴포넌트.
- `Transform States`: 완료 전후 위치·회전. 문짝과 `MovingDrawer`에 적용한다. 서랍의 닫힘 좌표는 `(1.097491, 0.234455, 1.273252)`, 열림 좌표는 `(1.097491, 0.234455, 1.023252)`이다.

관찰 컴포넌트가 있는 공통 부모는 계속 활성 상태로 둔다. 전환할 모델과 충돌체는 자식에 두고 배열로 연결한다. 별도 완료 모델이 없는 거울·키재기·사진·보물상자는 현재 월드 모델을 유지한다. 전용 완료 모델을 추가하면 같은 배열로 연결할 수 있다.

거울 닦기에서는 손수건을 선택하고 왼쪽 버튼을 누른 채 문지른 부분만 즉시 지운다. 거울의 빈 공간에서 누른 채 얼룩에 진입해도 닦기를 시작하며, 한 번 누른 채 여러 얼룩으로 이동할 수 있다. 입력 캡처는 `MirrorCleaningPuzzlePopup`이 유지하고 현재 마우스 아래의 얼룩에 전달하므로 첫 얼룩이 완료되어 숨겨져도 이어서 닦을 수 있다. 버튼·인벤토리·거울 영역 밖에서 시작한 입력은 닦기를 시작하지 않는다. 거울 안에서 시작한 누름을 유지한 채 영역 밖으로 나갔다 돌아오면 다시 닦을 수 있으며, 놓기·도구 변경·비활성화·포커스 이탈·닫기는 누름을 취소한다. 현재 프리팹의 비활성 `MirrorGlass`는 거울 범위를 제공하고, 실제 그림인 `CleaningRoot/Background`가 실행 중 raycast를 받는다.

`MirrorStainTarget`의 기본 브러시 반경은 24 UI 단위이며, 빠른 드래그도 같은 얼룩의 두 입력 사이를 연속으로 지운다. `MirrorWipeMask`는 원래 알파가 12보다 큰 픽셀의 알파 가중 면적 중 90%가 닦이면 해당 얼룩을 완료한다. 투명 여백은 완료 면적에 포함하지 않는다. 원본 PNG·임포터·프리팹은 유지하고 실행용 Texture2D/Sprite 복사본만 수정한다. 두 얼룩의 사각 영역이 겹치므로 원래 보이는 픽셀만 raycast를 받는다. 닦인 픽셀의 원래 입력 영역은 해당 얼룩이 완료될 때까지 유지하며, 가려진 얼룩을 동시에 지우거나 버튼·인벤토리를 통과해 닦지 않는다.

닦기는 기존 손수건 아이템의 공통 사용 애니메이션을 기다리지 않고 포인터에 즉시 반응한다. 기존 GlassClean 루프는 새 영역을 지울 때만 시작하고 제자리 반복·놓기·영역 이탈·취소·닫기 때 멈춘다. 완료한 얼룩은 기존 target ID와 `mirror.cleaned` milestone으로 저장하고, 닦다 만 얼룩은 재초기화 때 원상 복원한다. 손수건은 기존 비소모 설정을 유지한다. 두 얼룩을 닦은 뒤에는 기존 PuzzleSequenceController가 각도 퍼즐을 사용할 수 있게 하며, 자동 열기·자동 닫기 설정과 각도 조절 코드는 변경하지 않는다. 새로운 안내 문구나 부분 픽셀 저장 형식은 추가하지 않는다.

커튼의 `PuzzleCompletionUnlocks`는 프리팹 내부의 다른 첫 단계 퍼즐만 해제한다. 오르골과 보물상자의 두 번째 단계는 기존 `PuzzleSequenceController`가 해제한다. 저장된 첫 단계가 이미 완료되어 있는 경우에도 다음 단계가 복원되도록 순서 제어를 보완했다.

오르골 리듬은 잘못된 클릭과 놓친 노트를 합산해 세 번째 미스에서 곡을 중지하고 팝업 닫기를 시작한다. 실패 시 태엽 단계는 Available, 리듬 단계는 Locked로 초기화하고 월드 상호작용도 태엽으로 되돌린다. 조립 때 소모된 손잡이는 인벤토리에 1개 반환하며, 반환에는 새 아이템 획득 이벤트·획득 팝업·획득음을 발생시키지 않는다. 손잡이가 이미 있으면 추가하지 않는다. 이 재시도 상태는 저장·복원되며, 0~2회 미스에서 수동으로 닫으면 기존 태엽 조립 완료 상태를 유지한다. 구현·검증 기록은 `Docs/Testing/CH1.md`의 2026-11-09 오르골 실패 처리 항목을 참고한다.

`CH01_PUZZLE_PROP_towel`은 크기 1의 상호작용 부모 아래 `Visual/CH01_PUZZLE_PROP_towel`로 기존 메시를 보존한다. 메시의 월드 위치·회전·크기 0.7은 유지한다. 수선 도구는 기존 `Attic_MusicBox` 보상인 `attic_repair_tool`이며, 팝업의 절단 작업에서 선택해 사용한다. 수선 완료 보상 `attic_repaired_suit`에는 각 옷의 원단 선택 정보도 저장된다. 정답 여부와 실패 후 재수선은 기존 `RepairPuzzleDefinition` 및 대사 흐름이 담당한다.

수선 도구를 선택하면 기존 반짇고리 프리뷰와 속 빈 원을 표시한다. 마우스 아래의 최상위 UI가 바느질 가능한 옷이면 원 중앙에 점을 추가한다(Figma `3702:181`, `3702:184`, `3701:40`; 중앙점 지름은 외곽 원의 27/43). 다른 부위의 절단 진행과 별개로 판정하며, 실제 절단 드래그 중에는 속 빈 원을 유지한다. 바느질 사용 애니메이션 중에는 해당 사용 대상을 기준으로 점을 유지하고, 영역 이탈·선택 취소·팝업 닫기 때 기존 커서 가시성 처리를 따른다. 공통 `PuzzleItemUseController`가 최상위 UI raycast와 포인터 그래픽을 관리하고 수선 팝업의 `IPuzzleItemUsePointerProvider`가 바느질 가능 여부를 판정한다. 별도 provider가 없는 퍼즐은 기존 속 빈 원을 표시한다.

절단은 보드 안의 빈 곳이나 라인 밖에서 왼쪽 버튼을 누른 채 라인에 진입해도 시작한다. `RepairPuzzlePopup`이 uGUI의 Pointer Down/Drag/Up을 한 제스처로 소유하고, `RepairCutTarget`은 같은 경로로 입력을 위임한다. 보드 영역은 `boardRect`의 화면상 범위이며, 옷감은 실제 프리팹에서 배경 Panel의 형제이므로 같은 팝업 소속인지 별도로 검사한다. 다른 UI·인벤토리·배치 중 원단에서 시작한 입력은 절단을 시작하지 않는다. 시작 허용 거리는 `segmentTolerance × startToleranceMultiplier`(기본 1.6)이며, 실제 `segmentTolerance` 안에 들어오기 전에는 진행·경로 표시·절단음 없이 대기한다. 대기 중 놓기는 실패로 처리하지 않고, 실제 경로 진입 후에는 기존 이탈·미완성 종료 판정을 유지한다. 실패 후에는 버튼을 떼고 새로 눌러야 다시 시작하며, 도구 변경·팝업 닫기·비활성화·초점 상실·재초기화는 입력을 취소한다.

현재 수선 프리팹의 세 부위는 기존 진행 허용 거리 `segmentTolerance=0.05`를 유지하고 시작 배율 `1.6`을 사용한다. 시작 허용 거리는 정규화 좌표 기준 `0.08`이며, 화면 픽셀이 아니라 각 타깃 RectTransform에 대한 비율이다.

## 사다리 설치와 문 진입

기존 사다리 아이템 설치·저장 규칙은 유지한다. `ch01.door.access`의 설치 검사 다음에 Repeatable `ch01.door.climb_ladder` 규칙으로 현재 사다리 꼭대기에 서 있는지 검사한다. `ChapterOneDialogueFlow`의 `ladderTopCondition`과 `ladderPlacement`는 `Chap_01` 씬에서 연결한다.

`ChapterOneLadderPlacement`는 플레이어의 CharacterController 접지와 실제 사다리 충돌체의 최상단 지지를 함께 확인한다. 바닥·아래 발판·공중·같은 높이의 다른 물체에서는 진입을 막으며, 내려온 뒤에도 다시 검사한다. 올라갔다는 순간 상태는 저장하지 않아 저장 복원 후에도 현재 위치로 판단한다. 새 안내 문구나 튜토리얼은 추가하지 않는다. 검증 조건과 제한은 `Docs/Testing/CH1.md`의 2026-11-09 사다리 진입 조건 항목을 참고한다.

## 문고리 원형 아웃라인

`CH01_Door`의 `CH01_PROP_Door_H` Cube는 기존 `DOOR_H` 재질과 사용자 조정 위치·크기를 유지한다. 자식 `CH01_PROP_Door_H (1)` Sphere는 지름 약 0.09m, 두께 0.002m로 납작하게 만들고 문 전면보다 0.002m 앞에서 구멍 중심에 맞춘다. 이 자식의 MeshRenderer만 `RendererInteractionHighlight.Target Renderers`에 지정한다.

자식에는 `Assets/10.Settings/InteractionHighlight/InteractionHighlightProxy.mat`를 사용한다. 전용 Shader `ToYourMemory/Interaction/Invisible Highlight Proxy`는 `ColorMask 0`, `ZWrite Off`이며 그림자·깊이 전용 패스를 포함하지 않는다. 일반 화면에는 보이지 않고 기존 아웃라인 패스가 마스크 재질로 메시를 다시 그릴 때만 원형 윤곽에 사용된다. MeshRenderer는 활성화 상태를 유지해야 한다. 아웃라인 색·강도는 기존 `RendererInteractionHighlight`에서 조정한다.

## 체크리스트 최초 표시

자동 힌트가 켜져 있고 완료·표시 이력이 없는 체크리스트는 첫 조작 가능 시점에 자동으로 펼쳐진다. 커튼 완료 전에도 체크리스트 탭과 인게임 메뉴를 사용할 수 있다. 메뉴 아이콘은 기존처럼 접힌 상태로 표시되며, 클릭하면 메뉴 버튼이 펼쳐진다. 인벤토리 R 단축키도 커튼 완료를 요구하지 않는다. 대사·컷신·전환 중 표시와 입력 제한은 유지한다. 최초 열림은 수동으로 연 상태와 같은 소유권을 사용하므로 완료 체크 후에도 1.5초 자동 닫기가 적용되지 않는다. 대사·퍼즐·팝업으로 잠시 숨겨졌다면 복귀 시 다시 펼쳐지고, 사용자가 탭을 눌러 닫으면 그 최초 표시 요청은 끝난다. 이후 일반 완료 알림은 기존 자동 열기·잠시 유지·닫기 정책을 사용한다.

자동 힌트 OFF, 저장 불러오기 및 기존 완료·표시 이력이 있으면 최초 열림을 생략한다. 자동 힌트를 다시 켜거나 다른 챕터를 다녀와도 같은 최초 열림을 반복하지 않는다. `ChapterLoadRequestedEvent`의 NewGame 진입 모드는 새 게임 재시작 시 첫 표시를 다시 허용하며, 기존 3인자 생성자의 기본 Travel 동작은 유지한다. 별도 저장 플래그나 저장 형식 변경은 없다. 두 번째 페이지의 정리 목표 문구는 기존 entryId와 완료 조건을 유지하면서 `마일로의 물건 정리해주기`로 변경했다.

## 세바스찬과 챕터 대사 연결

`Assets/00.Scenes/Chap_01.unity`의 `Player/NPC/Sebastian`에 세바스찬 상호작용을 설정했다. 크기 1의 부모에 `ChapterOneSebastianInteractable`, `RendererInteractionHighlight`, `DialogueAnchor`를 둔다. `Visual`에는 기존 평상복·정장 모델을 월드 위치·회전·크기를 보존하여 배치하고, `Interaction/SebastianClick`에는 두 모델을 감싸는 클릭용 Box Trigger를 둔다. `DialoguePoint`는 캐릭터 위의 대사 기준점이며 `CH01_Sebastian` 앵커에 연결한다.

씬 루트의 `ChapterOneGameplay`는 기존 `Chapter1FlowDefinition`을 사용하는 `FlowSystem`, `ChapterOneDialogueFlow`, `ChapterOneTutorialPresenter`, `DialogueItemRewardReceiver`를 포함한다. 이동·상호작용·인벤토리 튜토리얼 이벤트도 기존 정의에 연결한다. `ChapterOneDialogueFlow`의 `Sebastian` 참조는 NPC 부모를 직접 지정하며, 참조가 없는 기존 씬은 이름 검색을 유지한다.

- 커튼 완료 전에는 세바스찬을 숨긴다. 완료 후 등장하고 클릭하면 소개 대사가 시작된다.
- 소개 대사 → 상호작용 튜토리얼 확인 → 안내 대사 순서로 진행하고 손수건을 지급한다.
- 안내 대사(`ch01.room.guide_after`)를 끝낸 뒤 수선한 옷이 없으면 다시 클릭할 때마다 도움 대사(`ch01.room.hint`)를 재생한다. `ch01.sebastian.help`는 기존 대화 완료 이력을 조건으로 사용하는 Repeatable 규칙이다. 옷을 보유하면 기존 검수가 우선하며, 도움 대화는 튜토리얼·손수건 보상을 반복하지 않는다.
- 잘못 수선한 정장을 전달하면 실패 대사를 재생하고 정장을 제거한다. 수선 퍼즐의 원단·절단 진행을 초기화하고 타월 클릭을 다시 활성화한다.
- 올바른 정장을 전달하면 성공 대사의 기존 이벤트로 문고리를 한 번 지급하고 세바스찬의 추가 상호작용을 막는다.
- 저장된 커튼 완료 상태 및 문고리 보유 여부는 기존 시작 시 복원 로직을 사용한다.

## 검증과 현재 범위

2026-10-04 기준 Unity 6000.4.2f1에서 테스트 8개 통과. Play Mode 검사에서 퍼즐 10개의 기존 팝업 실행, 완료 이벤트에 따른 월드 전환, 새 맵 인스턴스의 진행 상태 복원을 확인했다. Box 3개는 기존 밀기 API를 호출했을 때 각각 약 0.33m 이동했다. 이 검사는 팝업의 모든 사용자 입력을 대신 수행하는 챕터 전체 플레이 검증은 아니다.

`MovingDrawer` 연결 후 퍼즐 컨트롤러는 총 11개다. 추가 Play Mode 검사 15개를 통과했다. 서랍 앞에서 Raycast가 클릭 Trigger를 먼저 감지하며, 커튼 완료 후 `PuzzleInteractable`을 통해 `DeskLockPuzzlePopup`이 열린다. 실제 숫자 버튼의 클릭 이벤트로 정답을 입력해 완료 및 편지·태엽 손잡이 각 1개 지급을 확인했다. 책상 본체 위치는 유지되고 서랍만 0.25m 열린다. 완료 후 클릭이 비활성화되며, 중복 완료 및 새 맵 인스턴스의 진행 상태 복원 시 보상이 다시 지급되지 않는다.

타월 수선 연결 후 퍼즐 컨트롤러는 총 12개다. 추가 Play Mode 검사 19개를 통과했다. 클릭 Raycast 및 커튼 잠금 해제, 수선 팝업 실행, 원단 세 종류의 드래그·배치 입력, 오르골 보상으로 수선 도구 획득, 작업 중 닫았다 다시 열 때 배치 복원을 확인했다. 세 옷의 절단 경로를 Pointer Down/Drag/Up 핸들러로 완료해 정장 1개 지급 및 원단 정보 저장·기존 정의의 정답 판정을 검증했다. 팝업 자동 닫힘, 중복 보상 방지, 새 맵의 완료 상태 복원, 초기화 후 클릭 재활성화도 확인했다. NPC에게 정장을 전달하는 챕터 전체 플레이 검증은 포함하지 않는다.

태엽 손잡이 획득 경로는 `MovingDrawer`의 기존 `Attic_DeskLock` 보상으로 연결했다. 수선 퍼즐은 타월에 연결했으며, 수선 도구는 오르골 보상으로 획득한다. 문고리는 세바스찬의 수선 성공 대사에서 지급된다. `Attic_Polaroid`가 참조하는 기존 프리팹의 실제 컴포넌트는 `SimplePuzzlePopup`이다.

2026-10-05 세바스찬 연결 후 실제 Chapter 1 Play Mode 검사 36개를 통과했다. 기존 대사 UI로 도입부와 세바스찬 소개·실패·성공 대사를 진행했고, 실제 튜토리얼 버튼의 Pointer Down 및 길게 누르기 동작으로 이동·상호작용 튜토리얼을 닫았다. 커튼 완료 후 등장, 클릭 Raycast, 손수건 보상, 수선 실패 시 진행 초기화와 타월 재활성화, 재수선 후 문고리 지급 및 중복 지급 방지를 확인했다. 이 검사는 커튼·수선 완료 API와 원단 데이터를 사용해 NPC 연결을 검증하며, 새 맵의 모든 퍼즐 입력을 수행하는 챕터 전체 플레이 검증은 아니다. 현재 기본 UI 카탈로그로 대사와 튜토리얼이 정상 생성된다.

Edit Mode에서 `ChapterOneSebastianBindingTests` 3개와 기존 `ChapterOneProgressionTests` 15개가 모두 통과했다. 직접 참조·기존 이름 검색·클릭 Trigger 보존을 확인하고, 기존 챕터 테스트로 수선 실패 및 재시도, 대사 보상, 문 조건, 앨범과 챕터 완료 흐름의 회귀를 확인했다. 기존 진행 테스트는 `CH1Map.prefab`에서 추출한 컨트롤러와 테스트 입력을 사용하는 격리된 구성이다. 새 `CH01_Map.prefab`의 세바스찬 연결은 위의 실제 씬 검사로 별도 확인했다.
