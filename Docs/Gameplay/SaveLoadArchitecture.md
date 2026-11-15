# 세이브·로드 구조 설계

작성일: 2026-10-13. 구현 전에 합의한 세이브·로드 설계다. 현재 구현 범위, 실제 API, 연결된 오브젝트와 검증 결과는 [SaveLoadUsage.md](SaveLoadUsage.md)에 기록했다. 아래 데이터 계층과 타입 이름은 설계 당시의 개념을 설명하며, 실제 저장 DTO는 `GameSaveData`의 중첩 타입으로 구성했다.

## 1. 설계 원칙과 첫 구현 범위

- SO는 게임의 정의와 초기값을 담당한다. 저장 파일은 플레이어가 만든 진행 상태를 담당한다.
- 기존 `SceneFlowManager`, `PuzzleProgressManager`, `FlowProgressManager`, `InventoryManager`, `AlbumCollection`을 유지하고 캡처·복원 API를 추가한다.
- `SaveManager`는 저장 작업을 조정한다. 퍼즐 판정, 아이템 지급, Chapter 이동 규칙을 직접 구현하지 않는다.
- 저장 시점의 Chapter, 플레이어 위치·회전, 인벤토리, 퍼즐 진행, 플로 진행, 앨범을 함께 캡처한다.
- 고정 오브젝트와 퍼즐 상태로 재현할 수 있는 위치는 씬·프리팹에 둔다. 자유 이동 오브젝트만 좌표를 저장한다.
- 로드는 저장된 진행 데이터로 씬을 재구성한다. 완료 이벤트나 보상 지급을 다시 실행하지 않는다.
- 첫 구현은 로컬 저장 파일과 공통 슬롯 API를 제공한다. 기본 저장 대상은 `manual_01`, `autosave`로 두고 슬롯 수와 UI는 확장 가능하게 한다.
- 첫 구현의 Load는 저장한 Chapter의 3D 맵으로 복귀한다. 열린 팝업, 진행 중인 대화·튜토리얼·동영상·타임라인은 재개하지 않는다.
- 게임 옵션은 기존 `SettingsManager`의 독립 저장을 유지한다. 새 게임이나 게임 로드가 옵션 값을 덮어쓰지 않는다.

## 2. 확인한 현재 구조

| 현재 코드 | 확인된 역할 | 세이브·로드 연결점 |
|---|---|---|
| `CoreBootstrapper` | 핵심 서비스를 `__Core` 아래 유지하고 씬 전환에서 보존 | `SaveManager` 등록 |
| `SceneFlowManager.StartNewGameRoutine` | 퍼즐·플로·인벤토리·앨범·Chapter 진행 초기화 | 신규 세션 생성과 Chapter 진입 분리 |
| `SceneFlowManager.LoadChapter` | `ChapterDefinition`에서 씬 선택, 전환 | 진입 모드와 복원 완료 대기 추가 |
| `PuzzleController.Awake` | SO 초기 상태를 설정한 뒤 메모리 진행 상태를 우선 적용 | 씬 활성화 전에 매니저 데이터 복원 |
| `PuzzleProgressManager` | 상태, 조각 배치, 나사, 절단, 봉제 진행 보관 | 모든 기록의 캡처·복원 |
| `FlowProgressManager` | 실행 규칙, 플래그, 획득 이력, 완료 대화, 마일스톤, 체크 연출 이력 보관 | SO 참조를 ID로 변환 |
| `InventoryManager` | 수량, 획득 순서, 아이템별 부가 데이터 보관 | 부가 데이터를 포함한 조용한 복원 |
| `AlbumCollection` | 앨범 카드·추억의 획득 ID 보관 | ID 목록 캡처·복원 |
| `PuzzleWorldState` | 퍼즐 상태에서 모델, 위치·회전, 상호작용 재현 | 멱등적인 월드 적용 유지 |
| `ChapterOneDialogueFlow` | 커튼 상태·플로 플래그 등에서 세바스찬 모습 적용 | 공통 복원 단계에서 갱신 가능하도록 정리 |
| `ChapterOneLadderPlacement` | `attic_ladder_world` 배치 기록에서 설치된 사다리 재현 | 일반 퍼즐 외 진행 키도 저장 |
| `UITitleScene.OnClickLoad` | 현재 미구현 | 검증된 최신 슬롯 로드 연결 |

