# 게임 사운드 이벤트 연결

기준일: 2026-10-06

원본은 [사운드 설정 시트](https://docs.google.com/spreadsheets/d/1vXnChZOlHw14eB8HyQ4HiqyuFz_62ie9xX9Lq-sR_2c/edit?gid=470657715#gid=470657715)의 오프닝·챕터1이다. 공통 UI 음원을 합친 29종 중 현재 구현된 동작에 대응하는 26종을 연결했다. ID·클립 자산은 [SoundIdMapping.md](SoundIdMapping.md), Mixer 계층과 볼륨 정책은 [AudioMixerSetup.md](AudioMixerSetup.md)를 따른다.

## BGM: 3종

| SoundId | 시트 키 | 발생 시점·수명 | 연결 주체 |
| --- | --- | --- | --- |
| `TitleBgm` | `TITLE_SFX_BGM_01` | 타이틀 활성화 시 반복 재생. 씬 전환에서 정지하거나 다음 BGM으로 교체한다. | `UITitleScene.PlayTitleBgm`, `SceneFlowManager` |
| `Chapter01Bgm` | `CH01_BGM_Room` | 챕터1 진입·초기 씬 부트스트랩 시 반복 재생. 씬 전환에서 정지한다. | `SceneFlowManager.InitializeSceneAudio`, `ApplySceneAudio` |
| `Chapter01MusicBox` | `CH01_BGM_MusicBox` | 오르골 퍼즐 시작 시 차트의 곡을 DSP 시간에 예약 재생. 완료·실패·닫힘·비활성화 시 정지한다. | `MusicBoxPuzzlePopup.StartPlayback`, `StopPlayback` |

일반 BGM은 `BGM/SceneMusic`, 오르골 곡은 `BGM`에 직접 출력한다. 오르골은 기존 `RhythmChart.MusicClip`, `PlayScheduled`, 피치와 리듬 판정 동기화를 유지한다. 플레이 중 SceneMusic을 낮추고 종료 시 복구하며, 오르골의 Master·BGM 사용자 볼륨은 Mixer에서 적용한다.

## SFX: 연결된 15종

| SoundId | 시트 키 | 발생 시점·수명 | 연결 주체 |
| --- | --- | --- | --- |
| `PlayerFootstep` | `CH01_SFX_Walk` | 실제 지상 이동의 발 접촉마다 한 번 재생. Lolo의 이벤트 없는 걷기·밀기 클립은 애니메이션 발 주기로 보완한다. 기존 이벤트 경로와 중복 재생을 방지한다. | `LoloAnimationController`, `ThirdPersonController` |
| `ObjectSlide` | `CH01_SFX_Slide` | 잡은 오브젝트에 이동 요청과 실제 수평 변위가 있을 때 반복 재생. 정지·이동 종료·대화·팝업·비활성화·파괴 시 정지한다. | `MovableObject.UpdateSlideAudio`, `StopSlideAudio` |
| `PlayerLand` | `CH01_SFX_Drop` | 착지 애니메이션 이벤트마다 한 번 재생한다. 루트 Animator가 없는 Lolo는 접지 전환으로 보완하고 계속 접지 중인 프레임의 중복을 막는다. | `ThirdPersonController.OnLand`, `GroundedCheck` |
| `CurtainMove` | `CH01_SFX_Curtain` | 허용된 드래그로 커튼 진행도가 변할 때 반복 재생. 드래그 정지·놓기·완료·닫힘·비활성화·파괴 시 정지한다. | `CurtainPuzzlePopup.OnDrag`, `StopCurtainMovementSound` |
| `ItemAcquired` | `CH01_SFX_Item_Get` | 실제 수량 증가 시 재생하되, 같은 획득음이 재생 중이면 추가 요청을 합쳐 중첩·재시작하지 않는다. 소리가 끝난 뒤의 새 획득은 다시 재생한다. 실패·반환·기존 아이템 데이터 갱신은 무음이며 획득 수량과 이벤트는 각각 유지한다. | `InventoryManager.AddItem`, `AudioManager.PlayIfNotPlaying` |
| `DustClean` | `CH01_SFX_Cleaning` | 올바른 청소 도구와 먼지의 사용이 승인된 뒤 사용 애니메이션 동안 반복 재생. 성공·취소·대상 무효화·닫힘·비활성화·파괴 시 정지한다. 즉시 사용은 성공 시 한 번 재생한다. | `HeightChartDustTarget`, `PuzzleItemUseController` |
| `PasswordChange` | `CH01_SFX_Password` | 활성 숫자 다이얼의 증가·감소마다 한 번 재생. 초기값 설정과 초기화는 무음이다. 일반 버튼 클릭음은 억제한다. | `PuzzleKeypad.Increase`, `Decrease` |
| `BoxOpen` | `CH01_SFX_BoxOpen` | 보물상자의 정답 코드가 맞고 실제 퍼즐 완료가 성공했을 때 한 번 재생한다. 공통 퍼즐 완료에서는 재생하지 않는다. | `TreasureChestPuzzlePopup.CheckAnswer` |
| `ItemPlaced` | `CH01_SFX_Item_Place` | 조각의 올바른 드롭, 문 손잡이 설치, 오르골 손잡이 연결이 성공했을 때 한 번 재생. 초기 배치·저장 복원·같은 드롭의 중복 호출은 무음이다. | `PlacementPuzzlePopup.HandleDrop`, `DoorPuzzlePopup.InstallDoorknob`, `WinderPuzzlePopup.TryConnectHandle` |
| `GlassClean` | `CH01_SFX_Glass_Clean` | 올바른 손수건과 얼룩의 사용이 승인된 뒤 사용 애니메이션 동안 반복 재생. 청소와 동일한 종료 조건을 적용한다. 즉시 사용은 성공 시 한 번 재생한다. | `MirrorStainTarget`, `PuzzleItemUseController` |
| `MusicBoxMiss` | `CH01_SFX_Wrong` | 판정 범위를 벗어난 오르골 입력마다 한 번 재생. 입력 없이 지나간 노트의 자동 미스는 이 소리를 재생하지 않는다. | `MusicBoxPuzzlePopup.TryHitNote` |
| `MusicBoxSpringDrop` | `CH01_SFX_Spring_Drop` | 재생 중이고 실수 제한 이상인 상태에서 실제 실패 종료가 발생했을 때 한 번 재생. 사용자 닫기와 이미 정지한 상태의 중복 호출은 무음이다. | `MusicBoxPuzzlePopup.FailPuzzle` |
| `FabricCut` | `CH01_SFX_Scissor` | 허용된 절단 경로를 앞으로 진행한 스트로크에서 재생. 0.15초 간격으로 제한하며 가위 두 클립 중 하나를 선택한다. 정지·역행은 무음이다. | `RepairCutTarget.AdvanceAlongPath` |
| `ToolUse` | `CH01_SFX_Tool` | 사다리 나사 조임과 문 손잡이 수리의 실제 도구 사용이 승인됐을 때 한 번 재생한다. | `LadderScrewTarget.UseItem`, `DoorPuzzlePopup.TryRepairPoint` |
| `PuzzleFail` | `CH01_SFX_Fail` | 절단 경로 이탈·미완료 놓기 등 실제 절단 실패마다 한 번 재생. 이미 완료한 대상의 중복 실패는 무음이다. | `RepairPuzzlePopup.FailCut` |

청소는 현재 구현된 클릭 → 도구 사용 애니메이션 → 먼지·얼룩 제거 흐름에 연결했다. 드래그 마찰이나 포인터를 계속 누르는 청소 동작은 현재 구현돼 있지 않다.

시트의 스프링 이탈 조건은 실수 3회다. 기존 오르골은 곡 종료 시 누적 실수와 `maxMistakes`를 비교해 실패를 판단하므로, 그 실제 실패 종료에 소리를 연결했다. 세 번째 실수 직후에 게임을 중단하도록 판정 시점을 바꾸지는 않았다.

## UI: 연결된 8종

| SoundId | 시트 키 | 발생 시점·수명 | 연결 주체 |
| --- | --- | --- | --- |
| `UiSliderDecrease` | `TITLE_SFX_UiButton_ScrollDown` | 설정 슬라이더 값 감소 또는 가방의 아래 행 이동 시 한 번 재생. 초기화·목록 갱신·범위 끝의 변경 없는 입력은 무음이다. | `SettingSliderOption.HandleSliderValueChanged`, `ScrollRectRowSnap` |
| `UiSliderIncrease` | `TITLE_SFX_UiButton_ScrollUp` | 설정 슬라이더 값 증가 또는 가방의 위 행 이동 시 한 번 재생한다. | `SettingSliderOption.HandleSliderValueChanged`, `ScrollRectRowSnap` |
| `UiObjectClick` | `CH01_SFX_Object_Click` | 범위 내 유효한 월드 포인터 상호작용, 허용된 퍼즐 조각 드래그 시작, 퍼즐 인벤토리 아이템 선택마다 한 번 재생한다. | `PointerInteractionController.TryPointerInteract`, `PlacementPuzzlePopup.BeginDrag`, `PuzzleInventoryIndexItem.OnPointerClick` |
| `UiSelect` | `TITLE_SFX_UiButton_Hover` | 활성 버튼의 호버·선택에 재생. 공통 버튼은 런타임에 연결하고 기존 타이틀 선택 경로의 중복 재생을 억제한다. | `UIButtonSound`, `UITitleScene` |
| `UiConfirm` | `TITLE_SFX_UiButton_Click` | 일반 버튼의 유효한 클릭에 한 번 재생. 숫자 다이얼·슬라이더·대사 넘김·종이 닫기처럼 자체 소리가 있는 버튼은 공통 클릭음을 억제한다. | `UIBase`, `UIButtonSound`, 각 버튼 바인딩 |
| `UiDialogueAdvance` | `CH01_SFX_Text_Skip` | 사용자 대사 넘김 입력으로 타이핑을 완료하거나 다음 줄을 진행할 때 재생. 자동 진행·대사가 없는 입력은 무음이다. | `DialogueManager.Advance` |
| `UiPaperClose` | `CH01_SFX_Paper_Close` | 튜토리얼 안내 종이의 닫기 동작이 시작될 때 한 번 재생한다. | `TutorialPopupView.BeginClose`, `ChapterOneTutorialPresenter.CloseTutorial` |
| `UiPaperOpen` | `CH01_SFX_Paper_Open` | 튜토리얼 안내 종이를 표시할 때 한 번 재생한다. | `TutorialPopupView.Present`, `ChapterOneTutorialPresenter` |

종이 소리는 안내 종이에만 적용한다. 앨범과 모든 퍼즐 팝업을 종이로 취급하지 않는다. 기존 `UiCancel`은 동일 클릭 클립을 사용하는 기존 ID이며 시트의 독립 29종에 추가로 세지 않는다.

## 아직 연결할 동작이 없는 3종

| SoundId | 준비된 음원 | 연결하지 않은 이유 |
| --- | --- | --- |
| `DoorOpen` | `CH01_SFX_DoorOpen` | 실제 문 열림 이동·애니메이션 이벤트가 구현돼 있지 않다. 손잡이 수리 완료를 문 열림으로 간주하지 않는다. |
| `DoorClose` | `CH01_SFX_DoorClose` | 실제 문 닫힘 이동·애니메이션 이벤트가 구현돼 있지 않다. 팝업 닫기에 대신 재생하지 않는다. |
| `UiHintCheck` | `CH01_SFX_Hint_Check` | 시트의 힌트 체크리스트 자동 체크 기능이 구현돼 있지 않다. 일반 튜토리얼 확인 버튼에 대신 재생하지 않는다. |

챕터2 시트는 실제 음원 파일명이 없는 제작 예정 항목이다. 이번 연결 대상은 파일과 ID가 등록된 오프닝·챕터1의 29종이다. 챕터2 전용 이벤트·음원은 실제 파일과 발생 동작이 정해진 뒤 추가한다.

## 반복음과 출력 정책

- 지속 동작은 `AudioManager.PlayLoop(SoundId, followTarget)`의 반환 핸들을 보관하고 종료 시 `Dispose()`한다. 각 호출자는 정지 후 필드를 비워 다음 동작을 재생할 수 있게 한다.
- 반복 재생 소스는 재생 중 풀에서 예약되며 단발음이 덮어쓰지 않는다. 글로벌 일시정지 동안 소스와 예약을 유지한 채 `Pause()`하고 재개 시 `UnPause()`한다.
- 대상 추적 소스는 대상이 사라지거나 비활성화되면 정지한다. AudioManager 비활성화 시 남은 반복음을 모두 해제한다.
- 일반 단발음은 `Play`·`PlayAt`, 지속 BGM은 `PlayBgm`, 리듬 음악은 기존 DSP 예약 경로를 사용한다.
- 관리되는 음원은 Mixer에서 Master·채널 사용자 볼륨을 적용한다. AudioSource는 음원 Gain과 연출 페이드만 적용하며 사용자 볼륨을 중복 곱하지 않는다.
- 기존 `MotionAudioController`의 직접 AudioSource도 SFX 그룹에 연결한다. 영상은 `Cinematic → Master` 경로를 유지한다.

## 검증

Unity 컴파일 및 아래 검증이 통과했다. Console 오류는 없으며, 의도한 절단 실패 검증에서 경고 1건이 발생했다.

| 검증 | 통과 항목 | 범위 |
| --- | ---: | --- |
| AudioManager NUnit 회귀 | 27개 케이스 | 기존 사용자 볼륨·풀·SceneMusic 요청과 신규 반복 소스 예약·해제, 대상 제거, 매니저 비활성화, 기존 Source 연결 |
| 실제 UI·대화 런타임 | 90개 확인 | 포인터·키보드 클릭, 중복 억제, 실제 슬라이더 프리팹 초기화·방향·경계, 실제 대화 타이핑·넘김, 실제 조작 안내 종이 |
| 퍼즐 런타임 | 41개 확인 | 승인된 커튼·청소·다이얼·상자·배치·도구·절단·오르골 이벤트, 중복·복원 무음, 반복음 취소·비활성화 |
| 월드·플레이어 런타임 | 28개 확인 | 실제 Lolo 프리팹의 발 주기와 접지, 상자 변위·정지·해제, 기존 Motion Audio의 Mixer·Gain 보존 |
| 획득·초기 씬·반복음 | 9개 확인 | 성공한 아이템 획득, 최대 스택·제거 무음, 직접 챕터 시작 BGM, 일시정지 예약·재개·대상 추적·해제 |

NUnit 케이스는 Play 모드에서 직접 실행했고 전체 Unity 테스트 러너의 씬 준비 과정은 사용하지 않았다. 런타임 검증은 임시 오브젝트·분리된 서비스와 실제 프리팹을 사용했다. 검증 후 전역 서비스, Mixer 파라미터와 기타 변경한 상태를 복구하고 임시 오브젝트를 정리했다. 실제 플레이 동선 전체의 청감·음량 조정은 별도 확인이 필요하다.
