const EVENT_HEADERS = [
  'received_at_utc', 'event_at_utc', 'session_id', 'sequence', 'event_name', 'scene',
  'puzzle_id', 'item_id', 'target_id', 'result', 'reason', 'value', 'quantity',
  'duration_seconds', 'player_x', 'player_y', 'player_z', 'used_development_clear',
  'game_state', 'popup', 'average_fps', 'worst_frame_ms', 'severity', 'source', 'payload_json'
];
const SESSION_HEADERS = [
  'session_id', 'last_sequence', 'last_scanned_event_row', 'last_received_at_utc',
  'used_development_clear', 'app_version', 'platform'
];

function setupPlaytestLogging() {
  const bound = SpreadsheetApp.getActiveSpreadsheet();
  if (!bound) throw new Error('Run setupPlaytestLogging from the bound spreadsheet editor.');
  const properties = PropertiesService.getScriptProperties();
  const spreadsheetId = properties.getProperty('PLAYTEST_SPREADSHEET_ID') || (bound && bound.getId());
  if (!spreadsheetId) throw new Error('Set PLAYTEST_SPREADSHEET_ID in Script Properties.');
  if (!properties.getProperty('PLAYTEST_UPLOAD_TOKEN')) throw new Error('Set PLAYTEST_UPLOAD_TOKEN in Script Properties.');
  const spreadsheet = SpreadsheetApp.openById(spreadsheetId);
  properties.setProperty('PLAYTEST_SPREADSHEET_ID', spreadsheetId);
  spreadsheet.setSpreadsheetTimeZone('Etc/UTC');
  initializeSheet_(spreadsheet, 'Events', EVENT_HEADERS);
  initializeSheet_(spreadsheet, 'Sessions', SESSION_HEADERS);
  return spreadsheet.getUrl();
}

function doPost(e) {
  let request;
  try {
    if (!e || !e.postData || typeof e.postData.contents !== 'string' || e.postData.contents.length > 524288) {
      return json_({ ok: false, error: 'invalid_payload' });
    }
    request = JSON.parse(e.postData.contents);
  } catch (_) {
    return json_({ ok: false, error: 'invalid_payload' });
  }
  if (!request || typeof request !== 'object') return json_({ ok: false, error: 'invalid_payload' });
  if (request.action === 'dashboard_read') {
    try {
      if (typeof getPlaytestDashboardPage !== 'function') throw new Error('PLAYTEST_READ_NOT_INSTALLED');
      return json_({ apiVersion: 1, ok: true, page: getPlaytestDashboardPage(request) });
    } catch (error) {
      const publicErrors = ['PLAYTEST_READ_UNAUTHORIZED', 'PLAYTEST_READ_NOT_CONFIGURED', 'PLAYTEST_READ_NOT_INSTALLED'];
      return json_({ apiVersion: 1, ok: false, error: publicErrors.includes(error.message) ? error.message : 'PLAYTEST_READ_FAILED' });
    }
  }
  const properties = PropertiesService.getScriptProperties();
  const token = properties.getProperty('PLAYTEST_UPLOAD_TOKEN');
  const spreadsheetId = properties.getProperty('PLAYTEST_SPREADSHEET_ID');
  if (!token || !spreadsheetId || request.uploadToken !== token) return json_({ ok: false, error: 'unauthorized' });
  if (request.developmentBuild !== true || request.editor !== false) return json_({ ok: false, error: 'wrong_build' });
  if (!validRequest_(request)) return json_({ ok: false, error: 'invalid_payload' });

  const lock = LockService.getScriptLock();
  if (!lock.tryLock(5000)) return json_({ ok: false, error: 'busy' });
  try {
    const spreadsheet = SpreadsheetApp.openById(spreadsheetId);
    const events = spreadsheet.getSheetByName('Events');
    const sessions = spreadsheet.getSheetByName('Sessions');
    if (!hasHeaders_(events, EVENT_HEADERS) || !hasHeaders_(sessions, SESSION_HEADERS)) {
      return json_({ ok: false, error: 'schema_mismatch' });
    }
    const sessionRow = findSessionRow_(sessions, request.sessionId);
    const previous = sessionRow ? sessions.getRange(sessionRow, 1, 1, SESSION_HEADERS.length).getValues()[0] : [];
    let highestSequence = Number(previous[1]) || 0;
    let lastScannedRow = Number(previous[2]) || 1;
    const lastEventRow = events.getLastRow();
    if (lastScannedRow < 1 || lastScannedRow > lastEventRow) {
      highestSequence = 0;
      lastScannedRow = 1;
    }

    // Recover an append that succeeded before its session checkpoint was committed.
    if (lastEventRow > lastScannedRow) {
      const tail = events.getRange(lastScannedRow + 1, 3, lastEventRow - lastScannedRow, 2).getValues();
      for (const row of tail) {
        if (row[0] === request.sessionId) highestSequence = Math.max(highestSequence, Number(row[1]) || 0);
      }
    }
    const fresh = request.entries.filter(entry => entry.sequence > highestSequence);
    if (fresh.length && fresh[0].sequence !== highestSequence + 1) return json_({ ok: false, error: 'sequence_gap' });
    const now = new Date();
    if (fresh.length) {
      const rows = fresh.map(entry => eventRow_(entry, now));
      ensureRows_(events, lastEventRow + rows.length);
      events.getRange(lastEventRow + 1, 1, rows.length, EVENT_HEADERS.length).setValues(rows);
      events.getRange(lastEventRow + 1, 1, rows.length, 2).setNumberFormat('yyyy-mm-dd hh:mm:ss');
      SpreadsheetApp.flush();
      highestSequence = fresh[fresh.length - 1].sequence;
    }
    const header = request.entries.find(entry => entry.eventName === 'session_start');
    const environment = header && header.environment;
    const usedDevelopmentClear = previous[4] === true || request.entries.some(entry => entry.usedDevelopmentClear === true);
    const row = sessionRow || sessions.getLastRow() + 1;
    ensureRows_(sessions, row);
    sessions.getRange(row, 1, 1, SESSION_HEADERS.length).setValues([[
      request.sessionId, highestSequence, events.getLastRow(), now, usedDevelopmentClear,
      safeText_(environment ? environment.appVersion : previous[5] || ''),
      safeText_(environment ? environment.platform : previous[6] || '')
    ]]);
    sessions.getRange(row, 4).setNumberFormat('yyyy-mm-dd hh:mm:ss');
    SpreadsheetApp.flush();
    return json_({ ok: true, batchId: request.batchId, sessionId: request.sessionId,
      accepted: fresh.length, duplicates: request.entries.length - fresh.length });
  } catch (_) {
    return json_({ ok: false, error: 'temporary_failure' });
  } finally {
    lock.releaseLock();
  }
}