현재 진행 매니저에 파일 저장은 없다. `ItemDefinition.ItemId`, `PuzzleDefinition.PuzzleId`, `DialogueGroupAsset.GroupId`, 앨범 ID는 이미 있지만 `FlowDefinition`, `FlowFlagKey`, 체크리스트 항목에는 저장용 ID가 없다. `PuzzleId`의 이름 대체 값도 영구 저장에서는 허용하지 않는다.

Chapter 1의 `Box01`, `BoxStack/Box02`, `BoxStack/Box03`은 `MovableObject`와 Rigidbody가 연결된 실제 이동 오브젝트다. 이 세 오브젝트는 첫 구현의 좌표 저장 대상에 포함한다.

## 3. 구성 요소와 책임

| 신규 구성 요소 | 형태 | 책임 |
|---|---|---|
| `SaveManager` | `__Core`의 MonoBehaviour | 슬롯 저장·로드, 작업 상태, 데이터 캡처, 검증, 매니저 복원 조정 |
| `SaveFileStorage` | 일반 C# 클래스 | JSON 파일 읽기·쓰기, 임시 파일과 마지막 정상 백업 관리 |
| `SaveDataValidator` | 일반 C# 클래스 | 버전, 필수 ID, 중복, 수량, 좌표, 상태 일관성 검사 |
| `SaveAssetCatalog` | SO | 저장 ID와 런타임 정의 간 조회. Editor 전용 경로나 오브젝트 이름에 의존하지 않음 |
| `GameSaveData` 및 하위 DTO | 직렬화 가능한 일반 데이터 | 저장 내용. Unity 오브젝트 참조 없이 값·ID·목록만 사용 |
| `ChapterSceneBindings` | Chapter 씬의 MonoBehaviour | 플레이어, 기본 시작점·안전 복귀점, 복원 컴포넌트, 이동 오브젝트의 명시적인 연결 |
| `ChapterStateRestorer` | Chapter 씬의 MonoBehaviour | 입력·물리를 잠근 상태에서 월드, 이동 오브젝트, 플레이어를 순서대로 복원하고 완료 보고 |
| `SaveableWorldTransform` | 저장 대상의 MonoBehaviour | 고유 ID와 기준 Transform에 대한 위치·회전 캡처·적용 |
| `InventoryItemDataCodec` | 명시적인 타입 변환기 | `IInventoryItemData`를 저장 DTO로 변환. 첫 지원 타입은 수선된 옷의 원단 정보 |

씬 전환과 페이드의 소유자는 계속 `SceneFlowManager`다. `SaveManager`가 별도로 `SceneManager.LoadSceneAsync`를 호출하는 두 번째 전환 경로를 만들지 않는다. 각 씬은 `ChapterSceneBindings` 하나로 복원 대상을 연결하며, 매 프레임 전역 검색으로 복원 대상을 모으지 않는다.

현재 화면 UI는 공통 `LoadSceneRoutine`에서 검은 페이드가 완전히 덮이고 비동기 로드 시작에 성공한 뒤 정리한다. `LoadSavedChapter`와 진행도 맵 이동에서는 페이드 전에 `ClearSceneUI`를 호출하지 않는다. 타이틀 LOAD 시 기본 Skybox가 노출되던 구간을 없애고, 로드 시작 자체가 실패하면 기존 화면 UI를 유지한다.

```mermaid
flowchart TD
    U[타이틀 Load / 저장 요청] --> S[SaveManager]
    S --> F[SaveFileStorage]
    S --> V[SaveDataValidator + SaveAssetCatalog]
    S --> M[기존 진행 매니저 캡처 · 복원]
    S --> T[SceneFlowManager: 진입 모드와 전환]
    T --> R[ChapterStateRestorer]
    R --> W[퍼즐 월드 상태 / 이동 오브젝트]
    W --> P[플레이어 위치 복원]
    P --> G[입력 · 물리 해제 / Playing]
```

## 4. 저장 데이터

아래는 데이터 계층의 개념 구조다. 실제 DTO는 프로젝트 규칙에 맞게 파일당 하나의 주요 타입으로 분리한다. 매니저의 Dictionary와 HashSet은 캡처 시 목록으로 변환한다.

