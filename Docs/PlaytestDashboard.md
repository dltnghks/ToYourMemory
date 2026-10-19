# 로컬 HTML 플레이 테스트 대시보드

브라우저에서 `Artifacts/PlaytestDashboard/index.html`을 열어 사용한다. 화면·필터·통계는 이 파일에서 실행하며 Apps Script는 인증된 JSON 조회 API와 게임 로그 수신기만 맡는다. 화면 수정 시 HTML을 서버에 복사하거나 웹앱을 재배포할 필요가 없다.

시트는 비공개로 유지한다. 로컬 HTML은 읽기 키로 웹앱을 호출하고, 웹앱이 배포 계정 권한으로 Events.payload_json을 읽는다. Google OAuth 클라이언트나 API 키를 새로 발급할 필요는 없다.

## 최초 전환: Script 한 개만 반영

1. 기존 로그 수신 웹앱의 Apps Script 프로젝트를 연다.
2. 기존 Code.gs를 `Artifacts/PlaytestDashboard/Api/Code.gs` 전체 내용으로 교체한다. 수신기와 조회 API를 합친 파일이다. 다른 .gs 파일에 doGet·doPost·조회 함수가 중복되어 있다면 각각 하나만 남긴다.
3. 기존 PLAYTEST_SPREADSHEET_ID·PLAYTEST_UPLOAD_TOKEN·PLAYTEST_READ_TOKEN은 유지한다. 읽기 키는 업로드 키와 다른 32~256자의 무작위 문자열이어야 한다.
4. 배포 → 배포 관리 → 기존 웹앱 수정(연필) → 버전: 새 버전 → 배포로 업데이트한다. 기존 실행 사용자·접근 권한·URL을 유지한다. Unity 재빌드는 필요 없다.
5. /exec 주소에서 아래 JSON이 보이면 API가 반영된 것이다. 실제 화면은 웹앱 주소가 아니라 로컬 HTML에서 연다.

```json
{"apiVersion":1,"ok":true,"service":"ToYourMemory Playtest API"}
```

Dashboard.html·DashboardModel.html·DashboardClient.html을 Apps Script에 추가할 필요는 없다. 이전 HTML도 API는 참조하지 않는다. 서버의 인증·데이터 계약을 바꿀 때만 다시 배포하며 디자인·차트·통계·필터 수정은 로컬 HTML만 갱신한다.

서버 소스는 Tools/PlaytestLogging/GoogleSheets의 Code.gs와 Dashboard.gs다. 배포에는 두 파일을 합친 Api/Code.gs를 사용한다. 과거 출력인 Artifacts/PlaytestDashboard/AppsScript 폴더는 새 설치에 사용하지 않는다.

## 매번 사용하는 방법

1. index.html을 Chrome·Edge 등 최신 브라우저에서 연다.
2. 웹앱 API 주소를 확인한다. 기존 프로젝트 주소가 기본 입력되어 있다.
3. 읽기 키에 PLAYTEST_READ_TOKEN을 넣고 시트 연결을 누른다.
4. 시트 새로고침은 추가된 로그만, 전체 다시 읽기는 처음부터 읽는다.

키와 로그는 열린 화면 메모리에만 보관한다. 키는 URL·HTML 파일·localStorage·sessionStorage·쿠키에 저장하지 않는다. 연결 해제는 분석 화면·키·이전 읽기 위치를 지운다. 화면을 다시 열면 다시 연결한다.

## 화면 수정 후

소스 HTML을 수정한 다음 프로젝트 루트에서 생성 스크립트를 실행한다. Node.js 외의 패키지는 필요 없다.

```powershell
node Tools/PlaytestLogging/GoogleSheets/build-dashboard.cjs
```

이 작업 환경에서는 다음 번들 Node.js도 사용할 수 있다.

```powershell
& 'C:\Users\leeso\.cache\codex-runtimes\codex-primary-runtime\dependencies\node\bin\node.exe' Tools/PlaytestLogging/GoogleSheets/build-dashboard.cjs
```

출력은 독립 화면인 Artifacts/PlaytestDashboard/index.html과 최초 서버 설치용 Api/Code.gs다. 생성 결과는 Git에서 제외하고 Tools 아래 소스를 버전 관리한다. 화면만 수정했다면 index.html만 다시 열거나 새로고침한다.

## API 계약

GET은 상태 JSON만 반환하고 시트·설정을 읽지 않는다. 데이터는 같은 /exec 주소에 다음 형태로 POST한다.

```json
{"action":"dashboard_read","readToken":"사용자가 입력한 키"}
```

정상 응답은 apiVersion:1, ok:true, page다. page는 sourceId·snapshotLastRow·startRow·nextRow·done·payloads·title·fetchedAtUtc를 포함한다. 원본 변경 시 resetRequired:true를 반환한다. 모든 페이지에서 키를 확인한다. action이 없는 게임 업로드는 기존 프로토콜을 유지한다.

브라우저는 Content-Type: text/plain;charset=utf-8의 단순 POST로 키를 JSON 본문에만 넣는다. 쿠키·Google 로그인 자격 증명을 보내지 않고 리디렉션을 따른다. no-cors·JSONP는 사용하지 않는다. 서버 예외 스택이나 비공개 설정은 응답에 넣지 않는다.

