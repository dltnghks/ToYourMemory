# 플레이어 컴포넌트 구조

## 역할과 설정 위치

| 역할 | 컴포넌트 | 설정 위치 |
| --- | --- | --- |
| 입력 수신 | `PlayerInput`, `StarterAssetsInputs` | `PlayerInput`의 Player 액션 맵. `SendMessages`로 `OnMove`, `OnLook`, `OnJump`, `OnSprint`를 호출한다. |
| 이동·점프·접지 | `ThirdPersonController`, `CharacterController` | 속도, 가속, 회전, 점프, 중력과 점프 보조는 `PlayerMovementProfile`에서 설정한다. 충돌 캡슐과 계단 높이는 `CharacterController`에서 설정한다. |
| 행동 상태 | `PlayerStateController` | 이동·점프 기본 상태와 잡기 등 행동 상태, 연출 잠금 상태를 조합한다. |
| 상호작용 | `PointerInteractionController`, `ForwardInteractionController` | 마우스 대상 선택과 전방 잡기·밀기 처리를 담당한다. |
| 로로 카메라 | `ThirdPersonCameraController` | 회전, 줌, 장애물 회피와 가림 처리를 담당한다. |
| 로봇 카메라 | `QuarterViewCameraController` | Inspector의 `Target`을 직접 참조하여 고정 쿼터뷰를 적용한다. |
| 로로 애니메이션 | 모델의 `LoloAnimationController` | 걷기·앉기·밀기와 발소리를 담당한다. |
| 로봇 애니메이션 | `StarterAssetsAnimationController` | 이동 컨트롤러의 상태를 Animator의 `Speed`, `MotionSpeed`, `Grounded`, `Jump`, `FreeFall`에 전달하고 발소리·착지 이벤트를 수신한다. |
| 리스폰 | `RespawnPlayer` | `Y Threshold` 아래로 떨어지면 시작 위치와 Y축 90도 방향으로 복귀하고 수직 속도·점프 상태를 초기화한다. |
| 이동 효과 | `MovementDustVfx` | 로로의 이동 먼지 효과를 담당한다. |

## 이동 프로필

- 로로와 챕터 1·2 플레이어: `Assets/08.ScriptableObjects/Core/Player/PlayerLoloMovementProfile.asset`
- 로봇: `Assets/08.ScriptableObjects/Core/Player/PlayerMovementProfile.asset`
- 이동 테스트 씬의 프로필 override는 유지한다.

`ThirdPersonController`에는 프로필과 중복되는 이동 설정을 두지 않는다. 카메라 Transform 회전과 Animator 제어는 각각 전용 컴포넌트가 처리한다.

## 세바스찬 대화 카메라 구도

`CH01_Player`의 `CameraPresentationDirector > Sebastian Dialogue Camera`에서 설정한다.

- `Dialogue Camera Pose`: 직접 배치한 원근 Camera 또는 Transform을 연결한다. 지정하면 플레이어 거리에 따른 자동 구도 대신 이 위치와 회전을 사용한다. Camera 컴포넌트가 있으면 해당 Camera의 Field of View도 사용한다.
- 기본 연결은 `CH01_Player/DialogueCamera`이다. 이 오브젝트를 이동·회전하고 Camera의 Field of View를 조정한다. Scene View에서 구도를 잡고 Align With View를 사용할 수도 있다. Camera 컴포넌트는 꺼둔다. 실제 화면은 기존 게임 카메라가 렌더링한다.
- `Dialogue Focus Target`: 필요할 때만 바라볼 Transform을 지정한다. 비워두면 `Dialogue Camera Pose`의 회전 방향을 사용한다. 지정하면 위치는 Pose에서, 바라보는 방향은 Target에서 결정한다.
- `Dialogue Field Of View`: Camera 컴포넌트 없는 Transform을 사용하거나 Pose를 비웠을 때 적용된다. Pose를 비우면 기존 세바스찬·플레이어 상대 위치 기반 자동 구도를 사용한다.

구도는 지정된 대화 그룹의 씬 세션 첫 실행에 적용되며, 기존 진입·복귀 시간과 장애물 회피를 유지한다. 재시도 시 이미 본 대화 그룹은 구도를 다시 실행하지 않는 기존 규칙도 유지한다.

2026-11-13: Unity 6000.4.2f1 컴파일 오류 없음. `CameraPresentationTests` 36개가 Edit Mode에서 통과했다. 직접 지정한 위치·회전(roll 포함)과 83° FOV, 별도 Target, 피사체 사이의 벽 회피와 기존 중단·복귀를 확인했다. `CH01_Player` 원본과 현재 씬 인스턴스의 Camera 연결·비활성 상태도 확인했다. 실제 대화 플레이 및 새 구도의 시각 검수는 수행하지 않았으며 씬을 저장하지 않았다. 기본 카메라는 기존 자동 구도를 초기값으로 배치했으므로 최종 구도는 Scene View에서 조정한다.

이후 사용자가 조정한 최종 위치·회전은 `Chap_01.unity`의 `CH01_Player/DialogueCamera` 인스턴스 override로 저장했다. 프리팹 원본에는 초기 구도를 유지한다.

`PlayerInput`에서 사용하지 않던 UnityEvent 연결과 `RespawnPlayer`의 미사용 카메라 참조·복귀 옵션을 제거했다. 입력은 기존 `SendMessages` 방식을 유지한다.

`CapsuleCollider`는 유지한다. 제거하려면 벽·계단·박스 밀기·트리거 진입을 별도로 비교 검증한다.

## 정리 후 검증

| 테스트 | 통과 |
| --- | --- |
| `PlayerGroundingTests` | 16 |
| `LoloAnimationTests` | 5 |
| `CameraCollisionTests` | 15 |
| `CameraPresentationTests` | 33 |
| `PlayerControllerPlaybackTests` | 2 |

실행 테스트는 두 기본 플레이어 프리팹을 생성하여 이동·점프·착지·리스폰, 애니메이션 연결과 카메라 설정을 확인한다. 테스트 실행 시 별도의 빈 씬을 사용했으며 원래 열려 있던 `Chap_01` 씬으로 복구했다. 대상 플랫폼의 플레이어 빌드는 실행하지 않았다.