```text
GameSaveData
  schemaVersion
  contentVersion
  slotId
  savedAtUtc
  ChapterProgressData
    currentChapterId
    currentSceneId
    visitedChapterIds[]
    completedChapterIds[]
    advancedChapterIds[]
  InventorySaveData
    items[]                         # 배열 순서 = 현재 인벤토리의 획득 순서
      itemId
      quantity
      payloadType                   # none / repaired_suit.v1
      repairedSuitData
        garments[]                  # garmentId + FabricType
  PuzzleProgressSaveData
    records[]
      progressKey                   # 실제 puzzleId 또는 등록된 보조 진행 키
      hasPuzzleState
      state                         # Locked / Available / InProgress / Solved / Completed / Rewarded
      placements[]                  # pieceId + slotId
      tightenedScrewIds[]
      completedCutTargetIds[]
      completedSewTargetIds[]
  FlowProgressSaveData
    definitions[]
      flowId
      executedRuleIds[]
      flags[]                       # flagId + bool
    acquiredItemIds[]                # 이미 소비한 아이템의 획득 이력도 유지
    completedDialogueIds[]
    milestones[]                    # puzzleId + milestoneId
    presentedChecklistEntries[]     # checklistId + entryId
  AlbumSaveData
    acquiredEntryIds[]
    acquiredMemoryIds[]
  ChapterWorldSaveData[]
    chapterId
    sceneId
    movableObjects[]
      objectId
      localPosition
      localRotation                 # quaternion
  PlayerSaveData
    chapterId
    sceneId
    worldPosition
    worldRotation
    fallbackSpawnId
```

### 저장 범위의 세부 규칙

- `InProgress`를 임의로 `Available`로 바꾸지 않는다. 퍼즐 진입 시 이미 소비한 재료나 저장된 부분 배치를 보존해야 한다.
- `Solved`, `Completed`, `Rewarded`를 구분한다. 해결 후 보상을 아직 수령하지 않은 상태를 `Rewarded`로 간주하지 않는다.
- `attic_ladder_world`는 실제 PuzzleDefinition이 없는 보조 배치 키다. 카탈로그에 보조 키를 명시적으로 등록하고, 이 기록의 퍼즐 상태는 적용하지 않는다. Dictionary 전체를 저장하면서 이 기록을 누락하지 않는다.
- 수선된 정장의 Cardigan·Necktie·Pants별 원단 종류를 저장한다. 수량만 복원하면 정답 판정과 아이콘 선택이 달라질 수 있다.
- 체크리스트의 완료 조건은 기존 진행 데이터에서 다시 계산한다. 별도로 저장하는 것은 이미 체크 애니메이션을 보여준 항목의 ID다. 완료했지만 아직 보여주지 않은 항목은 다음 열기에서 연출한다.
- Chapter별 이동 오브젝트 기록은 메모리에서도 유지한다. Chapter를 떠나기 직전에 현재 씬의 상자 좌표를 갱신해야 다른 Chapter에서 저장해도 이전 Chapter의 배치가 보존된다.
- 플레이어 좌표는 현재 Chapter의 이어하기 지점이다. 다른 Chapter로 정상 이동할 때 이전 Chapter의 플레이어 좌표를 자동 적용하지 않는다.
- 자유 이동 오브젝트가 없던 Chapter는 빈 목록으로 저장한다. 새 콘텐츠에 추가된 선택적 이동 오브젝트의 기록이 없으면 프리팹의 초기 배치를 사용한다.

## 5. 저장 ID와 카탈로그

| 대상 | 식별 방식 |
|---|---|
| Chapter·Scene | 기존 `ChapterId`, `SceneId` 값. 기존 값의 의미를 변경하지 않음 |
| 아이템·퍼즐·대화·앨범 | 기존 명시적인 ID. 빈 ID와 중복 ID는 검증 실패 |
| 플로 정의 | `FlowDefinition.flowId` 신규 필드 |
| 플로 플래그 | `FlowFlagKey.flagId` 신규 필드 |
| 실행한 규칙 | `flowId + ruleId` |
| 체크리스트 표시 이력 | 정의의 `checklistId`와 항목의 `entryId` 신규 필드 |
| 이동 오브젝트 | `chapterId + sceneId + objectId` |
| 퍼즐 조각·슬롯·나사·수선 목표 | 해당 진행 키 내부의 명시적인 ID |
| 보조 배치 기록 | 카탈로그에 등록된 `progressKey`, 예: `attic_ladder_world` |