function validRequest_(request) {
  if (request.protocolVersion !== 1 || typeof request.sessionId !== 'string' ||
      !/^[a-f0-9]{32}$/.test(request.sessionId) || !Array.isArray(request.entries) ||
      !request.entries.length || request.entries.length > 50) return false;
  let previous = request.entries[0] && request.entries[0].sequence - 1;
  for (const entry of request.entries) {
    if (!entry || entry.sessionId !== request.sessionId || !Number.isSafeInteger(entry.sequence) ||
        entry.sequence < 1 || entry.sequence !== previous + 1 || typeof entry.eventName !== 'string' ||
        !/^[a-z][a-z0-9_]{0,63}$/.test(entry.eventName) || typeof entry.utcTime !== 'string' ||
        !Number.isFinite(Date.parse(entry.utcTime)) || JSON.stringify(entry).length > 45000) return false;
    if (entry.eventName === 'session_start' && (!entry.environment ||
        entry.environment.developmentBuild !== true || entry.environment.editor !== false)) return false;
    previous = entry.sequence;
  }
  return request.batchId === request.sessionId + ':' + request.entries[0].sequence + ':' + previous;
}

function eventRow_(entry, now) {
  const position = entry.hasPlayerPosition && entry.playerPosition ? entry.playerPosition : {};
  return [now, new Date(entry.utcTime), entry.sessionId, entry.sequence,
    safeText_(entry.eventName), safeText_(entry.scene), safeText_(entry.puzzleId), safeText_(entry.itemId),
    safeText_(entry.targetId), safeText_(entry.result), safeText_(entry.reason), safeText_(entry.value),
    number_(entry.quantity), number_(entry.durationSeconds), number_(position.x), number_(position.y), number_(position.z),
    entry.usedDevelopmentClear === true, safeText_(entry.gameState), safeText_(entry.popup),
    number_(entry.averageFps), number_(entry.worstFrameMs), safeText_(entry.severity), safeText_(entry.source),
    JSON.stringify(entry)];
}

function safeText_(value) {
  const text = value == null ? '' : String(value).replace(/\u0000/g, '');
  return /^[=+\-@\t\r]/.test(text) ? "'" + text : text;
}

function number_(value) {
  return typeof value === 'number' && Number.isFinite(value) ? value : '';
}

function findSessionRow_(sheet, id) {
  const count = sheet.getLastRow() - 1;
  if (count < 1) return 0;
  const match = sheet.getRange(2, 1, count, 1).createTextFinder(id).matchEntireCell(true).findNext();
  return match ? match.getRow() : 0;
}

function hasHeaders_(sheet, headers) {
  return sheet && sheet.getLastRow() >= 1 &&
    sheet.getRange(1, 1, 1, headers.length).getValues()[0].every((value, index) => value === headers[index]);
}

function ensureRows_(sheet, required) {
  if (required > sheet.getMaxRows()) sheet.insertRowsAfter(sheet.getMaxRows(), required - sheet.getMaxRows());
}

function initializeSheet_(spreadsheet, name, headers) {
  const sheet = spreadsheet.getSheetByName(name) || spreadsheet.insertSheet(name);
  if (sheet.getLastRow() === 0) sheet.getRange(1, 1, 1, headers.length).setValues([headers]);
  if (!hasHeaders_(sheet, headers)) throw new Error('Unexpected headers in ' + name);
  sheet.setFrozenRows(1);
  sheet.getRange(1, 1, 1, headers.length).setBackground('#f1f3f4').setFontWeight('bold');
}

function json_(value) {
  return ContentService.createTextOutput(JSON.stringify(value)).setMimeType(ContentService.MimeType.JSON);
}
