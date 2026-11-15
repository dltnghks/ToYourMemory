# 플레이 테스트 로그

Development Build인 Player에서만 플레이 세션을 수집한다. Unity Editor의 Play에서는 수집하지 않으며, 일반 배포 빌드에서는 수집기를 제외한다. 별도 씬·프리팹 배치는 필요 없다. 로컬 JSONL 원본을 유지하면서 설정된 Google Apps Script 웹앱으로 배치 전송한다. [Google Sheets 연결 방법](PlaytestGoogleSheetsSetup.md)을 따른다.

Development Player는 시작 시 `Debug.developerConsoleEnabled`와 `Debug.developerConsoleVisible`을 false로 설정해 게임 화면의 기본 Development Console을 숨긴다. `Debug.unityLogger`·Player.log·진단 콜백·JSONL 수집·시트 전송은 유지한다. 이 설정은 `--disable-playtest-log`와 독립적으로 적용하며 Editor Console에는 적용하지 않는다. 기존 실행 파일에는 소급되지 않으므로 새 Development Build가 필요하다.

## 확인 방법

1. Development Build를 실행한다. Editor Play에서는 새 로그가 생기지 않는다.
2. Console의 `[PlaytestLog] Recording:` 메시지에서 파일 경로를 확인한다.
3. `ToYourMemory > Testing > Playtest Logs > Open Folder`로 폴더를 연다.
4. 시트에서는 `Events`와 `Sessions`를 확인한다. Editor의 Add Marker 메뉴는 제거했으며 `test_marker`는 Development Player의 커스텀 테스트 코드에서 사용할 수 있다.
5. 테스트 종료 후 해당 `.jsonl` 파일을 전달한다. 파일 한 줄이 이벤트 하나이며 UTF-8로 저장한다.

저장 위치: `Application.persistentDataPath/PlaytestLogs/YYYYMMDD_HHMMSS_<sessionId>.jsonl`.
파일 이름과 `utcTime`은 UTC이며, `elapsedSeconds`는 세션 시작부터의 실제 경과 시간이다. 게임의 `Time.timeScale`에 영향을 받지 않는다. 빌드 실행 인자 `--disable-playtest-log`로 수집을 비활성화할 수 있다. 기존 Editor 파일과 Development 여부가 없는 과거 파일은 업로드에서 제외한다.

구글 시트에 수신된 로그의 시각화는 [로컬 HTML 대시보드](PlaytestDashboard.md)를 사용한다. 웹앱 API 주소만으로 공개 조회해 세션·퍼즐·실패·오류를 확인한다. 읽기 키는 사용하지 않으며 게임 로그 업로드 토큰 인증은 유지한다. 기존 키 인증 서버는 새 합본 Code.gs로 배포를 업데이트해야 한다. 이후 화면을 수정할 때는 HTML만 갱신하며 Apps Script 재배포는 필요 없다. Events CSV도 지원한다.

## 수집 항목