저장 ID는 표시 문구, 오브젝트 이름, Hierarchy 경로, InstanceID와 분리한다. 슬롯이나 체크리스트 항목을 재정렬해도 ID를 유지한다. 프리팹 복제 시 같은 씬 안의 `objectId` 중복을 Editor 검증으로 잡는다.

`SaveAssetCatalog`는 에셋 임포트·이동·삭제 및 도메인 리로드 후 Editor에서 참조 목록을 자동 갱신하고, Play Mode 진입과 Player 빌드 직전에 다시 갱신·검증한다. 수동 재구성 메뉴는 제공하지 않는다. 기존 ID를 유지하며 빈 ID만 생성하고 변경된 에셋만 저장한다. 빌드에 포함된 SO로 조회한다. 런타임에 AssetDatabase를 호출하지 않는다. 첫 구현에서는 명시적으로 포함된 정의를 지원하며, 내용 변경 시 기존 ID를 바꾸는 대신 버전 변환 규칙을 추가한다.

## 6. Chapter 진입 모드

`SceneFlowManager`에 `ChapterEntryContext`를 전달하고 진행 데이터와 씬 복원을 공통 경로로 처리한다.

| `ChapterEntryMode` | 세션 데이터 | 플레이어 | 시작 대화 |
|---|---|---|---|
| `NewGame` | 모든 진행을 한 번 초기화. 기존 저장 파일은 새 저장 성공 전까지 보존 | 씬 기본 시작점 | 정상 실행 |
| `Travel` | 기존 매니저 진행과 Chapter별 월드 기록 유지. 기록 없는 상태는 SO 기본값 사용 | 목적지 기본 시작점 또는 지정 진입점 | 기존 Once 정책 적용 |
| `LoadGame` | 검증한 저장 데이터로 전체 매니저 상태를 교체 | 저장 위치 또는 안전 복귀점 | SceneStarted 연출을 새로 재생하지 않음 |

다음 Chapter 진행, 진행도 맵 이동, 재방문은 `Travel`을 사용한다. 개발용 직접 씬 실행은 진입 컨텍스트가 없을 때 기존 기본값 경로를 유지한다.

새 게임 시 `ClearAll`은 세션 준비에서 한 번 수행한다. `LoadChapter` 자체가 무조건 초기화하지 않도록 한다. 로드 데이터가 없는 항목에만 SO 초기값을 적용한다.

## 7. 저장 과정과 저장 가능한 시점

1. `SaveManager`가 요청을 받아 작업 중복과 현재 상태를 검사한다.
2. 데이터가 안정된 시점에 플레이어와 현재 Chapter의 이동 오브젝트 상태를 갱신한다.
3. 같은 메인 스레드 구간에서 모든 매니저의 데이터를 새 DTO로 깊게 복사한다. 이후 파일 쓰기 동안 게임 데이터가 바뀌어도 이미 캡처한 DTO는 변경되지 않는다.
4. DTO를 검증하고 JSON으로 직렬화한다. 씬·Unity 오브젝트 접근과 직렬화는 첫 구현에서 메인 스레드에 둔다.
5. 파일 I/O를 수행한다. 저장 완료 전까지 같은 슬롯에 대한 다음 쓰기는 직렬 처리한다.
6. 성공하면 슬롯 메타데이터와 저장 완료 알림을 갱신한다. 실패하면 기존 정상 파일과 백업을 유지한다.

첫 구현의 안정된 캡처 시점은 `Playing`, 대화 없음, 팝업 없음, 씬 전환 없음, 활성 퍼즐 없음, 시퀀스·동영상 없음, 플레이어가 지면에 있고 잡기·끌기 작업이 끝난 상태다. 움직이는 Rigidbody가 안정될 때까지 자동 저장 요청은 대기한다.

수동 저장 버튼이 메뉴 팝업 안에 있으면 메뉴를 정상적으로 닫은 뒤 캡처한다. UISetting의 미적용 옵션은 기존 닫기 처리로 적용하고 게임 저장과 별도로 유지한다. 인벤토리 선택 상태나 팝업 스택 자체는 저장하지 않는다.

