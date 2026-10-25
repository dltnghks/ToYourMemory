# 소프트 툰 비교 예시

Unity 메뉴 `ToYourMemory > Look Dev > Soft Toon Comparison`에서 `Assets/00.Scenes/Examples/SoftToonComparison.unity`를 연다. 왼쪽은 기존 재질, 오른쪽은 소프트 툰 재질이다. 책상·목마·공룡과 명암 확인용 구체를 동일한 배치와 조명으로 비교하며, 원본 챕터 씬·프리팹·재질은 유지한다.

현재 사용하는 셰이더는 `Assets/02.Art/Common/Shaders/SoftToon.shadergraph`다. 각 조명의 명암을 3단계로 나누고 경계를 부드럽게 처리한다. 조명 색, 거리 감쇠, 실시간 그림자, 환경광, 기본 텍스처와 노멀맵을 사용한다. URP Forward / Forward+의 추가 광원 루프는 `SoftToonLighting.hlsl`의 Custom Function으로 연결하며, 표준 URP Unlit 그래프의 ShadowCaster·DepthOnly·DepthNormalsOnly 패스를 사용한다. 이전 코드 방식인 `SoftToon.shader`도 비교용으로 보관한다. 장식용 윤곽선은 추가하지 않았다.

노드 편집은 `ToYourMemory > Look Dev > Open Soft Toon Graph`에서 연다. [노드 구성과 검증 범위](SoftToonGraph.md)를 참고한다.

`Assets/02.Art/Common/Materials/SoftToonExample`의 `*_Toon.mat`에서 다음 값을 조절한다.

| 속성 | 용도 |
|---|---|
| Dark / Mid Boundary, Mid / Light Boundary | 세 명암 단계의 경계 |
| Band Edge Softness | 경계의 부드러움 |
| Mid Band Brightness | 중간 명암의 밝기 |
| Ambient Shadow Tint | 환경광을 받는 어두운 부분의 색 |
| Ambient Strength | 환경광의 세기 |
| Simple Highlight | 단순한 반사 하이라이트의 세기 |
| Normal Strength | 텍스처의 표면 굴곡 세기 |

비교 씬의 `WarmLocalLight`와 `DirectionalKey`를 조절하면 조명별 차이를 볼 수 있다. 구체는 명암 단계를 확인하는 기준이다. 재질 변환은 URP Lit와 선택된 glTF 모델의 기본 색·텍스처·노멀맵·AO 속성을 복사하며, 반복 생성 시 기존 예시 재질의 조절값을 유지한다.

예시는 불투명 오브젝트와 실시간 조명 비교를 위한 것이다. 전체 챕터의 유리·반투명 재질, glTF의 UV 회전·다른 UV 세트, 라이트맵 베이킹, APV와 조명 레이어 조합은 통합 검증 범위에 포함하지 않았다. 원본 재질을 일괄 교체하기 전에 각 표현을 확인해야 한다.

챕터 1 씬에 적용한 범위와 원본 복원 방법은 [챕터 1 적용 설명](ChapterOneSoftToon.md)에 정리했다.

검증: Unity 6000.4.2f1 / URP 17.4 / Direct3D12에서 컴파일과 GPU 렌더를 확인했다. 양쪽의 메시 일치, 원본과 복제 재질 분리, 기본 텍스처 3개 보존, 추가 조명 및 그림자 반응을 검사했다. Play 모드에서도 비교 씬·ComparisonCamera·Playing 상태가 유지되고 씬 로딩이 시작되지 않는 것을 확인한 뒤 편집 모드로 돌아왔다. Console 오류는 없었다. 비교 캡처는 `Temp/SoftToonComparison.png`다. 대상 플랫폼 빌드나 GPU 성능 측정은 수행하지 않았다.
