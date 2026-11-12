# 로로 앉기·밀기·당기기 애니메이션

대상은 `Assets/04.Prefabs/Common/PlayerLolo.prefab`이다. `Character/Lolo_Animation`의 `LoloAnimationController`가 부모의 이동 입력·접지·물체 상호작용을 관찰하고 기존 `Lolo_Controller`에 상태를 전달한다. 기존 발소리 설정도 유지한다.

| 동작 | 조건 | 클립 동작 |
|---|---|---|
| 앉기 | 접지 상태에서 이동·시점·점프·잡기 등의 동작 없이 5초 경과 | `Armature\|Sit`을 한 번 재생하고 마지막 자세 유지 |
| 밀기·당기기 | `ForwardInteractionController`가 잡은 물체에 이동 요청을 전달하는 동안 | `Armature\|Push` 반복 재생 |
| 걷기·대기 | 이동·밀기·앉기 상태 변경 시 | 기존 `Armature\|Walk`, `Armature\|Idle` 반복 재생 |

`Idle Sit Delay Seconds` 기본값은 5초이며 프리팹 Inspector에서 조정할 수 있다. 대기 시간은 게임 진행 시간을 사용한다. 대사·퍼즐·팝업·일시정지·리스폰 중에는 대기 시간을 초기화한다. 이동·점프·잡기 등 동작을 시작하면 앉기를 해제한다. 물체를 잡고 정지해 있거나 입력 방향이 잡기 축과 맞지 않는 경우에는 Push 클립을 재생하지 않는다. 물체를 밀거나 당길 때 같은 Push 클립을 사용한다.

Animator Bool은 `iswalking`, `issitting`, `ispushing`이다. Any State 전환은 밀기를 우선하며 자기 자신으로 전환하지 않는다. 앉기·밀기 진입과 대기·걷기 복귀 전환 모두 Ordered Interruption을 사용해 같은 전환이 매 프레임 재시작되는 것을 막는다. 동작 해제 시 대기 또는 걷기로 돌아간다. Root Motion은 기존과 같이 사용하지 않으며 물리 이동은 CharacterController가 담당한다.

FBX 가져오기 설정에서 Idle·Walk·Push의 Loop Time과 Loop Pose를 켰다. Sit은 서 있는 자세에서 앉는 동작이므로 반복하지 않는다. 변경은 Unity 편집기 API를 통해 프리팹·Animator·ModelImporter에 저장했다.

## 검증

`LoloAnimationTests`는 실제 Animator와 FBX를 이용해 앉기·밀기 전환의 반복 중단 여부, 이동 시 걷기 복귀, 밀기 우선순위와 해제 시 대기·걷기 복귀를 검사한다. 실제 프리팹 Play Mode 검사는 5초 경계, 앉은 자세 유지, 이동·점프에 따른 해제, 박스 밀기·당기기·옆 방향 입력·일시정지·퍼즐 상태를 확인한다.

2026-10-05: 앉기·밀기 복귀 전환이 매 프레임 재시작돼 진행률 0에 머무는 문제를 재현했다. 네 복귀 전환의 Ordered Interruption을 켠 뒤 약 0.2초 만에 걷기로 전환이 완료되는 것을 확인했다. `LoloAnimationTests` 5개가 모두 통과했다. Chapter 1 Play Mode에서는 시작 대사가 앉기 타이머를 막으므로 대사를 종료한 뒤 확인했다. 5초 후 앉기 상태에 도달했고, 0.6초 이동 입력 동안 약 0.27m 이동하며 앉기를 해제하고 걷기 상태에 진입했다.

당기기도 Push 클립을 사용하도록 변경한 뒤 격리된 로로 프리팹에서 당기기·물체 이동 신호를 주어 Push 상태 진입을 확인했다. 잡은 채 정지하면 Push를 사용하지 않고, 놓으면 Idle로 복귀한다.

## 새 게임의 시작 연출

`CH01_Player`의 `PlayerLolo/Character`에 `ChapterOpeningPresentation`을 연결했다. SceneFlowManager가 `NewGame`으로 다락방을 로드할 때만 실행한다. 기존 인트로 동영상 이후, 씬 준비와 플레이어 접지가 끝난 검정 화면에서 앉은 마지막 자세를 준비하고 화면을 연다. 0.65초 앉아 있기 → 기존 Sit 클립을 1→0으로 약 1.208초 역샘플링 → 1.35초 동안 원래 커튼 구도로 카메라 회전 순서다. 전용 일어서기 자산이나 Animator 상태를 추가하지 않았다.

`LoloAnimationController.BeginOpening`, `SetOpeningPose`, `EndOpening`이 연출 중의 자세를 소유한다. LateUpdate의 일반 대기·이동 조건보다 먼저 Sit 포즈를 샘플링하므로 Cutscene 상태에서도 자세가 유지된다. 전체 Animator 속도와 Root Motion은 바꾸지 않는다. 종료·취소·비활성화 시 Idle, 대기 타이머와 발소리 위상을 복원한다.

시작 시 카메라 yaw는 기존 구도보다 140도 앞쪽이며 초점은 일시적으로 0.18 낮춘다. 회전하면서 원래 pitch/yaw/거리와 초점 로컬 위치로 돌아오고 플레이어 방향은 바꾸지 않는다. 연출 동안 SceneFlow의 Cutscene/IsLoading 상태를 유지하고, 끝난 뒤 기존 `ch01.mailo_room.wakeup` 대화와 후속 튜토리얼을 이어간다. 불러오기·재방문·일반 Editor 씬 직접 실행에서는 자동 재생하지 않는다. 저장 스키마나 별도 재생 이력은 추가하지 않는다.