자동 저장은 Chapter 진입 완료, 확정된 퍼즐·아이템·플로·앨범 진행 변경 시 요청한다. 매 프레임 쓰거나 `PuzzleCompletedEvent` 안에서 바로 캡처하지 않는다. 완료 이벤트 뒤 보상·플래그·팝업 닫기가 끝난 안정 시점에 여러 요청을 하나로 합친다. `LoadGame` 직후에는 자동 저장을 새로 발생시키지 않는다.

새 `SessionProgressChangedEvent`는 저장 요청 예약에만 사용한다. 현재 알림을 발행하지 않는 플래그·실행 규칙 변경에도 이 알림을 추가한다. 복원 중에는 알림을 발생시키지 않으며, 저장 중 새 변경이 생기면 해당 변경을 다음 캡처 대상으로 남긴다.

## 8. 로드 순서와 이벤트 처리

1. 저장·로드 작업 잠금을 획득하고 대기 중인 이전 자동 저장 요청을 정리한다. 파일 읽기 → 버전 변환 → DTO 검증 → 모든 필수 ID 해석 → 대상 Chapter/Scene과 빌드 포함 여부 확인을 먼저 수행한다. 이 단계에서는 현재 세션을 바꾸지 않는다.
2. 시작 가능한 상태를 확인하고 `SceneFlowManager`가 로딩 화면·페이드를 올리고 현재 팝업을 정상 종료한다. 대화·활성 퍼즐·시퀀스 진행 중의 인게임 로드 요청은 명시적으로 차단하며, 타이틀에서는 로드를 허용한다. 입력 게이트는 기존 전환 차단을 따른다.
3. 이전 세션의 메모리 스냅샷을 보관하고, 새 진행 데이터를 각 매니저에 조용히 적용한다. 씬 활성화 전에 적용을 완료한다.
4. 기존 `SceneFlowManager` 경로로 대상 씬을 로드한다. 새 `PuzzleController.Awake`는 이미 복원된 진행 값을 읽는다.
5. `ChapterSceneBindings`는 진입 컨텍스트를 확인하는 이른 초기화 단계에서 플레이어 조작·CharacterController·이동 오브젝트의 물리를 잠근다. 이 잠금은 월드 컴포넌트의 `Start` 전에 이루어져야 한다. `ChapterStateRestorer`는 연결과 잠금 완료를 확인한 뒤 복원을 진행한다.
6. 퍼즐 월드 모습을 적용하고, 저장 대상 상자의 위치·회전을 적용한다. Rigidbody의 속도와 잡기 상태는 재개하지 않는다.
7. 사다리 설치 상태와 세바스찬 모습 등 Chapter 전용 상태를 적용한다. 해당 갱신은 같은 데이터를 여러 번 적용해도 보상·이벤트를 추가 발생시키지 않아야 한다.
8. 완성된 월드의 충돌체를 기준으로 플레이어 저장 위치를 검증한다. 유효하면 적용하고, 막혀 있거나 잘못된 좌표이면 연결된 안전 복귀점으로 이동한다. 수직 속도·이동 입력·행동 잠금은 초기화한다.
9. 카메라는 새 플레이어 위치를 기준으로 초기화하고 이전 씬의 보간 상태를 제거한다. 첫 구현에서는 카메라 드래그·가림 효과·일시적인 흔들림을 저장하지 않는다.
10. 모든 필수 복원이 완료됐다는 명시적인 결과를 받은 뒤 UI 갱신 알림을 한 번 발행한다. 물리·입력을 해제하고 `Playing`으로 전환한 뒤 로딩 화면을 닫는다.

`yield return null` 한 번을 복원 완료 조건으로 사용하지 않는다. 씬 바인딩 등록과 각 복원 단계의 완료를 확인하고 제한 시간 안에 준비되지 않으면 실패로 처리한다.

`FlowSystem.Start`는 진입 컨텍스트가 복원 중일 때 SceneStarted 액션을 실행하지 않는다. `NewGame`과 `Travel`의 시작 규칙은 공통 진입 완료 후 평가하고, `LoadGame`에서는 시작 연출을 생략한다. 기존 Once 실행 이력은 별도로 복원하여 이후 대화와 조건 평가에도 적용한다.

