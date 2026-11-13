# 로로 앉기·밀기·당기기 애니메이션

대상은 `Assets/04.Prefabs/Common/PlayerLolo.prefab`이다. `Character/Lolo_Animation`의 `LoloAnimationController`가 부모의 이동 입력·접지·물체 상호작용을 관찰하고 기존 `Lolo_Controller`에 상태를 전달한다. 기존 발소리 설정도 유지한다.

| 동작 | 조건 | 클립 동작 |
|---|---|---|
| 앉기 | 접지 상태에서 이동·시점·점프·잡기 등의 동작 없이 5초 경과 | `Armature\|Sit`을 한 번 재생하고 마지막 자세 유지 |
| 밀기·당기기 | `ForwardInteractionController`가 잡은 물체에 이동 요청을 전달하는 동안 | `Armature\|Push` 반복 재생 |
| 걷기·대기 | 이동·밀기·앉기 상태 변경 시 | 기존 `Armature\|Walk`, `Armature\|Idle` 반복 재생 |

`Idle Sit Delay Seconds` 기본값은 5초이며 프리팹 Inspector에서 조정할 수 있다. 대기 시간은 게임 진행 시간을 사용한다. 대사·퍼즐·팝업·일시정지·리스폰 중에는 대기 시간을 초기화한다. 이동·점프·잡기 등 동작을 시작하면 앉기를 해제한다. 물체를 잡고 정지해 있으면 Push 클립을 재생하지 않는다. 잡기 중에는 앞뒤·좌우·대각선 이동을 허용하며, 이동 방향에 관계없이 같은 Push 클립을 사용한다.

Animator Bool은 `iswalking`, `issitting`, `ispushing`이다. Any State 전환은 밀기를 우선하며 자기 자신으로 전환하지 않는다. 앉기·밀기 진입과 대기·걷기 복귀 전환 모두 Ordered Interruption을 사용해 같은 전환이 매 프레임 재시작되는 것을 막는다. 동작 해제 시 대기 또는 걷기로 돌아간다. Root Motion은 기존과 같이 사용하지 않으며 물리 이동은 공통 `MovementMotor`가 담당한다.

FBX 가져오기 설정에서 Idle·Walk·Push의 Loop Time과 Loop Pose를 켰다. Sit은 서 있는 자세에서 앉는 동작이므로 반복하지 않는다. 변경은 Unity 편집기 API를 통해 프리팹·Animator·ModelImporter에 저장했다.

## 검증

`LoloAnimationTests`는 실제 Animator와 FBX를 이용해 앉기·밀기 전환의 반복 중단 여부, 이동 시 걷기 복귀, 밀기 우선순위와 해제 시 대기·걷기 복귀를 검사한다. 실제 프리팹 Play Mode 검사는 5초 경계, 앉은 자세 유지, 이동·점프에 따른 해제, 박스 밀기·당기기·옆 방향 입력·일시정지·퍼즐 상태를 확인한다.

2026-10-05: 앉기·밀기 복귀 전환이 매 프레임 재시작돼 진행률 0에 머무는 문제를 재현했다. 네 복귀 전환의 Ordered Interruption을 켠 뒤 약 0.2초 만에 걷기로 전환이 완료되는 것을 확인했다. `LoloAnimationTests` 5개가 모두 통과했다. Chapter 1 Play Mode에서는 시작 대사가 앉기 타이머를 막으므로 대사를 종료한 뒤 확인했다. 5초 후 앉기 상태에 도달했고, 0.6초 이동 입력 동안 약 0.27m 이동하며 앉기를 해제하고 걷기 상태에 진입했다.

당기기도 Push 클립을 사용하도록 변경한 뒤 격리된 로로 프리팹에서 당기기·물체 이동 신호를 주어 Push 상태 진입을 확인했다. 잡은 채 정지하면 Push를 사용하지 않고, 놓으면 Idle로 복귀한다.

## 잡기 중 전방향 이동

`ForwardInteractionController`는 이동 입력의 월드 방향을 그대로 물체에 전달한다.
플레이어에는 잡기 속도 배율과 회전 잠금을 적용하고 이동 축 제한은 적용하지 않는다.
잡는 순간의 바라보는 방향과 이동 기준 카메라 yaw는 기존처럼 유지한다.
`Move Axis Input Threshold`는 뒤쪽 입력을 Pull 상태로 구분하는 기준으로 사용하며,
좌우 이동을 차단하지 않는다. 좌우 이동은 Push 상태로 표시한다.
행동 상태와 디버그 정보는 이동 방향을 결정한 뒤 갱신한다.

