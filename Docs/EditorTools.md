# 에디터 도구

프로젝트 전용 상단 메뉴는 `ToYourMemory`에 모은다. 제작 도구는 Content·Audio·Puzzle, 검증과 테스트는 Validation·Testing, 초기 설정 도구는 Setup에 배치한다.

| 용도 | 메뉴 | 기능 |
|---|---|---|
| 제작 | Content > Chapter Content Editor | 챕터 정보와 아이템·조합·퍼즐 에셋 편집 |
| 제작 | Content > Import Game Data Sheet | Google Sheets의 아이템·퍼즐·요구 조건·보상 반영 |
| 제작 | Content > Dialogue > Import Sheet | 대화·앵커·이벤트 데이터 가져오기 |
| 제작 | Content > Dialogue > Anchor Catalog | 앵커 정의와 대사 사용 횟수 조회 |
| 제작 | Content > Flow Editor | 트리거·조건·성공 및 실패 액션 편집 |
| 제작 | Audio > Sound Editor | 파형 기반 재생 구간·페이드 편집 및 미리듣기 |
| 제작 | Puzzle > Music Box Timing Editor | 오르골 노트 기록·시간 편집·판정 확인 |
| 제작 | Puzzle > Mirror Layout Editor | 거울 환경·카메라·힌트 배치 편집 및 미리보기 |
| 검증 | Validation > Validate Content IDs | 콘텐츠 ID 형식·중복·누락 참조 검사 |
| 검증 | Testing > Feature Test Hub > Open | 기능 테스트 허브 씬 열기 |
| 검증 | Testing > Feature Test Hub > Refresh Custom Setup Catalog | 테스트용 콘텐츠 목록 갱신 |
| 검증 | Testing > Playtest Logs > Open Folder | 플레이테스트 로그 폴더 열기 |
| 검증 | Testing > Playtest Logs > Upload Settings | 로그 업로드 설정 편집 |
| 초기 설정 | Setup > Save > Configure Active Chapter Scene | 현재 챕터의 저장 바인딩 구성 |
| 초기 설정 | Setup > Save > Configure Chapter 1 Movable Objects | CH1 이동 오브젝트의 저장 컴포넌트·ID 구성 |
| 초기 설정 | Setup > Mirror > Sync Visuals From CH01 Map | CH01 맵에서 거울 반사 환경 동기화 |
| 초기 설정 | Setup > UI > Rebuild Setting Pages | 고정 구성으로 설정 페이지 프리팹 재생성 |
| 초기 설정 | Setup > VFX > Apply Movement and Pickup Effects | 이동 먼지와 아이템 획득 효과 초기 구성 |
| 초기 설정 | Setup > VFX > Apply Pickup Camera Effects | 아이템 획득 UI 효과 초기 구성 |

표의 메뉴 경로 앞에는 모두 `ToYourMemory >`가 붙는다. Setup의 프리팹 재생성·VFX 재적용 도구는 저장된 구성을 초기값으로 다시 쓸 수 있으므로 용도를 확인한 뒤 실행한다.

저장 카탈로그는 에셋 변경 후와 플레이·빌드 시작 전에 자동 갱신한다. 수동 Rebuild Asset Catalog 메뉴는 제공하지 않는다. 상세 동작은 [저장·불러오기 사용법](Gameplay/SaveLoadUsage.md)을 따른다.

Inspector의 편집창 열기 버튼과 컴포넌트 우클릭 메뉴는 해당 대상에서 사용한다. ScriptableObject 생성은 Project 창의 `Create > ToYourMemory` 메뉴를 사용한다.