### 복원 API의 계약

- 복원은 `InventoryManager.AddItem`, `CompletePuzzle`, `GrantRewards`, 일반 앨범 `Acquire` 호출로 구현하지 않는다.
- `RestoreState`는 Dictionary·목록을 직접 채우는 별도의 경로다. 아이템 획득 팝업, 획득 사운드, 대화 완료 보상, 완료 연출을 발생시키지 않는다.
- 매니저 전체 적용 후 하나의 `SessionRestoredEvent`로 UI 및 캐시를 갱신한다. 소비된 아이템의 획득 이력은 현재 소지 여부와 별도로 복원한다.
- `IsRestoring` 범위는 DTO 적용부터 씬 복원 완료까지 유지한다. 이 기간에 새 씬의 초기화가 만든 변경 알림도 자동 저장이나 보상 연출을 예약하지 않는다. 복원 실패 시에도 정상적인 진입 완료 알림을 발행하지 않는다.
- Chapter별 전용 컴포넌트는 플래그·퍼즐 상태·획득 이력에서 모습을 다시 계산한다. 필요하면 공통 복원 인터페이스를 구현하여 명시적으로 등록한다.

## 9. 좌표 저장 규칙

| 대상 | 규칙 |
|---|---|
| 고정 가구·장식 | 저장 안 함. 씬·프리팹 기본 배치 |
| 문·서랍·커튼 | 퍼즐 상태로 재현. 별도 좌표를 중복 저장하지 않음 |
| 조립 퍼즐 조각 | 조각 ID·슬롯 ID. 드래그 도중 임의 좌표는 저장하지 않음 |
| 설치된 사다리 | 기존 보조 배치 키와 플로 플래그로 재현 |
| 세바스찬 | 커튼 완료, 선물 플래그, 획득·대화 이력에서 모습 재현 |
| 이동 가능한 상자 3개 | 각 `SaveableWorldTransform`의 ID와 기준 Transform에 대한 위치·회전 |
| 플레이어 | 활성 Scene의 월드 위치·회전과 안전 복귀점 ID |

이동 오브젝트는 씬 안의 변하지 않는 기준 Transform을 지정한다. 다른 Transform 아래로 임의 재부모화하는 기능은 첫 구현에 포함하지 않는다. Rigidbody의 속도, 힘, 잡고 있는 플레이어 참조, 이동 음향·먼지 VFX는 저장하지 않는다. 로드 시 정지 상태로 시작한다.

플레이어 좌표 검증은 Collider를 모두 적용한 뒤 수행한다. 물리 쿼리로 충돌·지면을 확인하고 안전한 위치가 없으면 복원 실패로 처리한다. 잘못된 위치에 플레이어를 둔 채 게임을 시작하지 않는다.

## 10. 파일 구조와 실패 처리

```text
Application.persistentDataPath/Saves/
  manual_01.json
  manual_01.backup.json
  autosave.json
  autosave.backup.json
```

쓰기 절차는 같은 디렉터리의 임시 파일에 전체 내용을 기록하고 읽어서 검증한 뒤 정상 파일로 교체하는 방식이다. 정상 파일은 교체 성공 시까지 유지하고 마지막 정상본을 백업으로 남긴다. 첫 저장과 기존 파일 교체의 실패 경로를 각각 검증한다. 배포 대상 파일 시스템에서 원자적 교체와 프로세스 중단 테스트를 통과해야 저장 안정성을 확정한다.

별도 인덱스 파일을 저장 성공 판정의 기준으로 두지 않는다. 초기 슬롯 수가 적으므로 검증한 파일 헤더에서 저장 시각·현재 Chapter 정보를 읽는다. 임시 파일은 슬롯 목록에 표시하지 않는다.

