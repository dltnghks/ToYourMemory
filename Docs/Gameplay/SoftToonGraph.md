# 소프트 툰 Shader Graph

`ToYourMemory > Look Dev > Open Soft Toon Graph` 또는 `Assets/02.Art/Common/Shaders/SoftToon.shadergraph`를 더블클릭해서 연다. 전체 노드가 보이지 않으면 그래프 영역에서 `A`로 전체를 프레임하고 마우스 휠로 확대한다.

## 노드 구성

| 그룹 | 내용 |
|---|---|
| 01 Base texture and tint | Base Map 텍스처 샘플과 Base Color 곱셈 |
| 02 Normal map to world space | 노멀맵 샘플·강도·월드 공간 변환 |
| 03 URP light data and additional lights | 주광원 방향·감쇠·그림자, 추가 광원별 툰 계산, SSAO가 적용된 환경광 SH를 반환하는 Custom Function |
| 04 Main light: three editable bands | Dot Product → Saturate → 두 Smoothstep → 명암 단계별 밝기 합성 |
| 05 Ambient tint and occlusion | AO의 R/G 채널 선택·강도, 환경광 색·세기 |
| 06 Emission and final surface | 기본 색과 조명을 곱하고 발광을 더한 뒤 출력, 알파와 컷오프 연결 |

주광원 명암 계산과 색상·텍스처 합성은 실제 노드다. 추가 광원은 광원마다 같은 계산을 반복해야 하므로 `SoftToonLighting.hlsl`에 남아 있다. 주광원 명암 공식을 바꾸고 추가 광원에도 같은 결과를 원한다면 해당 HLSL의 `MemoryAdditionalToonLight`도 맞춰야 한다. 명암 경계·부드러움·중간 밝기 속성은 두 계산이 공유한다.

Blackboard의 속성은 기존 머티리얼과 같은 참조 이름을 사용한다. 예를 들어 `_BaseMap`, `_BaseColor`, `_BandSoftness`를 유지한다. 노드 연결이나 계산을 바꾸고 그래프를 저장하면 이 셰이더를 공유하는 머티리얼에 적용된다. 이미 존재하는 머티리얼의 조절값을 바꾸려면 해당 머티리얼 Inspector에서 수정한다. Blackboard의 기본값 변경은 기존 머티리얼의 저장된 값에 일괄 적용되지 않는다.

게임용 머티리얼 Inspector의 `Dark / Mid Boundary`, `Mid / Light Boundary`로 세 명암 단계의 경계를, `Band Edge Softness`로 경계의 부드러움을 조절한다. `Mid Band Brightness`는 중간 밝기, `Ambient Shadow Tint`와 `Ambient Strength`는 환경광 색과 세기, `Simple Highlight`는 하이라이트, `Normal Strength`는 노멀맵 굴곡 강도다.

Graph Settings는 Universal / Unlit, Allow Material Override와 Keep Lighting Variants를 켠 상태다. 전자는 카메라 가림 투명화에, 후자는 실제 조명·그림자·Forward+ 계산에 필요하다. Default SSAO와 Default Decal Blending은 끄고, Cast Shadows는 켰다. SSAO는 Custom Function에서 조명 성분에 반영한다. Unlit 출력 전체에 다시 곱하지 않으므로 발광에 음영을 중복 적용하지 않는다. 원본 반투명 재질과 UI는 기존 셰이더를 유지한다.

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

## CH2 곡면 음영 누락 수정 (2026-11-14)

`CH02_PROP_Desk_Deco`와 `vintage_gramophone_sound_box_needle_mesh`의 원본 Lit/툰 재질을 같은 카메라로 비교했다. 두 메시 모두 서브메시 2개와 재질 슬롯 2개가 일치했고, 기본 색·텍스처·UV 값 및 메시 노멀·탄젠트가 유지됐다. 장식의 원본 `New Material 2`와 축음기의 `yellow`는 원래 텍스처 없이 색을 사용하는 재질이다. 색이나 텍스처의 복사 누락은 확인되지 않았다.

그늘에서 주변광만 주로 받는 축음기 나팔 내부는 원본 Lit의 SSAO에서 보이던 굴곡이 툰에서는 거의 단색으로 보였다. 이전 Custom Function은 `SampleSH` 환경광을 그대로 사용해 화면 공간 음영을 반영하지 않았다. 명암 경계 완화, 노멀 시각화, 추가 광원 확산광 변경, Unlit Default SSAO 활성화 실험과 구분해, 환경광에 간접 SSAO를 반영하는 실험에서 나팔의 굴곡이 복원되는 것을 확인했다. 실험 셰이더와 임시 머티리얼은 제거했다.

`SoftToonLighting.hlsl`은 URP의 `GetScreenSpaceAmbientOcclusion(ScreenUV)`를 사용해 환경광에 간접 음영을, 주광원·추가 광원에는 렌더러가 정한 Direct Lighting Strength를 적용한다. SSAO가 꺼지거나 투명 표면이면 URP가 감쇠 1을 반환한다. 그래프 프리뷰 분기는 그대로 유지한다. 재질 파일, 그래프 속성, 텍스처, 툰 명암 경계·하이라이트 수치는 수정하지 않았다. 공용 셰이더이므로 CH1과 CH2에 함께 반영된다.

Unity 6000.4.2f1 / URP 17.4 / Direct3D12에서 셰이더·스크립트 컴파일 오류 없이 확인했다. `SoftToonMaterialTests` 기존 6개와 GPU 조명 검사 3개를 Editor에서 fixture 메서드로 직접 호출해 통과했다. GPU 검사는 실제 HLSL을 포함한 픽셀 셰이더를 렌더해, AO 0.25와 직접광 반영 강도 0.25에서 환경광 0.25·직접광 0.8125를 검증하며 SSAO 비활성·투명 조건에서는 둘 다 1인지 확인한다. 기존 카메라 가림 투명화·재질 복원 검사도 통과했다. 테스트가 실패해도 임시 전역 텍스처·벡터와 비동기 셰이더 컴파일 설정을 복구한다.

CH2 두 오브젝트의 수정 전후/원본 비교 이미지는 `Artifacts/Diagnostics/toon-ssao-2026-11-14`에 있다. 카메라 직접 렌더링 시 비동기 셰이더 컴파일을 잠시 끄고 패스 컴파일 후 두 번 렌더해 첫 프레임 누락을 피했다. 씬·프리팹·양 챕터 툰 재질·매핑 등 보호 파일 183개의 내용 해시가 유지됐다. CH1에서 AO 텍스처를 쓰는 사탕 소품의 추가 화면 검사는 사용자 Play 재개로 수행하지 않았다. 이번 수정 후 실제 Play 입력·전체 챕터·대상 플랫폼 빌드·성능 측정은 수행하지 않았다.
