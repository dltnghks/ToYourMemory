# Development Build 로그와 Google Sheets 연결

전용 시트: [ToYourMemory 플레이 테스트 로그](https://docs.google.com/spreadsheets/d/1bSgsyAez0QUa9XWG6FTHtpWr-HQq8afcU45uHlimz6o/edit).

`Events`는 이벤트 원본, `Sessions`는 세션별 마지막 수신 순서·시각·시크릿 사용 여부와 재전송 체크포인트를 기록한다. 두 탭의 헤더와 `Sessions`의 체크포인트는 수신기가 관리한다.

배포된 웹앱 URL은 Unity 전송 설정 에셋의 `Endpoint Url`에 저장되어 있다.

## 최초 웹앱 배포

1. 위 시트에서 **확장 프로그램 > Apps Script**를 연다.
2. 기본 `Code.gs`를 프로젝트의 [Code.gs](../Tools/PlaytestLogging/GoogleSheets/Code.gs) 내용으로 바꾸고 저장한다.
3. Unity의 **ToYourMemory > Testing > Playtest Logs > Upload Settings**를 연다. 설정 에셋의 **Upload Token** 값을 복사한다.
4. Apps Script의 **프로젝트 설정 > 스크립트 속성**에 다음 값을 추가한다.

   | 속성 | 값 |
   | --- | --- |
   | `PLAYTEST_SPREADSHEET_ID` | `1bSgsyAez0QUa9XWG6FTHtpWr-HQq8afcU45uHlimz6o` |
   | `PLAYTEST_UPLOAD_TOKEN` | Unity 설정의 Upload Token과 같은 값 |

5. Apps Script 편집기로 돌아가 **setupPlaytestLogging** 함수를 한 번 실행하고 스프레드시트 접근을 승인한다. 기존 헤더가 맞는지 확인하고 시간대를 UTC로 설정한다.
6. **배포 > 새 배포 > 웹 앱**에서 **실행 사용자: 나**, **액세스 권한: 모든 사용자**로 배포한다. 시트 자체를 공개하거나 공유 권한을 바꿀 필요는 없다.
7. 배포 결과의 **`https://script.google.com/macros/s/.../exec`** 주소를 Unity 설정 에셋의 **Endpoint Url**에 넣는다. `/dev` 주소는 사용하지 않는다.

Apps Script 프로젝트의 명시적인 매니페스트가 필요하면 [appsscript.json](../Tools/PlaytestLogging/GoogleSheets/appsscript.json)을 사용한다. Sheets 접근만 포함하며 Drive 전체 접근이나 게임 클라이언트의 Google 로그인을 사용하지 않는다.

웹앱의 POST 처리와 실행 계정은 [Google 웹앱 문서](https://developers.google.com/apps-script/guides/web), JSON 응답 리디렉션은 [Content Service 문서](https://developers.google.com/apps-script/guides/content), 설정 저장은 [Script Properties 문서](https://developers.google.com/apps-script/guides/properties)를 따른다.

## 빌드와 전송

- **Development Build인 Player에서만** 수집한다. Unity Editor의 Play와 일반 Player에서는 수집기를 시작하지 않는다.
- 설정 원본은 `Assets/01.Scripts/Editor/PlaytestLogUploadSettings.asset`에 있다. 빌드 프로세서가 Development 옵션을 확인한 경우에만 생성한 설정 JSON을 Player의 StreamingAssets에 추가한다. 일반 빌드에는 이 전송 설정을 넣지 않는다.
- 설정 에셋과 해당 `.meta`는 공유 업로드 토큰을 포함하는 로컬 설정이므로 Git에서 제외한다. 새 작업 환경에서는 **ToYourMemory > Testing > Playtest Logs > Upload Settings**로 에셋을 생성하고, 배포된 수신기와 같은 Endpoint Url·Upload Token을 입력한다. 새로 생성된 임의 토큰은 기존 수신기의 토큰과 자동으로 일치하지 않는다.
- 설정이 비어 있으면 Development Build는 로컬 로그만 유지하고 경고한다. 실제 시트 전송에는 웹앱 배포와 Endpoint Url 설정이 모두 필요하다.
- 기본값은 **최대 50개 이벤트를 10초 간격**으로 전송한다. 대량 메시지는 약 128KiB 구간으로 나누어 읽는다. 업로드는 코루틴으로 처리하며 실패하더라도 게임 진행을 바꾸지 않는다.
- 로컬 JSONL 원본은 유지한다. 서버의 정상 응답과 배치 ID·세션 ID·수신 개수를 모두 확인한 뒤에만 `.uploaded.json` 체크포인트를 갱신한다.
- 통신 실패는 같은 배치로 최대 5회 재시도한다. 이후에는 이번 실행의 전송을 멈추고 다음 Development Player 실행에서 미전송 파일을 이어 보낸다. 인증·빌드 종류·순서 오류는 즉시 중단한다.
- 게임 내 종료 확인 팝업의 **종료하기**는 수집을 마감하고 대기 중인 진단·퍼즐 종료·`application_quit`·`session_end`를 파일에 저장한 뒤, 평소의 10초 전송 간격 없이 미전송 배치를 이어 보낸다. 평소의 2초 파일 flush 방식은 유지한다.
- 종료 버튼으로 시작한 전송은 **모든 미전송 배치의 수신 확인과 로컬 체크포인트 저장이 끝나야** 자동 종료한다. 로컬 마지막 저장 실패, 인증 거절, 큐 읽기 오류, 재시도 한도 도달, 30초 동안 수신 확인이 없는 경우에는 자동 종료하지 않고 팝업을 실패 상태로 전환한다. 정상 수신마다 30초 대기 기준을 갱신하므로 배치가 많다는 이유로 전체 전송을 조기에 중단하지 않는다.
- 실패 팝업에서는 **재시도**하거나 **바로 종료**를 명시적으로 선택할 수 있다. 바로 종료는 미전송 로그를 로컬에 보관한 채 종료하는 예외 경로이며, 수신 완료로 표시하지 않는다. 전송 중에는 확인·취소·닫기·뒤로 가기를 막아 중복 요청과 우발적 종료를 방지한다. 창이 포커스를 잃어도 전송 대기 중에는 백그라운드 실행을 유지한다.
- 창 닫기 등 `Application.wantsToQuit`로 직접 들어온 종료 요청은 기존의 최대 10초 전송 후 종료 방식을 유지한다. 게임 내 종료 버튼으로 전송 중이거나 실패 안내가 열린 동안에는 창 닫기도 자동 종료를 허용하지 않는다. 실패하거나 수신 확인이 끝나지 않은 데이터의 체크포인트는 전진시키지 않아 다음 Development Player 실행에서 다시 보낸다.
- 종료 보류는 Development Player에만 적용한다. Editor Play 종료는 수집 대상이 아니며, 운영체제의 강제 종료·충돌에서는 전송 완료를 보장하지 않는다. 플랫폼별 종료 보류 지원은 [Unity의 Application.wantsToQuit 문서](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Application-wantsToQuit.html)를 따른다.
- 기존 Editor 로그, 일반 빌드 로그, Development 여부가 없는 예전 형식의 파일은 업로드하지 않는다.

## 로그 시각화

로컬 `Artifacts/PlaytestDashboard/index.html`에서 웹앱 API 주소로 연결해 시트 로그를 공개 조회한다. 읽기 키 입력은 없다. Apps Script에는 `Artifacts/PlaytestDashboard/Api/Code.gs`를 반영하며 HTML은 올리지 않는다. 읽기 키를 사용하던 기존 배포는 새 합본 코드로 업데이트한다. 이후 화면·통계 수정에는 재배포가 필요 없다. [대시보드 안내](PlaytestDashboard.md)를 따른다. 기존 Unity 전송 설정과 POST 업로드 토큰 인증은 유지하고 Events CSV도 지원한다.

## 중복과 동시 수신

서버는 Script Lock으로 동시 요청을 직렬화하고, `session_id + sequence`로 중복을 판단한다. 이벤트 추가 후 세션 체크포인트 저장만 실패한 경우에는 마지막 체크포인트 이후 이벤트를 다시 확인해 중복 기록을 막는다. 응답이 유실되거나 로컬 체크포인트 갱신이 실패해도 같은 배치를 다시 보낼 수 있다.

`Sessions`는 수신 인덱스이므로 분석 결과를 쓰는 곳으로 사용하지 않는다. 별도 분석이 필요하면 이 두 탭을 원본으로 삼는 새 탭을 만든다. 수신 중 원본 행을 정렬·삭제하거나 체크포인트를 임의로 변경하면 순서 복구가 필요할 수 있다. 필터 보기는 원본 순서를 유지하는 방식으로 사용한다.

## 연결 확인

1. 배포 URL과 토큰을 설정하고 Development Build를 실행한다.
2. `Events`에 `session_start`가 들어오고, `Sessions`의 `last_sequence`가 증가하는지 확인한다.
3. 오프라인에서 실행한 뒤 다음 실행에 미전송 로그가 추가되는지 확인한다.
4. 같은 로그를 재전송해도 `Events`에 같은 세션·순서가 중복되지 않는지 확인한다.
5. Editor Play와 일반 빌드에서는 새 세션 파일이나 시트 데이터가 생기지 않는지 확인한다.
6. 다음 전송 주기가 오기 전에 게임 내 종료 버튼으로 정상 종료한다. 해당 세션의 마지막 `application_quit`·`session_end`가 수신된 뒤 종료되는지 확인한다. 오프라인에서는 종료되지 않고 실패 안내가 나타나야 하며, 연결을 복구해 재시도하거나 바로 종료를 명시적으로 선택한다. 창 닫기로 시작한 종료는 최대 10초 후 종료와 다음 실행 재전송을 별도로 확인한다.

Unity 측 검증은 `PlaytestLogUploadTests.cs`, 수신기 검증은 `node --test Tools/PlaytestLogging/GoogleSheets/receiver.test.cjs`로 수행한다. 단위 검증과 실제 배포된 Google 웹앱의 수신 확인은 별개다.

### 2026-10-18 연결 검증

- UnityWebRequest로 배포된 `/exec`에 시험 이벤트 2개를 POST하여 HTTP 200, `accepted: 2`, `duplicates: 0` 응답을 확인했다.
- 같은 배치를 재전송하여 HTTP 200, `accepted: 0`, `duplicates: 2` 응답을 확인했다.
- 시험 세션 ID는 `4014ae33db3343d68383159b6b256694`이며, `source: integration_verification`, `result: synthetic_test`, 플랫폼 `IntegrationVerification`으로 실제 플레이 데이터와 구분한다.
- 빌드 프로세서의 실제 BuildPlayerContext를 검사하여 일반 빌드에는 설정 파일 0개, Development Build에는 `PlaytestLogUpload.json` 1개가 추가됨을 확인했다. Editor에서는 수집이 비활성화된다.
- 이 확인은 웹앱 수신 응답과 빌드 설정 검사다. 연결된 Drive 계정의 시트 직접 읽기는 권한 오류(403)로 확인하지 못했으며, 실제 Development Player의 전체 플레이·오프라인 복구 검증은 별도다.

### 종료 버튼 수신 확인 검증

- 로그 관련 EditMode 테스트 38개가 통과했다. 마지막 버퍼 저장·중복 마감 방지에 더해, 전송 실패·응답 시간 초과·마지막 파일 저장 실패 시 종료 보류, 명시적인 바로 종료, 큐 읽기 오류, 팝업의 닫기 차단을 확인했다.
- Editor 검증 도구에서 프로그램 종료 호출을 콜백으로 대체하고 실제 `UploadBeforeQuit`·`UploadRoutine`을 구동했다. 시험 세션 `917957eb6f0f4d9ba0435dbe45cc781a`의 이벤트 8개를 배치 크기 2개로 나누어 약 12.77초 동안 전송했다. 마지막 `application_quit`·`session_end`까지 수신 확인과 체크포인트 저장이 끝난 뒤에만 종료 콜백이 실행됐으며 미전송 이벤트는 남지 않았다.
- 잘못된 시험용 토큰을 사용한 세션 `71f08cdac3fe489f8bddf018c72b317f`는 실제 웹앱의 인증 거절 후 `Failed` 상태가 됐다. 종료 콜백은 실행되지 않았고 원본 로그가 남았으며 수신 체크포인트도 생성되지 않았다. 실제 설정 에셋의 토큰은 변경하지 않았다.
- 기존 종료 팝업을 Preview Scene에서 렌더링하여 전송 중·실패 상태의 문구와 버튼을 확인했다. TMP 텍스트의 영역 초과는 없었으며 프리팹 에셋은 수정하지 않았다.
- 이 검증은 실제 배포된 웹앱을 사용했으나 Development Player 자체의 게임 내 종료 버튼·창 닫기를 실행한 검증은 아니다. 수정 사항을 포함한 새 Development Build에서 두 종료 경로를 확인한다.

Upload Token은 테스트 빌드용 공유 토큰이며 Google 계정 비밀번호·OAuth 토큰·서비스 계정 키가 아니다. 이 토큰을 일반 사용자용 인증 수단으로 사용하지 않는다.
