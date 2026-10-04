# Chapter 1 맵 퍼즐 설정

대상: `Assets/04.Prefabs/Chapter01/CH01_Map.prefab`의 `Gameplay`.

| 오브젝트 | 퍼즐 데이터 | 월드 상태 변경 |
|---|---|---|
| Curtain | Attic_Curtains | 닫힌 커튼 → 열린 커튼, 나머지 첫 단계 퍼즐 잠금 해제 |
| MovingDrawer | Attic_DeskLock (`attic_desklock`) | 커튼 완료 후 잠금 해제. 숫자 퍼즐 완료 시 서랍을 로컬 -Z 방향으로 0.25m 열고 편지·태엽 손잡이 지급 |
| CH01_PUZZLE_PROP_towel | Attic_Repair (`attic_repair`) | 커튼 완료 후 잠금 해제. 원단 배치·수선 완료 시 수선된 정장 지급. 모델은 유지하고 보상 후 클릭 비활성화, 초기화 시 재활성화 |
| Ladder | Attic_Ladder | 사다리 보상 지급 후 본체·부품·충돌체 숨김 |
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

커튼의 `PuzzleCompletionUnlocks`는 프리팹 내부의 다른 첫 단계 퍼즐만 해제한다. 오르골과 보물상자의 두 번째 단계는 기존 `PuzzleSequenceController`가 해제한다. 저장된 첫 단계가 이미 완료되어 있는 경우에도 다음 단계가 복원되도록 순서 제어를 보완했다.

`CH01_PUZZLE_PROP_towel`은 크기 1의 상호작용 부모 아래 `Visual/CH01_PUZZLE_PROP_towel`로 기존 메시를 보존한다. 메시의 월드 위치·회전·크기 0.7은 유지한다. 수선 도구는 기존 `Attic_MusicBox` 보상인 `attic_repair_tool`이며, 팝업의 절단 작업에서 선택해 사용한다. 수선 완료 보상 `attic_repaired_suit`에는 각 옷의 원단 선택 정보도 저장된다. 정답 여부와 실패 후 재수선은 기존 `RepairPuzzleDefinition` 및 대사 흐름이 담당한다.

## 검증과 현재 범위

2026-10-04 기준 Unity 6000.4.2f1에서 테스트 8개 통과. Play Mode 검사에서 퍼즐 10개의 기존 팝업 실행, 완료 이벤트에 따른 월드 전환, 새 맵 인스턴스의 진행 상태 복원을 확인했다. Box 3개는 기존 밀기 API를 호출했을 때 각각 약 0.33m 이동했다. 이 검사는 팝업의 모든 사용자 입력을 대신 수행하는 챕터 전체 플레이 검증은 아니다.

`MovingDrawer` 연결 후 퍼즐 컨트롤러는 총 11개다. 추가 Play Mode 검사 15개를 통과했다. 서랍 앞에서 Raycast가 클릭 Trigger를 먼저 감지하며, 커튼 완료 후 `PuzzleInteractable`을 통해 `DeskLockPuzzlePopup`이 열린다. 실제 숫자 버튼의 클릭 이벤트로 정답을 입력해 완료 및 편지·태엽 손잡이 각 1개 지급을 확인했다. 책상 본체 위치는 유지되고 서랍만 0.25m 열린다. 완료 후 클릭이 비활성화되며, 중복 완료 및 새 맵 인스턴스의 진행 상태 복원 시 보상이 다시 지급되지 않는다.

타월 수선 연결 후 퍼즐 컨트롤러는 총 12개다. 추가 Play Mode 검사 19개를 통과했다. 클릭 Raycast 및 커튼 잠금 해제, 수선 팝업 실행, 원단 세 종류의 드래그·배치 입력, 오르골 보상으로 수선 도구 획득, 작업 중 닫았다 다시 열 때 배치 복원을 확인했다. 세 옷의 절단 경로를 Pointer Down/Drag/Up 핸들러로 완료해 정장 1개 지급 및 원단 정보 저장·기존 정의의 정답 판정을 검증했다. 팝업 자동 닫힘, 중복 보상 방지, 새 맵의 완료 상태 복원, 초기화 후 클릭 재활성화도 확인했다. NPC에게 정장을 전달하는 챕터 전체 플레이 검증은 포함하지 않는다.

태엽 손잡이 획득 경로는 `MovingDrawer`의 기존 `Attic_DeskLock` 보상으로 연결했다. 수선 퍼즐은 타월에 연결했으며, 수선 도구는 오르골 보상으로 획득한다. 챕터 대사 흐름은 이번 설정에 포함하지 않았다. 문고리는 수선 후 대사 흐름에서 지급되므로 전체 챕터 진행을 위해 해당 연결을 복구해야 한다. `Attic_Polaroid`가 참조하는 기존 프리팹의 실제 컴포넌트는 `SimplePuzzlePopup`이다.

직접 Chapter 1을 실행할 때 기존 `UIPrefabCatalog` 기본 카탈로그 설정 오류 2건이 발생한다. 명시적으로 연결한 퍼즐 팝업은 열리지만, 공통 UI·인벤토리와 챕터 전체 진행을 검증하기 전에 카탈로그 설정을 정리해야 한다.
