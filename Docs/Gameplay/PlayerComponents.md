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
