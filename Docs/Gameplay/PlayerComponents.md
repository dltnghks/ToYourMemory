# 플레이어 컴포넌트 구조

## 역할과 설정 위치

| 역할 | 컴포넌트 | 설정 위치 |
| --- | --- | --- |
| 입력 수신 | `PlayerInput`, `StarterAssetsInputs` | `PlayerInput`의 Player 액션 맵. `SendMessages`로 `OnMove`, `OnLook`, `OnJump`, `OnSprint`를 호출한다. |
| 입력 해석·점프 시점 | `ThirdPersonController` | 속도, 가속, 회전, 점프 버퍼·코요테·쿨다운을 `PlayerMovementProfile`에서 설정하고 `FixedUpdate`에서 모터를 한 번 호출한다. |
| 이동·충돌·접지·단차 | `MovementMotor` | 플레이어와 잡힌 물체의 공통 이동 경로. 플레이어 캡슐 형상·경사 한계는 기존 `CharacterController` 설정을 읽고 실제 충돌은 `CapsuleCollider`와 kinematic `Rigidbody`로 처리한다. |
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

## 공통 모터와 StepUp

플레이어는 시작할 때 `MovementMotor`를 준비하고 기존 `CharacterController`를 비활성화한다. 기존 컴포넌트와 저장 참조는 형상 설정·호환용으로 남으며 `CharacterController.Move`는 런타임 이동에 사용하지 않는다. 표시 보간은 Rigidbody가 맡고 기존 `PlayerMovementPresentation`의 중복 보간은 끈다.

`ForwardInteractionController`는 전방 대상 선택과 잡기 자격·유지·해제를 맡는다. `MovableObject`는 잡을 때 자기 모터의 제어를 시작하고 플레이어 모터와 연결한다. 플레이어의 물리 틱에서 두 모터가 같은 수평 이동을 계산하며, 한쪽이 막히면 공통으로 허용되는 거리까지만 이동한다. 각자의 접지와 Y 이동은 별도로 계산하므로 플레이어가 먼저 러그를 올라가거나 물체만 러그에 닿는 경우에도 높이를 복사하지 않는다. 놓을 때 원래 Rigidbody의 kinematic·중력·보간 설정을 복원한다.

잡기 중에는 `ThirdPersonController`가 수평 이동을 유지하면서 점프만 차단한다. 잡기 시작·유지·해제 시 점프 입력과 버퍼를 비워 잡기 전이나 잡는 중에 누른 점프가 놓는 순간 실행되지 않도록 한다. 물체를 놓고 점프 키를 새로 누르면 기존 점프 버퍼·코요테·쿨다운 규칙을 사용한다.

StepUp은 접지 상태에서 이동 경로가 막히면 턱 윗면 높이를 찾고, 위로 올라갈 공간 → 전진 공간 → 내려놓을 바닥 순서로 검사한다. 최대 높이는 월드 미터 단위이며 플레이어는 `PlayerMovementProfile.MaxStepHeight`, 물체는 `MovementMotor.MaxStepHeight`를 사용한다. 기본값은 `0.06m`이며 Chap01 러그 윗면 약 `0.0414m`를 넘을 수 있다. 높은 턱, 위쪽이 막힌 곳, 점프 중인 상태에는 단차 보정을 적용하지 않는다. 러그 원본 메시와 MeshCollider는 수정하지 않는다.

모터는 Box·Capsule·Sphere 및 복합 Collider를 검사한다. Convex MeshCollider의 이동 검사는 메시의 로컬 Bounds 상자로 보수적으로 근사하므로 복잡한 오목 형상은 기본 Collider 조합이 적합하다. 비활성 Collider와 트리거, 자기 자신·잡힌 짝은 이동 장애물에서 제외한다. 모터의 `Teleport`·`SetSuspended`를 통해 저장 복원·리스폰·위치 보정·동결을 처리한다.

캡슐의 둥근 밑면이 러그나 사다리 모서리에 걸쳐 있는 동안에는 아래쪽 방바닥으로 다시 내리지 않는다. 몸체 캐스트 접촉과 모서리 안쪽의 평평한 윗면을 함께 확인해 더 높은 지지를 유지한다. 경사면만 닿고 발 지지가 없는 경우는 기존처럼 미끄러진다. 물체의 접지는 회전된 실제 하단 면에서 검사하므로 쓰러지거나 뒤집힌 박스도 사용할 수 있다.

2026-11-13 검증: Unity 6000.4.2f1에서 독립 Preview PhysicsScene의 NUnit assertion 33개와 실제 설치 사다리 하단→중단→상단 점프 1개를 직접 호출해 통과했다. 원본 러그 메시와 Box01·02·03·MovableBox·RoundStool·사다리 부품, 높은 턱·낮은 천장, 경사 미끄럼, 뒤집힌 물체, 두 모터의 독립 높이와 이동 중 수평 간격을 검사했다. 별도의 Play IEnumerator runner에서 이동·점프·리스폰·재활성화·저장 동결, 30/120FPS 잡기 8방향과 러그 밀기·당기기 총 11개 시나리오가 통과했다. 러그 위에서 Box01 밀기·Box02 당기기 모두 플레이어와 물체의 수평 이동 거리가 약 1.01m로 일치했다. 컴파일은 오류 0개, 기존 경고 59개이며 최종 검증 후 Play를 종료하고 열려 있던 미저장 씬 상태를 보존했다. 실행 결과와 대상 소스 해시는 [검증 기록](../../Artifacts/Diagnostics/movement-motor-2026-11-13/verification-summary.json)에 남긴다. 정식 Unity TestRunner 보고서와 구분한다.

Play 검증은 챕터 대화와 UI 팝업의 입력 잠금을 제거한 진단 환경에서 프리팹과 원본 러그 충돌 메시를 생성해 입력 API로 실행한다. 캡처는 해당 진단 환경의 렌더이며 실제 챕터 전체 플레이나 대상 기기 빌드 검증은 아니다. 기존 RoundStool의 dynamic Rigidbody 하위 non-convex 장식 MeshCollider 오류는 이번 범위에서 수정하지 않았으며 물리 검사는 유효한 BoxCollider 조합을 사용한다.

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

플레이어의 `CapsuleCollider`는 런타임의 실제 충돌 형상으로 유지한다. 기존 `CharacterController`의 중심·반지름·높이를 모터 초기화 시 복사한다.

## 정리 후 검증

| 테스트 | 통과 |
| --- | --- |
| `PlayerGroundingTests` | 16 |
| `LoloAnimationTests` | 5 |
| `CameraCollisionTests` | 15 |
| `CameraPresentationTests` | 33 |
| `PlayerControllerPlaybackTests` | 2 |

실행 테스트는 두 기본 플레이어 프리팹을 생성하여 이동·점프·착지·리스폰, 애니메이션 연결과 카메라 설정을 확인한다. 테스트 실행 시 별도의 빈 씬을 사용했으며 원래 열려 있던 `Chap_01` 씬으로 복구했다. 대상 플랫폼의 플레이어 빌드는 실행하지 않았다.
