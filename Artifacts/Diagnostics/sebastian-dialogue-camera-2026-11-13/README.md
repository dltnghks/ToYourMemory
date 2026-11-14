# 세바스찬 대화 카메라 Inspector 설정

2026-11-13 / Unity 6000.4.2f1

- CameraPresentationDirector: dialogueCameraPose(Transform), dialogueFocusTarget(optional), dialogueFieldOfView48 추가. 수동 Pose는 position/rotation(up 벡터로 roll 포함), Camera컴포넌트가 있으면 해당 FOV를 사용한다. Camera 없는 Transform은 직렬화 FOV를 사용한다. 수동 Pose 없으면 기존 자동 구도 유지.
- CameraFocusPresentation: UpDirection을 받고 LookRotation에 반영. Director TryFocus는 기본 월드up으로 초기화하므로 다른 퍼즐의 기존 구도는 동일하다. 유효 원근FOV범위1..179.
- CH01_Player/DialogueCamera: 비활성 Camera, AudioListener없음, FOV48. 기존 자동 구도를 기본으로 배치하고 Director 연결. 현재 Chap_01 인스턴스 상속 확인. 씬저장/씬교체/Play진입명령 없음.
- 대상5파일: runtime2,기존CameraPresentationTests,CH01_Player.prefab,PlayerComponents.md. 다른 작업자의 설정팝업/챕터문서/사다리 등 수정은 제외.
- 추가 테스트3: 수동pose회전+83도FOV+근접플레이어 우선, TransformPose+명시Target+fallbackFOV, 카메라2.5m앞 환경벽 회피. 기존33포함 최종36/36 EditMode통과. 컴파일errors없음.
- 독립검수에서 syntheticTarget1m면먼벽누락을지적해 세바스찬거리만큼 앞방향으로확장. 최초walltest는환경벽을플레이어루트하위로둬 IgnoreRoot에정상제외되어실패했고, 환경벽을독립오브젝트로수정후통과. 실패/이전통과결과JSON별도보존.
- 검증은 격리 EditMode fixture에서 CameraState의 실제 연출콜백을평가한것. 실제대화플레이/시각검수/대상플랫폼빌드아님. 씬의사용자최종구도는직접Camera를조정가능.
- prefabdiff는Camera추가/연결및 Unity m_Name공백직렬화뿐. code diff check통과;Unity직렬화빈필드공백은유지.
- 아직커밋하지않음. 사용방법은 Docs/Gameplay/PlayerComponents.md 참조.
2026-11-14 보관 상태: 기능 코드는 d86b23bc에서 커밋됐으며, 이 진단 폴더는 이후 사용자 요청에 따라 Chap_01의 대화 카메라 위치 조정과 함께 커밋한다. 위 36/36 결과는 2026-11-13 실행 기록이며 이후의 사용자 씬 구도에 대한 새 검증이 아니다.
