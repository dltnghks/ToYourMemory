# 공통 UI 프리팹 참조 관리

공통 UI는 경로 문자열 대신 `UIPrefabCatalog`에 연결된 프리팹 참조로 생성합니다.
프리팹의 폴더 위치는 바꿀 필요가 없습니다.

## 설정

- 기본 카탈로그: `Assets/08.ScriptableObjects/UI/UIPrefabCatalog.asset`
- Inspector의 **Prefabs** 목록에 공통 UI 프리팹 에셋을 연결합니다.
- 해당 프리팹의 루트에는 요청할 컴포넌트가 있어야 합니다.
- 같은 컴포넌트 타입으로 조회할 수 있는 프리팹은 하나만 등록합니다.
- 기본 카탈로그는 **Player Settings > Preloaded Assets**에 등록되어 있습니다.
  이 등록으로 빌드에 포함되고, 자동 생성된 UIManager에서도 경로 없이 찾을 수 있습니다.
- UIManager의 **Prefab Catalog**를 직접 지정할 수도 있습니다.
  에디터에서는 Preloaded Assets에 등록된 카탈로그를 직접 가져옵니다.
  빌드에서는 Unity가 사전 로드한 카탈로그를 찾습니다.
  자동 연결에는 에디터의 등록 카탈로그 또는 빌드의 로드된 카탈로그가 정확히 하나여야 합니다.

현재 카탈로그에는 인벤토리, 앨범, 진행도, 설정, 종료 확인, 아이템 획득 팝업과
인게임 메뉴, 로딩 오버레이, Presenter Host, 상호작용 메시지, 말풍선/고정 대화 UI가 연결되어 있습니다.

## 사용

```csharp
InventoryPopup popup = GameServices.UI.OpenPopup<InventoryPopup>();
popup.SetInventory(GameServices.Inventory);

UISettingPopup settings = GameServices.UI.OpenPopup<UISettingPopup>();

// 인스턴스를 확보하되 표시하지 않을 때
ItemAcquiredPopup acquired = GameServices.UI.GetPopup<ItemAcquiredPopup>();

// 팝업 스택을 사용하지 않는 오버레이를 생성할 때
InteractionMessageView message = GameServices.UI.CreateOverlay<InteractionMessageView>();
```

`OpenPopup<T>()`와 `GetPopup<T>()`는 기존 프리팹 기준 캐시를 사용합니다.
같은 프리팹이면 서로 다른 기능에서 요청해도 하나의 팝업 인스턴스를 재사용합니다.
`CreateOverlay<T>()`는 요청마다 새 인스턴스를 생성하므로 호출자가 자신의 인스턴스를 보관합니다.

## 개별 UI

- 퍼즐/튜토리얼처럼 콘텐츠에 직접 연결된 프리팹은 기존 참조를 유지합니다.
- 개별 프리팹을 사용할 때는 `OpenPopup(prefab)`와 `GetPopup(prefab)`를 사용합니다.
- 씬에 배치된 UI와 프리팹 내부 버튼/텍스트는 해당 컴포넌트에서 참조합니다.
- 버튼, 이미지, 하위 슬롯, 생성된 인스턴스를 전역 카탈로그에 등록하지 않습니다.
- Presenter Host 내부의 Presenter 프리팹 참조와 팝업 내부의 하위 프리팹 참조는 기존 연결을 사용합니다.

인벤토리 아이템 슬롯은 호버 시 크기·이미지·색·형제 순서를 바꾸지 않고 `UIButtonSound`의 UiSelect만 재생합니다. `InventoryPopup`의 28개 슬롯과 추가 슬롯 생성용 템플릿에 전용 `InventorySlot` 모션 프리셋(Hover Scale=1)을 연결했습니다. 공용 ButtonDefault와 닫기·사용하기 버튼은 유지하며, 클릭의 누름·선택 테두리·아이템 사용 동작도 유지합니다.

