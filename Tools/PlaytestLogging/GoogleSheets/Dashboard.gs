// The deployed web app serves only the API. Dashboard HTML runs locally.
function doGet() {
  return json_({ apiVersion: 1, ok: true, service: 'ToYourMemory Playtest API' });
}

function getPlaytestDashboardPage(request) {
  const source = playtestDashboardSheet_(request);
  const sheet = source.sheet;
  request = request || {};
  const sourceId = source.spreadsheet.getId();
  if (request.expectedSourceId && request.expectedSourceId !== sourceId) return { resetRequired: true };
  const known = request.knownSnapshot;
  if (known) {
    if (!Number.isSafeInteger(known.lastRow) || known.lastRow < 1 || typeof known.lastPayload !== 'string' ||
        typeof known.sourceId !== 'string') throw new Error('잘못된 조회 상태입니다. 전체 다시 읽기를 눌러 주세요.');
    if (known.sourceId !== sourceId || known.lastRow > source.lastRow) return { resetRequired: true };
    if (known.lastRow > 1 && String(sheet.getRange(known.lastRow, 25, 1, 1).getValues()[0][0] || '') !== known.lastPayload) {
      return { resetRequired: true };
    }
  }
  const startRow = request.startRow === undefined ? (known ? known.lastRow + 1 : 2) : request.startRow;
  const snapshotLastRow = request.snapshotLastRow === undefined ? source.lastRow : request.snapshotLastRow;
  if (!Number.isSafeInteger(startRow) || startRow < 2 ||
      !Number.isSafeInteger(snapshotLastRow) || snapshotLastRow < 1 || startRow > snapshotLastRow + 1) {
    throw new Error('잘못된 페이지입니다. 새로고침해 주세요.');
  }
  if (source.lastRow < snapshotLastRow) return { resetRequired: true };
  const count = Math.min(2000, Math.max(0, snapshotLastRow - startRow + 1));
  const values = count ? sheet.getRange(startRow, 25, count, 1).getValues() : [];
  const payloads = [];
  let characters = 0;
  for (const row of values) {
    const payload = row[0] == null ? '' : String(row[0]);
    if (payloads.length && characters + payload.length > 2097152) break;
    payloads.push(payload);
    characters += payload.length;
  }
  const nextRow = startRow + payloads.length;
  return {
    title: source.spreadsheet.getName(), url: source.spreadsheet.getUrl(),
    sourceId, snapshotLastRow, startRow, nextRow, done: nextRow > snapshotLastRow,
    fetchedAtUtc: new Date().toISOString(), payloads
  };
}

function playtestDashboardSheet_(request) {
  const properties = PropertiesService.getScriptProperties().getProperties();
  const readToken = properties.PLAYTEST_READ_TOKEN;
  const uploadToken = properties.PLAYTEST_UPLOAD_TOKEN;
  if (!readToken || readToken.length < 32 || readToken.length > 256 || readToken === uploadToken) {
    throw new Error('PLAYTEST_READ_NOT_CONFIGURED');
  }
  if (!request || typeof request.readToken !== 'string' || request.readToken !== readToken) {
    throw new Error('PLAYTEST_READ_UNAUTHORIZED');
  }
  const spreadsheetId = properties.PLAYTEST_SPREADSHEET_ID;
  if (!spreadsheetId) throw new Error('PLAYTEST_SPREADSHEET_ID를 설정해 주세요.');
  const spreadsheet = SpreadsheetApp.openById(spreadsheetId);
  const sheet = spreadsheet.getSheetByName('Events');
  const lastRow = sheet ? sheet.getLastRow() : 0;
  const expected = ['session_id', 'sequence', 'event_name', 'payload_json'];
  if (!sheet || lastRow < 1 || sheet.getLastColumn() < 25) {
    throw new Error('Events 탭과 로그 헤더가 필요합니다. 먼저 로그 수신기를 설정해 주세요.');
  }
  const headers = sheet.getRange(1, 1, 1, 25).getValues()[0];
  if ([headers[2], headers[3], headers[4], headers[24]].some((value, i) => value !== expected[i])) {
    throw new Error('Events 헤더가 현재 로그 형식과 다릅니다. 원본 열 순서를 확인해 주세요.');
  }
  return { spreadsheet, sheet, lastRow };
}