| 상황 | 처리 |
|---|---|
| 슬롯 없음 | Load 불가 상태. 새 게임 파일을 임의로 만들지 않음 |
| 본 파일 손상 | 마지막 정상 백업을 검증하고 사용 가능 여부 안내 |
| 미지원 새 버전 | 기존 세션·파일 유지, 호환되지 않는 저장으로 표시 |
| 구버전 | 명시적인 버전 변환을 거친 후 전체 검증. 원본은 새 저장 성공 전까지 보존 |
| 필수 아이템·퍼즐·플로 ID 없음 | 로드 중단. 진행 일부만 적용하지 않음 |
| 삭제된 선택적 이동 오브젝트 기록 | 진단을 남기고 제외. 필수 충돌·배치 객체는 내용 버전 변환 필요 |
| 새 선택적 이동 오브젝트 기록 없음 | 해당 객체의 프리팹 기본 배치 사용 |
| 씬 활성화 전 로드 실패 | 이전 매니저 스냅샷 복구. 현재 씬 유지 |
| 씬 활성화 후 복원 실패 | 부분 복원 상태에서 `Playing`으로 전환하지 않음. 오류 화면에서 재시도·타이틀 복귀 제공 |
| 저장 I/O 실패 | 실패 알림, 기존 정상 파일 유지. 성공 표시 금지 |
| 동시 저장·로드 요청 | 한 작업만 허용. 자동 저장은 합치고 수동 요청에는 현재 작업 상태 반환 |

씬이 이미 교체된 이후 이전 세션으로 완전히 돌아가려면 이전 씬까지 다시 로드해야 한다. 첫 구현에서는 이를 자동 롤백한다고 약속하지 않고, 복원 실패를 명시적으로 처리한다.

## 11. 예정 API와 코드 배치

```text
Assets/01.Scripts/Manager/Save/
  SaveManager.cs
  SaveFileStorage.cs
  SaveDataValidator.cs
  SaveAssetCatalog.cs
  SaveResult.cs
  Data/                             # 각 DTO 별도 파일

Assets/01.Scripts/Scene/
  ChapterEntryContext.cs
  ChapterEntryMode.cs
  ChapterSceneBindings.cs
  ChapterStateRestorer.cs
  IChapterStateRestorer.cs

Assets/01.Scripts/World/
  SaveableWorldTransform.cs

Assets/01.Scripts/Inventory/Save/
  InventoryItemDataCodec.cs

Assets/01.Scripts/Editor/Save/
  SaveCatalogBuilder.cs
  SaveCatalogAutoUpdater.cs
  SaveCatalogBuildProcessor.cs
  SaveCatalogBuilderTests.cs
  SaveValidationTests.cs
  SaveRoundTripTests.cs
  ChapterLoadTests.cs
```

```csharp
// 서명 초안: 구현 코드가 아니다.
SaveManager.TrySaveAsync(string slotId);
SaveManager.TryLoadAsync(string slotId);
SaveManager.RequestAutoSave();
SaveManager.GetAvailableSlots();

// 아래 메서드는 각 매니저의 구체적인 DTO 타입을 사용한다.
InventoryManager.CaptureState(SaveAssetCatalog catalog);
InventoryManager.RestoreState(InventorySaveData data, SaveAssetCatalog catalog);
PuzzleProgressManager.CaptureState();
PuzzleProgressManager.RestoreState(PuzzleProgressSaveData data);
FlowProgressManager.CaptureState(SaveAssetCatalog catalog);
FlowProgressManager.RestoreState(FlowProgressSaveData data, SaveAssetCatalog catalog);
AlbumCollection.CaptureState();
AlbumCollection.RestoreState(AlbumSaveData data);
SceneFlowManager.CaptureChapterProgress();
SceneFlowManager.RestoreChapterProgress(ChapterProgressData data);
```

`TrySaveAsync`와 `TryLoadAsync`는 성공·대기·차단·실패 사유를 담은 `SaveResult`를 반환한다. 예외나 빈 파일을 성공으로 처리하지 않는다. `GameServices.Save`는 기존 서비스 접근 방식과 동일하게 제공한다.

## 12. 구현 순서와 완료 기준

| 단계 | 작업 | 검증 |
|---|---|---|
| 1 | 안정적인 ID·카탈로그·DTO·버전 규칙 | 빈 ID·중복·재정렬·정의 조회 검사 |
| 2 | 기존 매니저 캡처·조용한 복원 | 매니저별 왕복 검증, 부가 데이터·획득 순서·이력 보존 |
| 3 | 저장 파일 계층과 슬롯 API | 손상·백업·첫 저장·교체 실패·동시 요청 검증 |
| 4 | Chapter 진입 컨텍스트와 복원 완료 대기 | 초기화·이동·Load 모드별 재현, 시작 연출 중복 방지 |
| 5 | 플레이어와 이동 상자 연결 | 좌표 복원, 안전 복귀점, 여러 Chapter 이동 후 이전 상자 배치 복원 |
| 6 | 타이틀 Load 및 자동 저장 연결 | 저장 존재·손상·실패 UI, 이벤트 종료 후 안정된 자동 저장 |