진행도 맵은 `travelConfirmationPrefab`으로 `ChapterTravelConfirmationPopup`을 직접 참조합니다. 완료 여부와 관계없이 해금되어 이동 가능한 챕터의 카드/인덱스를 누르면 이동할 챕터 이름과 취소·이동하기 버튼을 표시합니다. 확인 버튼만 기존 `SceneFlowManager.TryTravelToChapter`를 호출하며, 확인 시점에도 현재 챕터·해금·전환·씬 등록 조건을 다시 검사합니다. 취소·닫기·Escape는 지도를 유지하고, 지도가 숨겨지면 대기 중인 확인 요청도 취소합니다. 확인창이 열린 동안 지도 입력을 차단하며 같은 Escape가 지도까지 닫히지 않도록 입력 프레임을 구분합니다. 기존 종료 확인창의 그림·레이아웃을 재사용한 별도 프리팹이며 종료 처리 컴포넌트는 포함하지 않습니다.

이동 질문은 `[다락방]으로 이동하시겠습니까?`처럼 선택한 챕터 이름을 대괄호로 묶어 제목 한 문장으로 표시합니다. 이름 끝의 받침에 따라 `으로/로`를 선택합니다. 기존 별도 목적지 설명과 종료용 고정 강조 이미지는 숨겨 두며, 질문의 글자 크기와 500 UI 단위 폭은 유지합니다.

맵 호버는 카드 이미지와 이름표 중 어느 곳에 올려도 이름표만 1.05배로 확대합니다. 각 `MapSlot`의 `UIButtonMotion.motionTarget`은 이름표를 가리키며 카드·이미지 배율은 유지합니다. 현재 위치와 잠긴 챕터도 호버·클릭할 수 있습니다. 현재 위치 클릭은 이동하지 않고, 잠긴 챕터 클릭은 `MapPanel/LockedMapMessage`의 로컬 말풍선에 화자 `로로`, 본문 `아직 이곳엔 갈 수 없어...`를 표시합니다. 기존 `GUI_UI_SpeechBubble_01`과 OkDanDan 폰트를 재사용하며 지도 오른쪽 위에 배치합니다. 전역 대화를 시작하지 않고 입력을 가로채지 않으며, unscaled 시간 3초 후 숨기고 반복 클릭하면 표시 시간을 갱신합니다. 지도 닫기·재열기·비활성화·해금 챕터 클릭 시에도 숨깁니다. 씬 전환 중에는 카드·이름표 입력과 호버를 막습니다.