물체의 이동 요청은 다음 방향·정지·해제 명령까지 유지한다. 한 화면 프레임 사이에
여러 물리 스텝이 실행되어도 동일한 입력을 적용하며, 입력이 없거나 조작이 차단되면
상호작용 컨트롤러가 0 방향을 보내 요청을 지운다.

대상 탐색·잡기 유지·해제 조건은 유지한다. 실제 이동·충돌·접지·StepUp은 플레이어와
잡힌 물체의 공통 `MovementMotor`가 처리한다. 구조와 설정은 [플레이어 컴포넌트 구조](PlayerComponents.md#공통-모터와-stepup)를 참고한다.

2026-11-13 검증: 변경 전에는 오른쪽 잡기 입력에서 플레이어 변위가 0인 것을 재현했다.
30 FPS에서는 물체 이동 요청을 매 FixedUpdate마다 지우는 기존 주기 차이가 드러나,
위의 요청 유지·명시적 정지 처리로 보완했다. 최종 코드는 실제 Play Mode에서
Box01(30 FPS)과 Box02(120 FPS) 시나리오가 모두 통과했다. 각 8방향, 총 16개의
방향별 플레이어·물체 변위와 방향, 회전 잠금, Push/Pull 상태를 확인했다.
정지·컷신 차단·해제·재잡기·비활성화 후 자유 이동 단언도 모두 통과했다.

Unity 테스트 러너의 대기 정보·내부 오류와 저장되지 않은 씬 변경을 피하기 위해,
최종 검증은 `GrabDirectionPlaybackTests`의 동일한 IEnumerator·NUnit 단언을 현재
Play Mode의 프레임마다 직접 실행했다. 이미 Play Mode이므로 EnterPlayMode 지시만
건너뛰었다. 이는 표준 Test Runner의 NUnit 결과가 아닌 런타임 진단 결과이며,
최종 결과는 `Artifacts/Diagnostics/movement-motor-2026-11-13/playback-results.json`과
러그 횡단 회귀 결과에 남긴다. 씬 파일은 저장하지 않았으며 검증용 인스턴스를 제거하고
Play를 종료해 원래 미저장 Edit 씬 상태를 보존했다.
런타임·테스트 소스는 `dotnet build Assembly-CSharp-Editor.csproj --no-restore`
컴파일에서도 오류 0개로 통과했다. 경고는 기존 소스에서 발생했다.

`GrabDirectionPlaybackTests`는 실제 CH01_Player와 Box01(30 FPS), Box02(120 FPS)를
평지에 생성하고 프로그램 입력으로 8방향 실제 변위·회전 잠금·행동 상태·정지·컷신 차단·
해제·재잡기·비활성화 후 자유 이동을 검사한다. 결과는 `Temp/GrabDirectionValidation`에
남기며 실제 키보드·게임패드 장치 입력 및 대상 플랫폼 빌드는 별도 확인 범위다.

## 새 게임의 시작 연출

`CH01_Player`의 `PlayerLolo/Character`에 `ChapterOpeningPresentation`을 연결했다. SceneFlowManager가 `NewGame`으로 다락방을 로드할 때만 실행한다. 기존 인트로 동영상 이후, 씬 준비와 플레이어 접지가 끝난 검정 화면에서 앉은 마지막 자세를 준비하고 화면을 연다. 0.65초 앉아 있기 → 기존 Sit 클립을 1→0으로 약 1.208초 역샘플링 → 1.35초 동안 원래 커튼 구도로 카메라 회전 순서다. 전용 일어서기 자산이나 Animator 상태를 추가하지 않았다.

`LoloAnimationController.BeginOpening`, `SetOpeningPose`, `EndOpening`이 연출 중의 자세를 소유한다. LateUpdate의 일반 대기·이동 조건보다 먼저 Sit 포즈를 샘플링하므로 Cutscene 상태에서도 자세가 유지된다. 전체 Animator 속도와 Root Motion은 바꾸지 않는다. 종료·취소·비활성화 시 Idle, 대기 타이머와 발소리 위상을 복원한다.

시작 시 카메라 yaw는 기존 구도보다 140도 앞쪽이며 초점은 일시적으로 0.18 낮춘다. 회전하면서 원래 pitch/yaw/거리와 초점 로컬 위치로 돌아오고 플레이어 방향은 바꾸지 않는다. 연출 동안 SceneFlow의 Cutscene/IsLoading 상태를 유지하고, 끝난 뒤 기존 `ch01.mailo_room.wakeup` 대화와 후속 튜토리얼을 이어간다. 불러오기·재방문·일반 Editor 씬 직접 실행에서는 자동 재생하지 않는다. 저장 스키마나 별도 재생 이력은 추가하지 않는다.