필수 시나리오는 다음과 같다.

1. 커튼 미완료/완료/먼지떨이 수령 후 저장과 로드: 밝기·퍼즐 잠금·메뉴 잠금·세바스찬·보상 상태 일치.
2. 사다리 조립만 완료한 상태와 설치한 상태를 각각 로드: 보상 아이템·설치 모델·문 조건 일치.
3. 수선 원단 선택·절단·봉제 부분 진행 및 수선된 옷 아이템을 왕복: 정답/오답 판정 유지.
4. 옷 선물과 손잡이 소비 이후 로드: 세바스찬 복장·대화 조건·이미 소비한 아이템의 획득 이력 유지.
5. 완료했으나 아직 열어보지 않은 체크리스트를 로드: 첫 열기에서 체크 연출. 이미 본 항목은 재연출하지 않음.
6. 상자 이동과 플레이어 위치 변경 후 로드: 좌표 일치 또는 명시적인 안전 복귀. 잡기·이동 사운드·먼지 VFX 재시작 없음.
7. 저장 슬롯을 반복 로드: 아이템·앨범 중복 지급, 획득 팝업·사운드, 시작 대화 재생 없음.
8. Chapter 이동 후 이전 Chapter로 복귀: 완료 상태·상자 위치 유지. 새 게임은 초기값으로 복구하고 게임 옵션은 유지.
9. 파일 읽기·쓰기 실패와 씬 복원 실패: 현재 진행이나 마지막 정상 파일을 무심코 초기화하지 않음.
10. Editor 테스트 외에 빌드 실행을 종료하고 다시 실행하여 같은 슬롯 복원: 세션 메모리에 우연히 의존하지 않음.

첫 구현에서 현재 매니저가 기록하는 배치·나사·절단·봉제와 완료 마일스톤을 지원한다. 닦기 브러시의 픽셀 마스크, 드래그 도중 좌표, 리듬 퍼즐의 재생 시간 등 현재 진행 매니저에 없는 순간 진행은 저장하지 않는다. 얼룩 하나씩의 닦기 완료 같은 추가 부분 진행을 보존하려면 해당 퍼즐에 명시적인 진행 ID와 캡처·복원 어댑터를 추가한다.

## 13. 확인에 사용한 소스

- `Assets/01.Scripts/Manager/CoreBootstrapper.cs`
- `Assets/01.Scripts/Manager/SceneFlowManager.cs`
- `Assets/01.Scripts/Manager/PuzzleProgressManager.cs`
- `Assets/01.Scripts/Manager/FlowProgressManager.cs`
- `Assets/01.Scripts/Inventory/InventoryManager.cs`
- `Assets/01.Scripts/Manager/AlbumCollection.cs`
- `Assets/01.Scripts/Flow/FlowSystem.cs`
- `Assets/01.Scripts/Flow/FlowDefinition.cs`
- `Assets/01.Scripts/Flow/FlowFlagKey.cs`
- `Assets/01.Scripts/Puzzle/PuzzleWorldState.cs`
- `Assets/01.Scripts/Puzzle/ChapterOneLadderPlacement.cs`
- `Assets/01.Scripts/Puzzle/RepairedSuitFabricData.cs`
- `Assets/01.Scripts/Dialogue/ChapterOneDialogueFlow.cs`
- `Assets/01.Scripts/UI/InGame/HintChecklistDefinition.cs`
- `Assets/01.Scripts/UI/Scene/UITitleScene.cs`
- `Assets/00.Scenes/Chap_01.unity`
- `Assets/04.Prefabs/Chapter01/CH01_Map.prefab`
- `Docs/Gameplay/CH01_PuzzleSetup.md`

이 설계의 검증은 소스·씬 참조 확인과 문서 검토까지다. 구현 코드, 파일 저장 왕복, 빌드 재실행 검증은 아직 수행하지 않았다.