참고: [Content Service](https://developers.google.com/apps-script/guides/content), [웹앱 권한](https://developers.google.com/apps-script/guides/web), [기존 배포 업데이트](https://developers.google.com/apps-script/concepts/deployments).

## 화면과 통계

플레이 개요, 세션 타임라인, 퍼즐 분석, 실패·오류를 제공한다. 기간·버전·빌드·씬·퍼즐·검색으로 필터링하고 개발용 강제 클리어·검증용 세션을 기본 제외한다. 원본 Events·Sessions는 수정하지 않는다.

- 세션은 실행별 ID이며 날짜는 UTC 시작일이다. 같은 사람의 반복 플레이를 연결하지 않는다.
- 첫 진입부터 이미 풀린 퍼즐은 재열람으로 분리한다. 클리어와 실제 보상을 따로 센다.
- 클리어 시간은 퍼즐 방문 시간을 합산하며 앱 비활성 시간을 포함한다. 순서·방문 시간이 불완전하면 시간 표본에서 제외한다. n은 유효한 표본 수다.
- 명시된 left_unsolved만 미해결 종료로 세며 종료 미수신은 미완결로 표시한다. 충돌로 단정하지 않는다.
- 안내 메시지·처리된 아이템 사용·키패드 숫자 변경은 실패로 세지 않는다. 설치 여부는 진행 조건과 수량을 함께 확인한다.
- 오류 등급은 대소문자를 구분하지 않는다. 실제 수집기는 warning/error를 기록한다. 반복 억제·큐 누락 수를 표시한다.
- 최초 최대 2,000행·2Mi 문자씩 읽고 이후 추가된 행만 읽는다. 변경이 없으면 다운로드·분석을 생략한다. 조회 횟수와 소요 시간을 표시한다.
- 시트 교체·행 감소·마지막 읽은 행 변경은 전체 조회로 복구한다. 중간 행만 편집했다면 전체 다시 읽기가 필요하다. 수신 도중 원본을 정렬·편집·삭제하지 않는다.
- 모든 페이지 성공 후 화면을 교체한다. 실패 시 직전 완료 상태를 유지한다. 손상·중복·충돌·순서 누락을 표시한다.
- 오프라인에서는 Events CSV를 불러올 수 있다. 64MiB까지 지원하고 서버에 전송하지 않는다.

## 타임라인 그래프 읽기

세션 타임라인에서 세션을 선택하면 플레이 시작 후 경과 시간을 가로축으로 표시한다. 퍼즐은 첫 진입 순서로 행을 나누며 같은 퍼즐을 다시 열면 같은 행에 별도 막대가 생긴다. 막대 길이는 팝업을 열어 둔 시간이며 클리어 후 보상 대기 시간도 포함한다.

- 초록 막대는 클리어한 방문, 황색은 명시적인 미해결 종료, 회색은 이미 완료된 퍼즐의 재열람이다. 초록 다이아몬드는 해당 방문에서 처음 클리어가 확인된 시점이다.
- 점선은 종료 로그가 없는 방문이다. 다음 진입 또는 마지막 수신 시점까지 임시로 표시하며 실제 종료·이탈·충돌로 판단하지 않는다. 시간 역전도 점선과 설명으로 표시한다.
- 아이템 획득·수량 변경·사용, 진행 조건·단계·보상, 실패·오류·경고를 각각 별도 행의 점으로 표시한다. 실패한 아이템 사용은 실패 행에 표시한다. 인벤토리 스냅샷과 일반 도구 선택은 생략한다.
- 막대나 점을 클릭하면 해당 이벤트의 상세·직전 5개·직후 3개 로그를 확인한다. 겹친 점은 건수로 묶으며 클릭 후 개별 이벤트를 선택하거나 확대한다. 막대를 고르면 방문 시간·상태도 표시한다.
- 전체·확대·축소·이전·다음으로 시간 범위를 탐색한다. 선택한 시점을 중심으로 확대하고 최소 5초 범위까지 지원한다. 짧은 세션은 전체 길이까지만 확대한다. 시간축은 그래프 내부를 스크롤해도 위에 고정된다.
- 상단 씬·퍼즐 필터는 그래프에도 적용한다. 원본 행동 목록은 접혀 있으며 펼쳐서 분류·검색·실패 필터를 적용한다. 목록 필터는 그래프를 바꾸지 않는다.

경과 시간이 없는 이벤트는 세션 시작 시각 또는 유효한 경과 시간이 있는 로그를 기준으로 UTC 시각을 보완하고 표시한다. 모든 시간은 대기·앱 비활성 시간을 포함하며 실제 조작 시간이나 이동 경로를 추정하지 않는다. 그래프 조작은 메모리에 읽어 둔 로그만 사용하고 추가 API 요청을 보내지 않는다. 화면 변경이므로 Apps Script 재배포가 필요 없다.

## 검증

```powershell
node --test Tools/PlaytestLogging/GoogleSheets/dashboard.test.cjs Tools/PlaytestLogging/GoogleSheets/receiver.test.cjs
```

통계·인증·HTTP API·주소 검증·응답 시간 초과·증분 조회·원본 복구·기존 업로드·방문 그래프·클리어 시점·UTC 보완·확대 범위·이벤트 묶음을 포함한 54개 테스트가 통과했다. 생성된 HTML은 DOM 모의 환경에서도 SVG 생성·확대·이동·초기화·키보드 선택·묶인 이벤트 선택·목록 검색·연결 해제 시 화면 삭제를 확인했다. 실제 브라우저의 픽셀 렌더링 검증과 구분한다.

Unity와 같은 필드의 모의 1,717행(1,189,466문자)을 1회로 읽었고 이후 0행·추가 후 2행만 수신했다. 모의 시간은 실제 Google 성능 수치가 아니다.

이전 호스팅 UI에서 실제 903개 이벤트·7개 세션 조회를 확인했다. 독립 브라우저 페이지에서는 가짜 키로 현재 Google 웹앱에 POST하여 HTTP 200 인증 거절 JSON을 읽는 교차 출처 통신을 확인했다. 실제 키를 읽거나 시트에 쓰지 않았다. 새 조회 API의 실제 인증 조회는 서버 Code.gs 반영 후 확인한다.
