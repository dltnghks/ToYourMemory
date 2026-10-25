const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const test = require('node:test');
const code = fs.readFileSync(__dirname + '/Code.gs', 'utf8');

function createReceiver() {
  const state = { failCheckpoint: false, busy: false, released: 0, unbound: false };
  class Sheet {
    constructor(name) { this.name = name; this.rows = []; this.maximumRows = 1000; }
    getLastRow() { return this.rows.length; }
    getLastColumn() { return Math.max(0, ...this.rows.map(row => row.length)); }
    getMaxRows() { return this.maximumRows; }
    insertRowsAfter(_, count) { this.maximumRows += count; }
    setFrozenRows() {}
    getRange(row, column, rowCount = 1, columnCount = 1) {
      const sheet = this;
      return {
        getValues() { return Array.from({ length: rowCount }, (_, i) => Array.from({ length: columnCount }, (_, j) => sheet.rows[row - 1 + i]?.[column - 1 + j] ?? '')); },
        setValues(values) {
          if (sheet.name === 'Sessions' && row > 1 && state.failCheckpoint) { state.failCheckpoint = false; throw new Error('checkpoint write failed'); }
          assert.equal(values.length, rowCount);
          for (let i = 0; i < rowCount; i++) {
            assert.equal(values[i].length, columnCount);
            sheet.rows[row - 1 + i] ??= [];
            for (let j = 0; j < columnCount; j++) sheet.rows[row - 1 + i][column - 1 + j] = values[i][j];
          }
          return this;
        },
        setNumberFormat() { return this; },
        setBackground() { return this; },
        setFontWeight() { return this; },
        createTextFinder(value) { return { matchEntireCell() { return this; }, findNext() {
          for (let i = row - 1; i < row - 1 + rowCount; i++) if (sheet.rows[i]?.[column - 1] === value) return { getRow: () => i + 1 };
          return null;
        } }; }
      };
    }
  }
  const spreadsheet = {
    sheets: new Map(), getId: () => 'test-sheet', getName: () => 'Playtest', getUrl: () => 'https://example.invalid/test-sheet',
    getSheetByName(name) { return this.sheets.get(name); },
    insertSheet(name) { const sheet = new Sheet(name); this.sheets.set(name, sheet); return sheet; },
    setSpreadsheetTimeZone() {}
  };
  const properties = new Map([['PLAYTEST_SPREADSHEET_ID', 'test-sheet'], ['PLAYTEST_UPLOAD_TOKEN', 'test-token']]);
  const context = {
    PropertiesService: { getScriptProperties: () => ({ getProperties: () => Object.fromEntries(properties), getProperty: key => properties.get(key), setProperty: (key, value) => properties.set(key, value) }) },
    SpreadsheetApp: { getActiveSpreadsheet: () => state.unbound ? null : spreadsheet, openById: () => spreadsheet, flush() {} },
    LockService: { getScriptLock: () => ({ tryLock: () => !state.busy, releaseLock: () => state.released++ }) },
    ContentService: { MimeType: { JSON: 'json' }, createTextOutput: content => ({ setMimeType() { return this; }, getContent: () => content }) }
  };
  vm.createContext(context);
  vm.runInContext(code, context);
  context.setupPlaytestLogging();
  return { state, spreadsheet, context, send(value) {
    return JSON.parse(context.doPost({ postData: { contents: JSON.stringify(value) } }).getContent());
  } };
}

const sessionId = 'a'.repeat(32);
function entry(sequence, id = sessionId) {
  return { sessionId: id, sequence, utcTime: '2026-01-01T00:00:00.000Z', eventName: sequence === 1 ? 'session_start' : 'test_marker',
    environment: sequence === 1 ? { developmentBuild: true, editor: false, appVersion: 'test', platform: 'test' } : undefined };
}
function batch(entries = [entry(1), entry(2)]) {
  return { protocolVersion: 1, developmentBuild: true, editor: false, uploadToken: 'test-token',
    sessionId: entries[0].sessionId, batchId: `${entries[0].sessionId}:${entries[0].sequence}:${entries.at(-1).sequence}`, entries };
}

