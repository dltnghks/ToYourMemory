# Chapter 1 현재 콜리전 성능 기준값

2026-10-04에 현재 Box/Sphere 구성을 변경하지 않고 `Chap_01`을 Unity Editor Play 모드에서 측정했다. 이것은 현재 콜리전 구성이 적용된 씬 전체의 기준값이며, `Collision` 그룹 하나의 독립적인 CPU 비용이나 실제 실행 빌드의 성능 측정값은 아니다. Mesh 버전은 아직 측정하지 않았다.

맵 충돌체는 31개이며, 그중 `Collision` 그룹은 20개다. 활성 충돌체는 로로를 포함해 33개다. 측정 후 Play 모드를 종료하고 Profiler 및 백그라운드 실행 설정을 이전 값으로 복원했다. 씬과 프리팹을 저장하거나 수정하는 작업은 하지 않았다.

| 실행 조건 | 값 |
|---|---|
| Unity | 6000.4.2f1 |
| CPU | 13th Gen Intel(R) Core(TM) i5-13600KF |
| GPU | NVIDIA GeForce RTX 4060 |
| 환경 | Windows Editor Play 모드, Direct3D12 |
| Game View | 2560 × 1440 |
| 품질 | PC |
| 프레임 제한 | targetFrameRate=60, VSync=0 |
| Fixed Timestep | 약 0.02초 |
| 측정 도구 | Unity ProfilerRecorder, 일반 CPU 프로파일링 활성화, Deep Profiling 비활성화 |

초기 10초를 제외한 뒤 네 시나리오를 순서대로 3회 반복했다. 각 시나리오는 위치 재설정 후 2초를 제외하고 8초를 측정했다. 총 5,762개 게임 프레임을 기록했다. 스크립트는 로로의 실제 StarterAssetsInputs를 통해 입력하고, 실제 ThirdPersonController 및 CharacterController가 이동하도록 했다.

- 정지: 로로를 현재 시작 위치의 바닥에 접지시킨다.
- 빈 공간 왕복 이동: 같은 시작 위치에서 월드 Z 방향으로 0.8초마다 앞뒤 입력을 바꾼다.
- 벽 접촉: `(2.75, 0.03, 0.7)`에서 월드 +X 입력을 유지해 오른쪽 벽에 붙게 한다.
- 반복 점프: 시작 위치에서 1.5초마다 0.1초의 점프 입력을 준다.

아래 표의 단위는 ms/프레임이다. 평균은 회차별 게임 프레임당 평균을 다시 평균한 값이다. P95는 세 회차의 프레임 샘플을 합쳐 정렬했을 때의 95번째 백분위 값이다. `Physics.Simulate`가 호출되지 않은 렌더 프레임의 0 값도 포함한다. 프레임 샘플 수와 게임 프레임 수가 일치하는 것을 확인했다.

| 시나리오 | 로로 Update 평균 | 로로 Update P95 | Physics.Simulate 평균 | Physics.Simulate P95 |
|---|---:|---:|---:|---:|
| 정지 | 0.0302 | 0.0330 | 0.0487 | 0.0618 |
| 빈 공간 왕복 이동 | 0.0362 | 0.0402 | 0.0608 | 0.0743 |
| 오른쪽 벽에 붙어 이동 입력 | 0.0438 | 0.0487 | 0.0606 | 0.0795 |
| 반복 점프 | 0.0269 | 0.0319 | 0.0532 | 0.0730 |

`로로 Update`는 `ThirdPersonController.Update()` 전체다. 입력 처리, 이동 계산, 접지 Raycast와 CharacterController.Move를 포함한다. CharacterController.Move 하나만 별도로 측정한 값은 아니다. 이 Unity 버전에서 독립적인 Move 마커를 찾지 못해 실제 이동 스크립트의 호출 마커를 기록했다.

`Physics.Simulate`는 씬의 물리 시뮬레이션 마커다. 로로 Update 전체와 같은 범위를 측정하지 않는다. Raycast 등 하위 마커는 스크립트 마커에 포함될 수 있으므로 아래 값들을 로로 Update에 더해 합계를 만들면 중복 집계된다.

| 시나리오 | Raycast 평균 ms | SphereCastNonAlloc 평균 ms | OverlapSphereNonAlloc 평균 ms | Physics Queries 평균/프레임 |
|---|---:|---:|---:|---:|
| 정지 | 0.0070 | 0.0062 | 0.0019 | 10.85 |
| 빈 공간 왕복 이동 | 0.0061 | 0.0060 | 0.0018 | 10.83 |
| 오른쪽 벽에 붙어 이동 입력 | 0.0058 | 0.0062 | 0.0021 | 10.84 |
| 반복 점프 | 0.0064 | 0.0063 | 0.0019 | 10.25 |