| 구분 | 이벤트 | 기록 및 용도 |
| --- | --- | --- |
| 실행 환경 | `session_start`, `session_end`, `application_quit` | 임의 세션 ID, 앱·Unity 버전, 빌드 GUID, 플랫폼·OS·GPU·메모리·화질·해상도. 정상 종료 여부 확인 |
| 창 상태 | `application_focus`, `application_pause` | 비활성 창·앱 일시 정지 구간 구분 |
| 씬·챕터 | `scene_loaded`, `scene_enter`, `chapter_load_requested`, `chapter_completed`, `game_state` | 이전·다음 씬, 챕터 ID, Playing/Puzzle/Paused 등의 상태 전환 |
| 월드 클릭 | `world_click` | 클릭 대상 계층 경로, 거리, `dispatched`/`blocked`/`ignored`, 거리 초과·UI 가림·대상 없음·입력 상태 제한 구분 |
| 상호작용 | `interaction_feedback`, `flow_interaction` | 게임에서 보여 준 피드백 메시지와 실제 플로우 상호작용. 기존 InteractionBlockedEvent는 저장 완료 알림에도 사용되므로 메시지만으로 실패 횟수를 세지 않음. 실제 차단은 클릭·퍼즐 진입·아이템 사용 결과로 판단 |
| 퍼즐 진입 | `puzzle_open`, `puzzle_close`, `puzzle_open_rejected` | 퍼즐 ID, 진입 횟수, 열려 있던 시간, 현재 상태. 미해결 이탈과 재진입, 진입 차단 파악 |
| 퍼즐 진행·보상 | `puzzle_state`, `puzzle_rewarded`, `puzzle_reward_rejected`, `puzzle_reset`, `puzzle_milestone` | 상태 전환, 보상 지급·거절, 초기화, 첫 시도 등 마일스톤. 해결과 아이템 획득 사이에 멈췄는지 확인 |
| 조각 배치 | `placement_drag`, `placement_drop` | 조각 ID·슬롯 ID, 배치 수락·거절, 순서/아이템 선택에 의한 드래그 제한, 슬롯 불일치·점유·미배치 드롭 |
| 비밀번호 | `keypad_input` | 사용자가 올림·내림을 누른 자릿수 오브젝트와 변경 값. 초기화나 저장 복원은 사용자 입력으로 기록하지 않음. 별도의 정답 제출 버튼이 없는 구조이므로 변경마다 오답 횟수를 세지 않음 |
| 리듬 | `rhythm_started`, `rhythm_judgement`, `rhythm_failed` | 노트 수, 성공·타이밍 실패·놓침, 판정 오프셋(초), 노트 시간, 실패 시 실수 수 |
| 수선 | `repair_cut`, `repair_sew` | 의상 부위 ID, 원단 종류, 자르기 실패 원인, 자르기·바느질 완료 |
| 인벤토리 | `inventory_snapshot`, `inventory_snapshot_item`, `item_acquired`, `item_quantity`, `inventory_cleared` | 수집 시작/불러오기 시 보유 아이템과 수량, 획득 출처, 수량 증감 후 절대값, 전체 비우기 |
| 아이템 사용 | `world_item_use`, `puzzle_item_selected`, `puzzle_item_use_started`, `puzzle_item_use` | 월드 사용 요청 처리 여부, 도구 선택, 대상 경로, 사용 성공·실패·취소·아이템 소비 실패. `handled`는 수신자가 요청을 처리했다는 뜻이며 설치 등의 결과는 플래그·수량·퍼즐 상태로 함께 확인 |
| 진행 안내 | `flow_flag`, `hint_check_presented`, `tutorial_completed`, `dialogue_started`, `dialogue_ended`, `album_acquired` | 사다리 설치 등의 플래그, 힌트 체크 표시, 튜토리얼 완료, 대화 그룹·종료 사유, 앨범 획득 ID |
| UI | `popup_open`, `popup_close` | 팝업 종류, 스택 깊이, 반복 진입·닫기 |
| 영상 | `video_prepare`, `video_started`, `video_completed`, `video_skipped`, `video_failed`, `video_closed` | 클립명, 준비·첫 화면 표시·완주·스킵·재생 오류 구분. 영상 관련 `durationSeconds`는 영상 재생 위치(초). 시간 초과·정지는 `diagnostic`도 함께 확인 |
| 저장 | `save_operation_started`, `save_operation`, `session_restored` | 저장/불러오기 구분, 슬롯, 성공·실패·거절·중단, 실패 메시지, 백업 사용, 실제 작업 시간 |
| 오류 | `diagnostic` | Unity Warning/Error/Exception/Assert의 메시지·스택. 일반 Debug.Log는 파일에 복제하지 않음 |
| 성능·위치 | `performance_sample` | 10초 구간의 프레임 수·평균 FPS·최장 프레임 시간·50ms 이상 프레임 수·관리 힙 사용량. 매 이벤트의 플레이어 좌표와 함께 정체 지점 파악 |
| 개발 도구 | `development_clear`, `test_marker` | 시크릿 클리어 요청·결과, 수동 테스트 표시. 시크릿 사용 후 이벤트는 `usedDevelopmentClear=true`로 구분 |

## 공통 필드와 해석