test('appends a batch and acknowledges session and counts', () => {
  const receiver = createReceiver();
  const result = receiver.send(batch());
  assert.equal(result.ok, true);
  assert.equal(result.accepted, 2);
  assert.equal(result.duplicates, 0);
  assert.equal(receiver.spreadsheet.getSheetByName('Events').getLastRow(), 3);
  assert.equal(receiver.spreadsheet.getSheetByName('Sessions').rows[1][1], 2);
});
test('web app RPC cannot invoke the editor-only setup function', () => {
  const receiver = createReceiver();
  receiver.state.unbound = true;
  const before = JSON.stringify([...receiver.spreadsheet.sheets].map(([name, sheet]) => [name, sheet.rows]));
  assert.throws(() => receiver.context.setupPlaytestLogging(), /bound spreadsheet editor/);
  assert.equal(JSON.stringify([...receiver.spreadsheet.sheets].map(([name, sheet]) => [name, sheet.rows])), before);
});
test('duplicate delivery does not append rows', () => {
  const receiver = createReceiver();
  receiver.send(batch());
  const repeated = receiver.send(batch());
  assert.equal(repeated.accepted, 0);
  assert.equal(repeated.duplicates, 2);
  assert.equal(receiver.spreadsheet.getSheetByName('Events').getLastRow(), 3);
});
test('recovers appends whose checkpoint write failed', () => {
  const receiver = createReceiver();
  receiver.state.failCheckpoint = true;
  assert.equal(receiver.send(batch()).error, 'temporary_failure');
  const retried = receiver.send(batch());
  assert.equal(retried.ok, true);
  assert.equal(retried.accepted, 0);
  assert.equal(retried.duplicates, 2);
  assert.equal(receiver.spreadsheet.getSheetByName('Events').getLastRow(), 3);
  assert.equal(receiver.state.released, 2);
});
test('handles interleaved sessions and preserves assisted-run flag', () => {
  const receiver = createReceiver();
  receiver.send(batch());
  receiver.send(batch([entry(1, 'b'.repeat(32))]));
  const next = entry(3); next.usedDevelopmentClear = true;
  assert.equal(receiver.send(batch([next])).accepted, 1);
  assert.equal(receiver.spreadsheet.getSheetByName('Sessions').rows[1][1], 3);
  assert.equal(receiver.spreadsheet.getSheetByName('Sessions').rows[1][4], true);
});
test('rejects invalid token without writing', () => {
  const receiver = createReceiver(); const request = batch(); request.uploadToken = 'wrong';
  assert.equal(receiver.send(request).error, 'unauthorized');
  assert.equal(receiver.spreadsheet.getSheetByName('Events').getLastRow(), 1);
});

test('public dashboard reads do not authorize uploads or modify stored rows', () => {
  const receiver = createReceiver();
  vm.runInContext(fs.readFileSync(__dirname + '/Dashboard.gs', 'utf8'), receiver.context);
  const empty = receiver.send({ action: 'dashboard_read' });
  assert.equal(empty.ok, true);
  assert.equal(empty.page.payloads.length, 0);
  for (const uploadToken of [undefined, '', 'wrong']) {
    const request = batch();
    if (uploadToken === undefined) delete request.uploadToken;
    else request.uploadToken = uploadToken;
    assert.equal(receiver.send(request).error, 'unauthorized');
    assert.equal(receiver.spreadsheet.getSheetByName('Events').getLastRow(), 1);
    assert.equal(receiver.spreadsheet.getSheetByName('Sessions').getLastRow(), 1);
  }
  assert.equal(receiver.send(batch()).accepted, 2);
  const before = JSON.stringify([...receiver.spreadsheet.sheets].map(([name, sheet]) => [name, sheet.rows]));
  const read = receiver.send({ action: 'dashboard_read' });
  assert.equal(read.ok, true);
  assert.equal(read.page.payloads.length, 2);
  assert.equal(read.page.payloads.some(payload => payload.includes('uploadToken')), false);
  assert.equal(JSON.stringify([...receiver.spreadsheet.sheets].map(([name, sheet]) => [name, sheet.rows])), before);
});
test('rejects Editor and nondevelopment uploads', () => {
  const receiver = createReceiver(); const editor = batch(); editor.editor = true;
  assert.equal(receiver.send(editor).error, 'wrong_build');
  const release = batch(); release.developmentBuild = false;
  assert.equal(receiver.send(release).error, 'wrong_build');
  const falseHeader = batch(); falseHeader.entries[0].environment.editor = true;
  assert.equal(receiver.send(falseHeader).error, 'invalid_payload');
});
test('rejects missing sequences', () => {
  const receiver = createReceiver(); receiver.send(batch([entry(1)]));
  assert.equal(receiver.send(batch([entry(3)])).error, 'sequence_gap');
  assert.equal(receiver.spreadsheet.getSheetByName('Events').getLastRow(), 2);
});
test('stores formula-like input as text while retaining raw payload', () => {
  const receiver = createReceiver(); const request = batch(); request.entries[1].reason = '=1+1';
  receiver.send(request);
  const row = receiver.spreadsheet.getSheetByName('Events').rows[2];
  assert.equal(row[10], "'=1+1");
  assert.equal(JSON.parse(row[24]).reason, '=1+1');
});
test('rejects unexpected sheet schema without appending', () => {
  const receiver = createReceiver(); receiver.spreadsheet.getSheetByName('Events').rows[0][0] = 'changed';
  assert.equal(receiver.send(batch()).error, 'schema_mismatch');
  assert.equal(receiver.spreadsheet.getSheetByName('Events').getLastRow(), 1);
});
test('handles malformed root, oversized batches, and a busy receiver', () => {
  const receiver = createReceiver();
  assert.equal(receiver.send(null).error, 'invalid_payload');
  assert.equal(receiver.send(batch(Array.from({ length: 51 }, (_, i) => entry(i + 1)))).error, 'invalid_payload');
  receiver.state.busy = true;
  assert.equal(receiver.send(batch()).error, 'busy');
});
