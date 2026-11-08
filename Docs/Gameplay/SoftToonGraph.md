# 소프트 툰 Shader Graph

`ToYourMemory > Look Dev > Open Soft Toon Graph` 또는 `Assets/02.Art/Common/Shaders/SoftToon.shadergraph`를 더블클릭해서 연다. 전체 노드가 보이지 않으면 그래프 영역에서 `A`로 전체를 프레임하고 마우스 휠로 확대한다.

## 노드 구성

| 그룹 | 내용 |
|---|---|
| 01 Base texture and tint | Base Map 텍스처 샘플과 Base Color 곱셈 |
| 02 Normal map to world space | 노멀맵 샘플·강도·월드 공간 변환 |
| 03 URP light data and additional lights | 주광원 방향·감쇠·그림자, 추가 광원별 툰 계산, 환경광 SH를 반환하는 Custom Function |
| 04 Main light: three editable bands | Dot Product → Saturate → 두 Smoothstep → 명암 단계별 밝기 합성 |
| 05 Ambient tint and occlusion | AO의 R/G 채널 선택·강도, 환경광 색·세기 |
| 06 Emission and final surface | 기본 색과 조명을 곱하고 발광을 더한 뒤 출력, 알파와 컷오프 연결 |

주광원 명암 계산과 색상·텍스처 합성은 실제 노드다. 추가 광원은 광원마다 같은 계산을 반복해야 하므로 `SoftToonLighting.hlsl`에 남아 있다. 주광원 명암 공식을 바꾸고 추가 광원에도 같은 결과를 원한다면 해당 HLSL의 `MemoryAdditionalToonLight`도 맞춰야 한다. 명암 경계·부드러움·중간 밝기 속성은 두 계산이 공유한다.

Blackboard의 속성은 기존 머티리얼과 같은 참조 이름을 사용한다. 예를 들어 `_BaseMap`, `_BaseColor`, `_BandSoftness`를 유지한다. 노드 연결이나 계산을 바꾸고 그래프를 저장하면 이 셰이더를 공유하는 머티리얼에 적용된다. 이미 존재하는 머티리얼의 조절값을 바꾸려면 해당 머티리얼 Inspector에서 수정한다. Blackboard의 기본값 변경은 기존 머티리얼의 저장된 값에 일괄 적용되지 않는다.

게임용 머티리얼 Inspector의 `Dark / Mid Boundary`, `Mid / Light Boundary`로 세 명암 단계의 경계를, `Band Edge Softness`로 경계의 부드러움을 조절한다. `Mid Band Brightness`는 중간 밝기, `Ambient Shadow Tint`와 `Ambient Strength`는 환경광 색과 세기, `Simple Highlight`는 하이라이트, `Normal Strength`는 노멀맵 굴곡 강도다.

Graph Settings는 Universal / Unlit, Allow Material Override와 Keep Lighting Variants를 켠 상태다. 전자는 카메라 가림 투명화에, 후자는 실제 조명·그림자·Forward+ 계산에 필요하다. Default SSAO와 Default Decal Blending은 끄고, Cast Shadows는 켰다. 원본 반투명 재질과 UI는 기존 셰이더를 유지한다.

프로젝트 Shader Graph 17.4에서 지원하는 File 모드의 [Custom Function](https://docs.unity.cn/Packages/com.unity.shadergraph%4017.3/manual/Custom-Function-Node.html)을 사용한다. 새 버전의 Shader Function Reflection API나 패키지 업그레이드는 사용하지 않았다.

## 검증과 차이

2026-10-25, Unity 6000.4.2f1 / URP 17.4 / Direct3D12에서 확인했다.

- `SoftToonMaterialTests` 7개 통과. 그래프의 HLSL 의존성·필수 속성·렌더 패스, 텍스처·UV·조절값 보존, 변환 제외 조건, 카메라 투명화와 복원을 검사했다.
- 챕터 툰 재질 100개와 비교 예시 툰 재질 6개를 연결했다. 원본 재질·모델·맵·플레이어 프리팹 등 원본 자산 71개 경로의 의존성 해시는 유지됐다.
- 현재 챕터 조명에서 코드 셰이더와 그래프를 같은 카메라로 비교했다. RGB 채널당 평균 차이는 8비트 기준 약 0.022였으며, 채널 평균 3을 초과한 픽셀은 약 0.01%였다. 프레임 사이에 교체된 재질을 렌더러가 반영하도록 기다린 뒤 캡처해야 한다.
- Play 모드에서 상호작용 아웃라인과 플레이어 투명화의 화면 변화를 확인했다. 커튼 시각 상태를 임시 전환하고 복구했으며 퍼즐 진행 상태는 유지했다.
- 원본 복원 → 씬 재로드 → 툰 재적용 → 재로드를 거쳐 200개 슬롯이 일치했고, 챕터 복제 재질은 100개로 유지됐다.

위 비교는 2026-10-25의 검증 기록이며, 비교 씬·재질과 구버전 코드 셰이더는 2026-11-08 제거했다. 당시 별도 방향광을 추가한 검사에서는 화면 차이가 남았다. 이 그래프는 URP의 표준 Unlit 패스를 사용하며, DepthNormalsOnly는 기하 노멀을 사용한다. 직접 툰 조명 계산에는 노멀맵을 사용한다. 노멀맵을 반영하는 깊이 노멀 출력은 후속 검증·개선 대상이다.

기존 RoundStool의 동적 Rigidbody/비볼록 MeshCollider 오류는 별개로 남아 있다. 대상 플랫폼 빌드·GPU 성능 측정·전체 챕터 플레이는 수행하지 않았다. Windows 화면 캡처 도구는 초기화 오류로 사용할 수 없어 노드 편집기의 실제 화면 캡처 검증은 하지 못했다.