모든 시나리오에서 FPS는 약 60이었다. 프레임 제한이 60이므로 이 숫자만으로 Box와 Mesh의 처리 여유를 비교할 수 없다. 평균 이동 스크립트 시간은 약 0.027~0.044ms/프레임, Physics.Simulate 시간은 약 0.049~0.061ms/프레임이었다. 이 측정 구간에서는 두 항목의 비용이 작았다. Mesh가 더 느리거나 빠르다는 결론은 아직 내릴 수 없다.

왕복 이동의 두 번째 회차에서 Physics.Simulate의 단일 프레임 최댓값이 2.4149ms로 기록됐다. 원인은 이 측정만으로 특정할 수 없다. 평균과 P95, 최대값을 모두 보존했으며 이 한 점을 일반적인 비용으로 해석하지 않는다. 회차별 평균의 변동계수는 이동 Update에서 약 0.6~3.0%, Physics.Simulate에서 약 0.4~3.7%였다. 비슷한 크기의 작은 차이는 반복 측정으로 확인해야 한다.

로로는 정지 및 이동 시 접지를 유지했고, 벽 접촉 시 X=약 2.904354에서 막혔다. 점프 회차마다 바닥 위 약 0.371m까지 상승했다. 기록 용량 초과는 없었고, 측정 전후에 추적한 씬·프리팹·설정·이동/상호작용/카메라 소스 파일의 SHA-256 값도 동일했다. 목록은 metadata.json에 들어 있다. 보고서 작성 시 Git HEAD는 `055a6762360734e4dfab201ffb4f17e50a229b1c`이며, 측정 구성이 포함된 미커밋 파일은 원본 해시로 식별한다.

직접 씬을 실행할 때 기존 `UIPrefabCatalog` 초기화 오류 두 건이 발생했다. 이 오류는 측정 시작 전 로딩 구간에 발생했으며, UI 퍼즐 동작은 이번 측정에 포함하지 않았다. GC와 전체 물리 메모리도 원본에 기록했지만 에디터 및 측정 도구의 영향을 포함하므로 콜리전만의 할당량으로 해석하지 않는다.

직접 Profiler로 확인하거나 Mesh 버전과 비교할 때는 다음 순서를 따른다.

1. `Window > Analysis > Profiler`를 열고 Target을 `Play Mode`로 선택한다. CPU Usage와 Physics 모듈을 켜고 Deep Profile은 끈다. 8초 이상을 보존할 수 있도록 기록 프레임 수를 충분히 설정한다.
2. 해상도, 품질, 카메라, 물리 업데이트 간격, 프레임 제한, 실행 장비를 이번 조건과 동일하게 유지한다. 초기 로딩 10초와 각 위치 재설정 후 2초는 제외한다.
3. 위 네 시나리오를 각 8초씩 같은 순서로 3회 기록한다. CPU Timeline/Hierarchy에서 Physics.Simulate와 ThirdPersonController.Update를 확인한다. FPS, 평균, P95, 최대값, 쿼리 수를 함께 비교한다.
4. 별도 테스트 씬 또는 프리팹 복사본에서 Mesh 버전을 만든다. 화면·입력·가구 배치를 유지하고 충돌체만 바꾼다. 실제 로로 경로가 달라졌는지도 확인한다. 복잡한 가구 표면 접촉을 추가로 비교할 경우 두 버전 모두 같은 추가 시나리오를 실행한다.
5. 에디터에서 얻은 차이를 실제 대상 플랫폼의 Development Build에서 다시 확인한다. 최종 비교 시 Deep Profiling, Script Debugging 등 측정에 불필요한 옵션은 동일하게 끈다.

[Unity의 Play 모드 측정 안내](https://docs.unity3d.com/6000.4/Documentation/Manual/profiling-play-mode.html)는 에디터 창과 해상도가 성능 데이터에 영향을 준다고 설명한다. 실제 실행 빌드 검증은 [대상 플랫폼 프로파일링 안내](https://docs.unity3d.com/6000.4/Documentation/Manual/profiling-target-device.html)를 따른다.

[원본 데이터와 측정 스크립트](Artifacts/CH01_PrimitiveBaseline_2026-10-04.zip)에 metadata.json, baseline.json, summary.json, samples.csv, CaptureBaseline.cs와 Summarize.py를 보존했다. samples.csv의 시간 값은 나노초이며, 1,000,000으로 나누면 ms다. `sample_count`는 해당 프레임에 합산된 마커 호출 수다. 비교용 원본은 보존하고 이후 실행 결과는 별도 폴더에 저장한다.
