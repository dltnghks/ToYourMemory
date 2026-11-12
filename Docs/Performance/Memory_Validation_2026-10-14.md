# 독립 Player 메모리 검증 — 2026-10-14

Unity 6000.4.2f1 Windows x64 Development Player(Mono), RTX 4060 / Direct3D12, i5-13600KF, 1920×1080 Windowed, 실제 quality index 2, FPS 제한 없음, VSync 0에서 측정했다. Profiler 자동 연결, Deep Profiling, Script Debugging은 사용하지 않았다.

Title → Chap_01 새 게임 → 카메라 순회 → Title을 두 번 반복했다. 시나리오 179.515초를 완료했고 종료 코드는 0이었다. Unity ProfilerRecorder는 1초 간격으로 수집했으며 별도 PowerShell 샘플러의 OS 샘플은 191개였다. 테스트 제품 이름으로 저장 데이터와 PlayerPrefs를 분리했다.

## 결과

첫 번째 Chap_01 카메라 순회 후 관측 구간의 중앙값:

| 지표 | 독립 Player |
| --- | ---: |
| System Used Memory | 0.954GiB |
| Total Used Memory | 2.949GiB |
| Gfx Used Memory | 2.502GiB |
| Texture Memory | 1.938GiB |
| Mesh Memory | 0.569GiB |
| GC Used Memory | 약 9.34MiB |
| Profiler Used Memory | 약 2.06MiB |

1초 샘플 기준 전체 실행 최대 working set은 0.956GiB, private bytes는 3.390GiB였다. 지표마다 계측 범위가 다르므로 합산하거나 차감해 총 RAM 사용량으로 해석하지 않는다.

| 관측 구간 끝 | System Used | Total Used | Texture |
| --- | ---: | ---: | ---: |
| 최초 Title | 0.882GiB | 2.723GiB | 1.810GiB |
| Chap_01 1회차 순회 후 | 0.954GiB | 2.949GiB | 1.938GiB |
| Title 복귀 1회차 | 0.909GiB | 2.733GiB | 1.810GiB |
| Chap_01 2회차 순회 후 | 0.935GiB | 2.950GiB | 1.938GiB |
| Title 복귀 2회차 | 0.911GiB | 2.733GiB | 1.810GiB |

Title 복귀 시 텍스처 메모리가 같은 기준으로 돌아왔다. 복귀 1회차와 2회차 Total Used 차이는 약 24KiB였고, 최초 Title보다 약 10MiB 높은 상태로 안정화했다. 이 짧은 반복에서 지속적인 누적 증가 패턴은 관측하지 못했다. 장시간 플레이의 누수 부재를 보증하지 않는다.

Editor의 기존 한 프레임에서는 System Used 8.797GiB, Profiler Used 2.271GiB였지만 Player와 동일 입력·동일 시점의 A/B 비교가 아니다. Editor/Profiler 영향을 포함한 수치로 해석해야 한다.

## 후속 점검과 한계

- 텍스처가 약 1.94GiB로 가장 큰 자원 항목이고 Title부터 약 1.81GiB를 사용했다. GLB 이미지 해상도·압축과 Title의 챕터 모델 참조 경로가 후속 점검 대상이다.
- 실제 입력 재생이나 전체 퍼즐 진행은 하지 않았다. 카메라 순회는 테스트 코드로 위치를 제어했다. 강제 GC나 Resources.UnloadUnusedAssets는 호출하지 않았다.
- 빌드는 사용자가 저장한 Chap_01 파일을 사용했다. 저장 전 백업은 보존했고 프로젝트의 제품 이름 및 빌드 옵션은 복원했다. 빌드는 Succeeded였고 보고서의 오류 1건은 Editor 조회 시간 초과였다.
- 해당 PC의 Development Player에 한정하며 배포 빌드·다른 기기·모든 플레이 구간을 대표하지 않는다.

[도구 및 실행 안내](../../Tools/MemoryValidation/README.md). 원본 CSV·JSON·로그·Profiler 기록·씬 백업은 Git에서 제외한 로컬 `Artifacts/MemoryValidation/20261014_mv7xu0xg/`에 보관한다.