현재 위치는 별도 마커 대신 카드 이미지를 교체해 표시합니다. `ProgressMapPopup.Destination.currentImage`가 있고 `SceneFlowManager.CurrentChapterId`와 일치하면 현재용 이미지를 사용하고, 다른 챕터는 기존 해금/잠금 이미지를 사용합니다. 제공된 [Drive 폴더](https://drive.google.com/drive/folders/1lOlzjCRQgGR7SrfAsuKAFwhxI-rGUVhC)의 다락방·계단 로로 이미지는 `Assets/06.UI/MainUI/Map/Current/`에 연결했습니다. 기존 다락방 AfterClear 이미지는 로로 없는 원본으로 교체해 다른 챕터에 있을 때 캐릭터가 남지 않게 했습니다. 현재 전용 이미지가 제공되지 않은 03~05는 기존 해금 이미지를 사용하며 추후 currentImage만 연결하면 됩니다.

## 새 공통 UI 추가

1. 프리팹의 루트 컴포넌트를 준비합니다. 팝업은 UIPopupBase를 상속합니다.
2. 기본 카탈로그의 Prefabs 목록에 프리팹 에셋을 추가합니다.
3. 기능 코드에서 `GameServices.UI.OpenPopup<MyPopup>()`으로 요청합니다.
4. 같은 타입의 다른 프리팹이 필요하면 개별 참조 API를 사용합니다.

UI 경로 문자열을 받던 `UIManager.OpenPopup<T>(string)` API는 제거되었습니다.
일반 에셋 로딩을 위한 ResourceManager의 경로 기반 API는 유지합니다.

## 타이틀 저장 불러오기

타이틀의 Load는 유효한 저장이 없거나 저장 서비스가 작업 중이면 비활성화한다. 이때 TMP 글자를 회색으로 표시하고 선택 아이콘을 숨기며, 위·아래 탐색은 시작 버튼과 앨범 버튼을 바로 연결해 Load를 건너뛴다. 유효한 저장이 준비되면 원래 탐색 링크와 글자색을 복원한다. 이미 비활성 Load가 선택돼 있으면 시작 버튼으로 복구하며, 팝업의 현재 선택은 유지한다. 실제 Load 호출도 버튼 상태·저장 존재·작업 중 여부를 다시 확인한다.

## 설정 옵션 즉시 미리보기

설정 팝업의 활성 옵션 13개는 조작 즉시 게임에 반영한다. 아웃라인 효과, 할 일 목록(기존 자동 힌트), 대사 속도·글자 크기, 마우스 감도·줌 속도, 화면 모드·그래픽 품질·밝기·FPS 제한과 세 음량 옵션이 대상이다. 비활성 상태인 언어·자막·음향 효과 시각화·번쩍임 억제는 기존 상태를 유지한다.

GamePage의 활성 행은 위에서부터 아웃라인 효과 On/Off, 할 일 목록 On/Off, 대사 속도 순서다. 두 토글은 기존 `SettingToggleElement` 프리팹을 사용하고 VerticalLayoutGroup으로 같은 간격을 유지한다. 할 일 목록은 기존 `AutoHint` ID와 저장 키·표시 기능을 유지한다. 아웃라인 효과는 기본 ON이며 `GameSettingsData.OutlineEffects`로 저장한다. OFF이면 커튼 발견 유도를 포함한 월드 상호작용 하이라이트와 퍼즐 팝업의 획득 아이템 실루엣을 차단하고 기존 효과도 해제한다. 클릭·아이템 획득 기능이나 설정 행·인벤토리 등의 UI 선택 테두리는 바꾸지 않는다. 이 필드가 없는 이전 설정을 읽으면 ON으로 시작한다.

`SettingsManager.Working`은 편집값, `Runtime`은 현재 미리보기 스냅샷, `Current`는 마지막 적용값이다. 팝업의 choice/slider/toggle 콜백은 `PreviewSettings()`로 전체 값을 미리보고, 카메라·대사·힌트는 `Runtime`을 읽는다. `SettingsPreviewed`는 저장 없이 힌트 표시를 갱신한다. 확인·닫기·Escape 등 기존 닫기 경로에서만 `Apply()`로 저장하며, 중복 OnHide/OnDisable에서도 한 번만 적용한다. 초기화는 즉시 기본값을 미리보고 다시 바인딩한다. 매니저의 `Cancel()`은 저장된 적용값으로 미리보기를 복원한다. 화면 모드 전환은 기존처럼 Player에서 실행하며 에디터에서는 값만 미리본다.

## 설정 행 마우스 선택

설정창은 마우스로 행·버튼을 클릭하고 슬라이더를 드래그해 조작한다. 방향키·W/S·Enter로 옵션을 이동하거나 변경하지 않으며, Escape로 닫는 기존 동작은 유지한다. 모든 설정 컨트롤의 Navigation은 None이고, 팝업은 키 이벤트를 받지 않는 중립 루트를 입력 대상으로 사용해 아래쪽 UI에 키가 전달되지 않게 한다. 게임 플레이의 이동 키나 다른 화면의 입력 바인딩은 변경하지 않는다.

`SettingOptionFocus`는 행과 자식 조작 컨트롤의 왼쪽 PointerDown을 기존 sliced 테두리에 연결한다. 빈 배경은 값을 변경하지 않고 해당 행의 테두리만 표시하며, 버튼 클릭·슬라이더 드래그는 기존 즉시 미리보기를 사용한다. 행을 바꾸면 이전 테두리를 끄고 하나만 표시한다. 카테고리 전환·초기화·닫기에서 테두리를 제거하고 표시를 위해 바꾼 sibling 순서를 복원한다. 비활성 행과 우클릭은 선택을 바꾸지 않는다.

## 커서 크기

`Core.prefab`의 Cursor 오브젝트에 있는 `CursorManager.Cursor Size`로 기본·상호작용 커서의 출력 텍스처 크기를 조정한다. 기본값은 X=67, Y=67픽셀이다. 원본 PNG와 임포트 설정은 유지하고, 실행 시 readable RGBA32 텍스처로 변환해 재사용한다. 크기나 원본이 바뀔 때만 복사본을 교체하며, 비활성화·파괴 시 해제한다. Inspector에서 Play 중 크기를 바꾸면 다음 갱신에 반영한다.

크기는 투명 여백을 포함한 이미지 전체 기준이다. 축소는 원본 크기로 읽은 픽셀의 면적과 알파를 가중 평균해 가는 선과 대각선 경계가 빠지는 현상을 줄인다. RGB를 알파와 함께 평균한 뒤 복원해 투명한 검정 픽셀이 경계색을 어둡게 만들지 않게 한다. Hotspot은 기존처럼 원본 텍스처 기준 픽셀 좌표를 입력하며 표시 크기에 비례해 보정한다. 기존 Auto 커서 모드와 기본/클릭/상호작용 전환, 도구 사용 중 숨김·우클릭 카메라 회전의 가시성 처리를 유지한다. DevelopBoot에서 직접 생성하거나 CoreBootstrapper가 추가하는 CursorManager도 코드 기본값 67×67을 사용한다.

## 공통 팝업 탭 위치

`PopupTabLayout`은 VerticalLayoutGroup의 슬롯을 기준으로 탭 위치를 계산한다. 선택 탭과 위쪽 탭의 Y 위치는 슬롯 그대로 두고, 아래쪽 탭은 각각 동일하게 2 UI 단위 내린다. `Following Tabs Offset Y`에서 조정하며 기본 템플릿 값은 2다. 매번 슬롯에서 계산하므로 선택 전환·재배치·호버로 이동량이 누적되지 않는다. 선택 탭은 호버 효과가 없고, 미선택 탭은 중앙을 유지한 채 확대되는 기존 규칙을 유지한다.

UISetting의 기본 슬롯 간격은 `origin/ESY/Test5` 마지막 커밋 `3a4fdac7`의 3을 사용한다. 선택 탭 X=1.5도 유지한다. 해당 커밋의 Y 위치는 기본 슬롯 위치이며, 아래쪽 탭에만 새 2 UI 단위 오프셋을 더한다. 예를 들어 Game 선택 시 아래 탭의 Y는 Control=-245, Audio=-308, Graphics=-371, Accessibility=-434이고, Audio 선택 시 위쪽 Control은 기본값 -243으로 돌아가며 Audio 자체는 -306이 된다.

## UI 이미지 크기와 배치

Canvas 기준 해상도는 1920×1080입니다. 이미지 파일을 교체해도 기존 RectTransform이나 글자 크기는 자동으로 변경되지 않습니다.

- 인게임 메뉴: 버튼 90×90, 메뉴 끈 65×703, 챕터 제목판 362×89. 펼친 버튼 위치와 끈 높이는 프리팹에서 지정하며 `InGameMenu`가 이 값을 캐시해 접기·펼치기에 사용합니다.
- 고정 대화창: 배경 1546×361, 다음 버튼 30×40. 이름·본문 영역과 글자 크기도 배경에 맞춰 조정합니다. 캐릭터 초상화는 `DialoguePortraitView.useNativeSize`를 유지하고, 바닥 겹침과 좌우 여백을 함께 맞춥니다.
- 종료 확인창: 패널 622×460, 기본 버튼 183×92, 호버 이미지 173×82. 로그 전송 상태는 문구 영역의 높이와 폰트를 다시 지정하므로 두 줄짜리 실패 안내도 확인합니다.
- 닫기·리셋 버튼: 50×50. `PopupLayoutTemplate`의 `ButtonGroup`은 50×125이며, 버튼 자체는 설정·앨범·인벤토리 팝업에서 추가합니다. 타이틀 설정·앨범은 각 원본의 변형이고, 퍼즐 닫기는 `PuzzleFrame`을 상속합니다. 진행도 맵 닫기와 수선 퍼즐 리셋은 해당 팝업에서 관리합니다.

2026-11-08 크기 조정 시 에디터의 임시 UI 장면에서 1920×1080 카메라 캡처로 메뉴 펼침·접힘·툴팁, 두 캐릭터의 대화창, 종료 일반·전송 실패 문구와 설정 버튼을 확인했습니다. 포인터 이벤트 주입으로 메뉴 전환과 툴팁을, GraphicRaycaster로 설정 닫기·리셋의 새 클릭 영역을 검증했습니다. 이 검수는 Play Mode의 전체 게임 진행 검증과 구분합니다.

기존 Edit Mode 회귀 테스트는 대화 초상화 16개, 설정 리셋 1개, 종료 상태 1개가 통과했습니다. 대화 테스트는 첫 번째 자식 이미지 대신 Presenter에 연결된 기본 초상화 슬롯을 확인하도록 보완했습니다.
