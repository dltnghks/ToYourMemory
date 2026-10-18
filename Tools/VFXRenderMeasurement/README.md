# VFX 측정 도구

현재 재사용·사전 렌더 비교는 [Warmup/README.md](Warmup/README.md)를 따른다. 커밋한 결과 요약은 [VFX_Popup_Warmup_2026-10-18.md](../../Docs/Performance/VFX_Popup_Warmup_2026-10-18.md)다. 실제 캡처·실행 로그는 Git에서 제외한 로컬 `ProfilerCaptures/`에 보관한다.

## 이전 중복 렌더 제거 실험

이 디렉터리 루트의 러너·빌더·분석기는 2026-10-18 중복 렌더 8→4회 비교를 보존한 소스다. `BeforeReuse/`에는 그 실험 당시 실행 코드가 있다. 현재 프로덕션 코드에는 재사용·로딩 중 준비도 반영돼 있으므로, 당시 실험을 재현할 때는 분리 프로젝트의 해당 네 소스를 이 스냅샷으로 교체한 뒤 아래 guard와 전용 러너를 설치한다.

- 당시 원본 Assets의 게임 변경은 `UIParticleEffect`의 같은 프레임 재렌더 방지뿐이었다.
- `VfxMeasurementRunner.cs`, `VfxMeasurementBuild.cs`는 실제 사용한 측정 전용 소스 사본이다. 원본 Assets에 넣지 않는다.
- 자동 재현 Player는 `Builds/VFXRenderDedup/2026-10-18_benchmark/ToYourMemory.exe`다. 별도 제품 이름으로 사용자 저장 데이터와 분리한다. 챕터 첫 대사 UI가 있는 상태에서 실제 아이템 팝업을 표시한다.
- 사본의 `UIParticleEffect.RenderFrame` 조건만 `(lastRenderedFrame == frame && !VfxMeasurementRunner.UseLegacyRender)`로 바꿨다. `-vfx-mode before`면 중복 8회를 재현하고, `after`면 4회다. 검정·흰색 합성용 두 패스는 두 모드 모두 유지한다.
- 현재 사본의 빌드 진입점은 `VfxMeasurementBuild.ValidateAndRun`이다. 깨끗한 전체 빌드 및 참조 검사를 수행한다. 제품 이름 설정은 사본에서만 바꾼다.

이전 실험의 재측정 순서:

1. 다른 게임 Player가 없는지 확인한다. Unity Editor의 Profiler 창을 열고 녹화를 멈춘다.
2. Pipeline `run_script`로 `VfxProfilerCaptureWatcher.Start(fileStem, connectionName)`을 실행한다. 예: `VFX_AB_2026-10-18_after_04`, `VFXABAfter04`. 기존 파일을 덮어쓰지 않는다.
3. `StartVfxBenchmark.ps1 -Mode after -Run 4`를 실행한다. Player는 실제 프레임 수신 상태를 확인한 뒤 팝업을 자동 표시하고, 캡처 저장 후 화면을 남기고 종료한다.
4. `.capture-status.json`의 `saved`, `triggerRetained=true`, `.runtime.json`의 `completed`, `effectsPlaying=2`를 확인한다.
5. Pipeline `run_script`로 `VfxCaptureAnalysis.Analyze(fileStem)`을 호출한다. Profiler 녹화가 중지돼 있어야 한다. JSON과 CSV가 생성된다.

`SummarizeVfxBenchmark.ps1`은 완료한 1~3회 비교를 재집계한다. 첫 VFX 표시부터 500ms를 분석하고 GPU 카운터의 0은 누락으로 처리한다.

`BuildMeasurementCopy.ps1`은 최초 일반 Player 사본 생성 도구이며 자동 A/B 러너를 설치하지 않는다. 기존 디렉터리가 있으면 중단한다. 살아 있는 Editor의 AssetDB/ScriptMapper/ScriptAssemblies/Bee 캐시를 복사하지 않는다. 기존 Player에 새 DLL만 덮어쓰는 방법은 직렬화 구조가 달라지면 유효하지 않으므로 사용하지 않는다.
