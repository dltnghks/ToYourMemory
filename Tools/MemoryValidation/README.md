# 독립 플레이어 메모리 검증

에디터의 메모리와 분리해 Windows Development Player를 측정한다. Memory Profiler 패키지는 설치하지 않고 Unity의 ProfilerRecorder와 별도 OS 프로세스 샘플러를 사용한다.

측정 결과 요약: [Memory_Validation_2026-10-14.md](../../Docs/Performance/Memory_Validation_2026-10-14.md). 원본 결과와 백업은 Git에서 제외한 `Artifacts/MemoryValidation/`에 보관한다.

## 구성

- 런타임 원본: `MemoryValidationProbe.cs.template`.
- 이번 빌드에는 원본을 `Assets/01.Scripts/Diagnostics/MemoryValidationProbe.cs`로 복사해 포함했다. 일반 에디터 실행에서는 동작하지 않으며 Development Build와 `--memory-test-config` 옵션이 모두 필요하다.
- 빌드 시 테스트 전용 Product Name을 사용한다. 프로브는 설정의 expectedProductName과 실제 Product Name이 다르면 PlayerPrefs를 쓰기 전에 중단한다.
- 게임 설정은 에디터 값을 복사하고 화면 모드만 Windowed로 바꾼다. 일반 게임의 저장 파일과 PlayerPrefs는 테스트 제품 이름으로 분리한다.
- Profiler 자동 연결, Deep Profiling, Script Debugging은 사용하지 않는다.
- 빌드 씬 목록을 편집하지 않고 Title/Chap_01을 빌드에 지정한다. 이번 실행은 사용자가 빌드 확인창에서 저장한 씬을 사용했으며, 저장 전의 미저장 씬 복사본도 별도 보관했다.

## 시나리오

1. 타이틀에서 15초 워밍업, 10초 관측.
2. NewGame 방식으로 Chap_01 로딩, 15초 워밍업, 10초 관측.
3. 시작 대화를 진행하고 팝업을 닫은 뒤 카메라를 20초간 순회. 10초 안정화 후 관측.
4. 타이틀로 돌아가 15초 관측.
5. 2–4를 두 번째로 반복한다.

카메라 순회는 테스트 코드가 카메라 위치를 제어하는 렌더링 부하 시나리오다. 실제 사용자 입력의 재생이나 모든 퍼즐 진행을 검증하지 않는다. 강제 GC나 Resources.UnloadUnusedAssets를 호출하지 않는다. 반복 후 잔류 메모리는 누수와 캐시를 구분해 해석해야 한다.

## 실행

새로운 출력 디렉터리를 지정한 설정 JSON과 빌드 파일을 준비한 후 PowerShell에서 실행한다.

```powershell
./Tools/MemoryValidation/Run-MemoryValidation.ps1 -BuildPath <exe> -ConfigPath <test-config.json>
```

기존 memory-samples.csv가 있는 출력에는 덮어쓰지 않는다. 실행 파일은 렌더링 가능한 Windows Player이며 -nographics를 사용하지 않는다. 백그라운드 실행을 허용하고 숨겨진 창으로 실행한다. 타임아웃으로 종료할 때는 이 스크립트가 시작한 PID와 실행 파일 경로를 확인한다.

## 결과 파일

- memory-samples.csv: 1초 간격의 Unity 메모리 카운터와 현재 씬/단계.
- process-memory.csv: 별도 PowerShell 프로세스가 측정한 OS working set/private bytes.
- player-metadata.json: Unity/하드웨어/그래픽 API/저장 경로/지원 카운터.
- 각 단계 JSON: 메모리와 크기가 큰 텍스처 25개.
- completion.json 및 process-summary.json: 시나리오 완료 여부, 종료 코드, 프로세스 최대 사용량.
- Player.log: 게임의 실제 오류/경고와 단계 진행 로그.

System Used Memory, Unity 추적 메모리, 그래픽 메모리, 텍스처 수치는 계측 범위가 다르므로 단순 합산하지 않는다. Development Build 측정이며 배포 빌드의 정확한 최종 메모리와 같다고 가정하지 않는다.