- `schemaVersion`, `sessionId`, `sequence`: 형식 버전, 파일별 세션 ID, 이벤트 순서.
- `utcTime`, `elapsedSeconds`, `frame`: 기록 시각과 세션 경과 시간, Unity 프레임 번호. 스레드에서 발생한 오류의 UTC 시각은 발생 시점이며 나머지 문맥은 메인 스레드에서 기록할 때의 값이다.
- `scene`, `gameState`, `popup`, `puzzleId`: 이벤트 당시 활성 씬·게임 상태·맨 위 팝업·현재 퍼즐. 명시된 퍼즐 ID가 있으면 그 값을 사용한다.
- `source`, `targetId`, `itemId`: 오브젝트 계층 경로, 콘텐츠 대상 ID, 아이템 ID.
- `result`, `reason`, `value`, `quantity`, `durationSeconds`, `distance`: 이벤트별 결과와 추가 데이터. 값의 뜻은 위 표를 따른다. 시간/거리를 기록하지 않으면 기본값은 -1이다.
- `hasPlayerPosition`, `playerPosition`: 현재 씬에서 로로의 ThirdPersonController를 찾았을 때의 월드 좌표. 없으면 `hasPlayerPosition=false`다.
- `puzzle_open.quantity`는 해당 세션의 진입 횟수다. `puzzle_close.durationSeconds`는 이번 체류 시간이며 `value`는 누적 체류 시간(초)이다. 앱 비활성 시간도 포함하는 실제 체류 시간으로, 순수 입력 시간과 같지 않다.
- `rhythm_judgement.durationSeconds`는 판정 오프셋이므로 조기 입력은 음수일 수 있다. `value=no_nearby_note`이면 비교할 노트가 없었다.
- `item_quantity.quantity`는 변경 후 수량이며 `item_acquired.quantity`는 이번에 획득한 수량이다. 감소 원인은 주변의 아이템 사용·요구 조건·플래그 이벤트와 함께 확인한다.
- 미해결 이탈은 `puzzle_close.reason=left_unsolved`다. 퍼즐의 `Solved`·`Completed`·`Rewarded`를 구분하므로 완료 시점과 실제 보상 획득을 혼동하지 않는다.
- 시크릿 클리어를 사용한 세션은 일반 플레이의 해결 시간·실패율 통계에서 제외하거나 별도 집계한다.

## 성능과 장애 처리

이벤트 발생 시에만 기록하고 프레임별 입력·마우스 호버·이동 좌표 로그는 수집하지 않는다. 성능 표본은 전경 상태에서 계산하며 비활성/일시 정지 여부를 함께 기록한다. 수집 시작과 창 상태 변경 직후의 첫 표본에는 초기 프레임 지연이 포함될 수 있다. 관리 힙 값은 전체 프로세스나 GPU 메모리를 뜻하지 않는다.

파일은 2초마다, 앱 일시 정지와 종료 시 flush한다. 갑작스러운 강제 종료에서는 마지막 버퍼가 유실될 수 있으며 `session_end`가 없다고 곧바로 충돌로 확정하지 않는다. 강제 종료·쓰기 오류로 마지막 줄이 불완전하다면 해당 줄을 제외하고 읽는다. 실행 중 파일을 읽는 도구는 파일 공유 모드 ReadWrite를 허용해야 한다. 각 세션 파일은 32MiB로 제한하고 초과 시 수집을 중단한다. 기존 로그는 자동 삭제하지 않는다.

Development Player의 게임 내 종료 버튼은 수집을 먼저 마감하고 마지막 이벤트까지 저장한 뒤, 남은 배치를 즉시 전송한다. 모든 수신 확인과 체크포인트 저장이 끝나야 자동 종료하며, 실패하면 종료 팝업에서 재시도 또는 로그를 로컬에 보관한 채 바로 종료를 선택한다. 전송 진행이 30초간 없으면 실패 안내를 표시하며 배치를 정상 수신할 때마다 이 기준을 갱신한다. 창 닫기 등 직접 종료 요청은 기존의 최대 10초 전송 후 종료 방식을 유지한다. 대기 시간은 `Time.timeScale`과 무관하며, 강제 종료에는 이 절차를 적용할 수 없다.

스레드 오류는 최대 256개 대기열로 받고 메인 스레드에서 프레임당 최대 32개 처리한다. 추적 중인 메시지(최대 128종)의 반복은 최초 3회만 저장한다. `suppressedDiagnostics`와 `droppedDiagnostics`는 세션 누적 수이며 성능 표본과 세션 종료에 남긴다. 큰 메시지·스택 길이도 제한한다. 파일 생성·쓰기 실패는 게임 동작을 중단시키지 않고 Console에 한 번 알린다.

## 새 기능에 연결하기

고정 코드는 다음 세 클래스에 정의한 상수를 사용한다. 각 클래스는 `Assets/01.Scripts/Debug`에 있다.

| 클래스 | 관리 대상 | 예시 |
| --- | --- | --- |
| `PlaytestEventNames` | 이벤트명 | `PuzzleOpened = "puzzle_open"` |
| `PlaytestResults` | 고정 처리 결과 | `Success = "success"`, `Blocked = "blocked"` |
| `PlaytestReasons` | 고정 발생·실패 사유 | `OutOfRange = "out_of_range"` |

```csharp
PlaytestLog.Record(
    PlaytestEventNames.WorldClick,
    source,
    result: PlaytestResults.Blocked,
    reason: PlaytestReasons.OutOfRange,
    targetId: stableId);
```

새 이벤트나 고정 코드를 추가할 때는 해당 상수를 먼저 정의하고 호출부에서 참조한다. 수집기·업로드 큐 등에서 이벤트를 비교할 때도 같은 상수를 사용한다. 상수의 문자열 값은 저장 형식의 일부이므로 기존 값의 철자·대소문자를 유지한다. C# 멤버 이름을 변경해도 저장 문자열을 바꾸지 않으며, `nameof`나 enum의 `ToString()`으로 이벤트명을 대체하지 않는다. 이벤트명과 필드 의미를 이 문서에도 추가한다.

실제 오류 메시지·씬 이름·아이템 및 퍼즐 ID·소요 시간은 데이터이므로 그대로 전달한다. 기존 게임 enum에서 가져오던 상태값도 변환 규칙을 바꾸지 않는다. 콘텐츠 식별에는 기존 SO의 안정적인 ID를 우선하고 사용자 데이터나 정답을 새로 복제하지 않는다.

상수 클래스는 일반 빌드에서도 호출부의 참조를 해석할 수 있도록 전처리 조건 밖에 둔다. 로그 호출의 `Conditional` 속성과 실제 수집기의 Development Player 제한은 유지한다. 기존 테스트의 문자열 입력·예상값은 이전 JSONL 형식과 저장 값의 호환성을 검증하기 위해 유지한다.

퍼즐 팝업은 `PuzzlePopupBase`의 표시·닫기 생명주기로 체류를 기록하므로 상속 시 base 호출을 유지한다. 상태·획득 등의 기존 EventBus 이벤트는 수집기가 구독하며, 새 로그용으로 게임 상태를 다시 변경하지 않는다.

검증: `Assets/01.Scripts/Editor/PlaytestLogTests.cs`에서 JSONL, 순서, 크기 제한, 쓰기 실패, 문맥, 퍼즐 재진입, 스레드 대기열과 이벤트 매핑을 확인한다. 새 로그를 연결한 게임 기능의 기존 테스트와 실제 Play Mode 파일 생성도 별도로 확인한다.

### 2026-11-15 Development Console 숨김 검증

Unity 6000.4.2f1에서 재컴파일 오류 없음. `PlaytestLog` 필터의 Edit Mode 테스트 38/38 통과로 기존 기록·진단·업로드 큐·종료 흐름을 확인했다. Recorder 소스를 `DEVELOPMENT_BUILD`·`UNITY_STANDALONE_WIN`으로 별도 메모리 컴파일하여 Player 전용 콘솔 API 분기의 컴파일 성공을 확인했고, Editor 어셈블리에 숨김 초기화 메서드가 포함되지 않으며 `Debug.unityLogger.logEnabled=true`인 것을 확인했다. 원래 씬의 Play 정지·미저장 변경 없음 상태를 유지했다. 실제 Development Player의 오류 발생 화면·Player.log·시트 수신은 이번에 실행하지 않았으며 새 Development Build에서 확인한다. API 근거: [developerConsoleEnabled](https://docs.unity3d.com/6000.4/Documentation/ScriptReference/Debug-developerConsoleEnabled.html), [developerConsoleVisible](https://docs.unity3d.com/6000.4/Documentation/ScriptReference/Debug-developerConsoleVisible.html).
