/**
 * ToYourMeomory dialogue data API.
 *
 * Install this file as a script bound to the dialogue Google Spreadsheet.
 * The script is read-only: it validates the four dialogue tabs and returns
 * normalized JSON for the Unity Editor importer.
 *
 * Web App endpoint:
 *   https://script.google.com/macros/s/{DEPLOYMENT_ID}/exec?mode=dialogue
 */

var CONFIG = {
  sheetNames: {
    groups: 'DialogueGroups',
    lines: 'DialogueLines',
    anchors: 'DialogueAnchors',
    events: 'DialogueEvents'
  },
  allowedOwnerTypes: ['WorldObject', 'PuzzleUI', 'NPC', 'Scene'],
  allowedPresentationTypes: ['FixedPanel', 'SpeechBubble'],
  allowedEventTimings: ['Before', 'After'],
  allowedEventTypes: [
    'ShowTutorial',
    'AcquireItem',
    'RemoveItem',
    'SetPlayerControl',
    'EnableInteraction',
    'DisableInteraction',
    'PlayAnimation',
    'PlaySound',
    'CompletePuzzle',
    'RevealClue',
    'ChangeScene',
    'StartDialogue'
  ],
  defaultPresentationType: 'FixedPanel'
};

function doGet(request) {
  var mode = request && request.parameter ? request.parameter.mode : 'dialogue';

  if (mode !== 'dialogue') {
    return jsonResponse_({
      success: false,
      errors: [{
        code: 'UNKNOWN_MODE',
        message: 'Unsupported mode: ' + mode
      }],
      warnings: []
    });
  }

  try {
    var data = loadDialogueData_();
    return jsonResponse_(data);
  } catch (error) {
    return jsonResponse_({
      success: false,
      schemaVersion: 1,
      generatedAt: new Date().toISOString(),
      groups: [],
      lines: [],
      anchors: [],
      events: [],
      errors: [{
        code: 'INTERNAL_ERROR',
        message: error && error.message ? error.message : String(error)
      }],
      warnings: []
    });
  }
}

function loadDialogueData_() {
  var spreadsheet = SpreadsheetApp.getActiveSpreadsheet();
  if (!spreadsheet) {
    throw new Error('This script must be bound to the dialogue spreadsheet.');
  }

  var errors = [];
  var warnings = [];
  var groups = readSheetObjects_(spreadsheet, CONFIG.sheetNames.groups, errors);
  var lines = readSheetObjects_(spreadsheet, CONFIG.sheetNames.lines, errors);
  var anchors = readSheetObjects_(spreadsheet, CONFIG.sheetNames.anchors, errors);
  var events = readSheetObjects_(spreadsheet, CONFIG.sheetNames.events, errors);

  normalizeGroups_(groups, warnings);
  normalizeLines_(lines, warnings);
  normalizeAnchors_(anchors);
  normalizeEvents_(events);

  validateData_(groups, lines, anchors, events, errors, warnings);

  stripInternalFields_(groups);
  stripInternalFields_(lines);
  stripInternalFields_(anchors);
  stripInternalFields_(events);

  return {
    success: errors.length === 0,
    schemaVersion: 1,
    generatedAt: new Date().toISOString(),
    groups: groups,
    lines: lines,
    anchors: anchors,
    events: events,
    errors: errors,
    warnings: warnings
  };
}

function readSheetObjects_(spreadsheet, sheetName, errors) {
  var sheet = spreadsheet.getSheetByName(sheetName);
  if (!sheet) {
    errors.push({
      code: 'MISSING_SHEET',
      sheet: sheetName,
      message: 'Required sheet not found: ' + sheetName
    });
    return [];
  }

  var values = sheet.getDataRange().getDisplayValues();
  if (!values || values.length === 0) {
    errors.push({
      code: 'EMPTY_SHEET',
      sheet: sheetName,
      message: 'Sheet has no rows: ' + sheetName
    });
    return [];
  }

  var headers = values[0].map(function (header) {
    return cleanString_(header).replace(/^\uFEFF/, '');
  });
  var headerErrors = validateHeaders_(sheetName, headers);
  Array.prototype.push.apply(errors, headerErrors);

  var rows = [];
  for (var rowIndex = 1; rowIndex < values.length; rowIndex++) {
    var row = values[rowIndex];
    if (isEmptyRow_(row)) {
      continue;
    }

    var object = {};
    for (var columnIndex = 0; columnIndex < headers.length; columnIndex++) {
      var header = headers[columnIndex];
      if (!header) {
        continue;
      }

      object[header] = cleanString_(row[columnIndex]);
    }

    // DialogueLines may contain a placeholder row with only an ID or note.
    // Ignore it when all actual dialogue fields are empty.
    if (sheetName === CONFIG.sheetNames.lines && isBlankDialogueLine_(object)) {
      continue;
    }

    object.__sheet = sheetName;
    object.__row = rowIndex + 1;
    rows.push(object);
  }

  return rows;
}

function isBlankDialogueLine_(line) {
  return !line.GroupId &&
    !line.Order &&
    !line.SpeakerId &&
    !line.Text;
}

function validateHeaders_(sheetName, headers) {
  var requiredHeaders = {
    DialogueGroups: ['GroupId'],
    DialogueLines: ['DialogueId', 'GroupId', 'Order', 'SpeakerId', 'Text'],
    DialogueAnchors: ['AnchorId', 'OwnerType', 'OwnerId'],
    DialogueEvents: ['EventId', 'EventType']
  };
  var errors = [];
  var required = requiredHeaders[sheetName] || [];

  required.forEach(function (header) {
    if (headers.indexOf(header) < 0) {
      errors.push({
        code: 'MISSING_HEADER',
        sheet: sheetName,
        field: header,
        message: 'Required header is missing: ' + header
      });
    }
  });

  var seen = {};
  headers.forEach(function (header) {
    if (!header) {
      return;
    }

    if (seen[header]) {
      errors.push({
        code: 'DUPLICATE_HEADER',
        sheet: sheetName,
        field: header,
        message: 'Duplicate header: ' + header
      });
    }

    seen[header] = true;
  });

  return errors;
}

function normalizeGroups_(groups, warnings) {
  groups.forEach(function (group) {
    group.DefaultPresentationType = group.DefaultPresentationType || CONFIG.defaultPresentationType;
    group.PauseGame = parseBoolean_(group.PauseGame, false);
  });
}

function normalizeLines_(lines, warnings) {
  lines.forEach(function (line) {
    line.Order = parseNumber_(line.Order);
    line.Emotion = line.Emotion || 'normal';
    line.EventTiming = line.EventId ? (line.EventTiming || 'After') : '';
    line.AnchorId = line.AnchorId || '';
    line.EventId = line.EventId || '';
  });
}

function normalizeAnchors_(anchors) {
  anchors.forEach(function (anchor) {
  });
}

function normalizeEvents_(events) {
  events.forEach(function (event) {
  });
}

function validateData_(groups, lines, anchors, events, errors, warnings) {
  validateUniqueIds_(groups, 'GroupId', 'DialogueGroups', errors);
  validateUniqueIds_(lines, 'DialogueId', 'DialogueLines', errors);
  validateUniqueIds_(anchors, 'AnchorId', 'DialogueAnchors', errors);
  validateUniqueIds_(events, 'EventId', 'DialogueEvents', errors);

  var groupIds = toIdSet_(groups, 'GroupId');
  var anchorIds = toIdSet_(anchors, 'AnchorId');
  var eventIds = toIdSet_(events, 'EventId');
  var groupById = toObjectById_(groups, 'GroupId');
  var orderByGroup = {};

  groups.forEach(function (group) {
    var location = rowLocation_(group);
    requireValue_(group, 'GroupId', location, errors);

    if (group.DefaultPresentationType &&
        CONFIG.allowedPresentationTypes.indexOf(group.DefaultPresentationType) < 0) {
      errors.push({
        code: 'INVALID_PRESENTATION_TYPE',
        sheet: location.sheet,
        row: location.row,
        field: 'DefaultPresentationType',
        value: group.DefaultPresentationType,
        message: 'DefaultPresentationType must be FixedPanel or SpeechBubble.'
      });
    }
  });

  lines.forEach(function (line) {
    var location = rowLocation_(line);

    requireValue_(line, 'DialogueId', location, errors);
    requireValue_(line, 'GroupId', location, errors);
    requireValue_(line, 'Order', location, errors);
    requireValue_(line, 'SpeakerId', location, errors);
    requireValue_(line, 'Text', location, errors);

    if (line.GroupId && !groupIds[line.GroupId]) {
      errors.push({
        code: 'UNKNOWN_GROUP_ID',
        sheet: location.sheet,
        row: location.row,
        field: 'GroupId',
        value: line.GroupId,
        message: 'DialogueLines.GroupId does not exist.'
      });
    }

    if (line.AnchorId && !anchorIds[line.AnchorId]) {
      errors.push({
        code: 'UNKNOWN_ANCHOR_ID',
        sheet: location.sheet,
        row: location.row,
        field: 'AnchorId',
        value: line.AnchorId,
        message: 'DialogueLines.AnchorId does not exist.'
      });
    }

    var group = line.GroupId ? groupById[line.GroupId] : null;
    if (group && group.DefaultPresentationType === 'SpeechBubble' && !line.AnchorId) {
      errors.push({
        code: 'MISSING_ANCHOR_FOR_SPEECH_BUBBLE',
        sheet: location.sheet,
        row: location.row,
        field: 'AnchorId',
        message: 'SpeechBubble requires AnchorId.'
      });
    }

    if (line.EventId && !eventIds[line.EventId]) {
      errors.push({
        code: 'UNKNOWN_EVENT_ID',
        sheet: location.sheet,
        row: location.row,
        field: 'EventId',
        value: line.EventId,
        message: 'DialogueLines.EventId does not exist.'
      });
    }

    if (line.EventTiming && CONFIG.allowedEventTimings.indexOf(line.EventTiming) < 0) {
      errors.push({
        code: 'INVALID_EVENT_TIMING',
        sheet: location.sheet,
        row: location.row,
        field: 'EventTiming',
        value: line.EventTiming,
        message: 'EventTiming must be Before or After.'
      });
    }

    if (!line.EventId && line.EventTiming) {
      warnings.push({
        code: 'EVENT_TIMING_WITHOUT_EVENT',
        sheet: location.sheet,
        row: location.row,
        field: 'EventTiming',
        message: 'EventTiming is set but EventId is empty.'
      });
    }

    if (line.GroupId && line.Order !== null) {
      var orderKey = line.GroupId + '|' + line.Order;
      if (orderByGroup[orderKey]) {
        errors.push({
          code: 'DUPLICATE_GROUP_ORDER',
          sheet: location.sheet,
          row: location.row,
          field: 'Order',
          value: line.Order,
          message: 'Order is duplicated inside the same GroupId.'
        });
      }
      orderByGroup[orderKey] = true;
    }
  });

  anchors.forEach(function (anchor) {
    var location = rowLocation_(anchor);
    requireValue_(anchor, 'AnchorId', location, errors);
    requireValue_(anchor, 'OwnerType', location, errors);
    requireValue_(anchor, 'OwnerId', location, errors);

    if (anchor.OwnerType && CONFIG.allowedOwnerTypes.indexOf(anchor.OwnerType) < 0) {
      errors.push({
        code: 'INVALID_OWNER_TYPE',
        sheet: location.sheet,
        row: location.row,
        field: 'OwnerType',
        value: anchor.OwnerType,
        message: 'OwnerType is not supported.'
      });
    }
  });

  events.forEach(function (event) {
    var location = rowLocation_(event);
    requireValue_(event, 'EventId', location, errors);
    requireValue_(event, 'EventType', location, errors);

    if (event.EventType && CONFIG.allowedEventTypes.indexOf(event.EventType) < 0) {
      errors.push({
        code: 'INVALID_EVENT_TYPE',
        sheet: location.sheet,
        row: location.row,
        field: 'EventType',
        value: event.EventType,
        message: 'EventType is not supported.'
      });
    }
  });
}

function validateUniqueIds_(rows, field, sheetName, errors) {
  var seen = {};
  rows.forEach(function (row) {
    var value = row[field];
    if (!value) {
      return;
    }

    if (seen[value]) {
      errors.push({
        code: 'DUPLICATE_ID',
        sheet: sheetName,
        row: row.__row,
        field: field,
        value: value,
        message: field + ' is duplicated.'
      });
    }

    seen[value] = true;
  });
}

function requireValue_(row, field, location, errors) {
  if (row[field] === undefined || row[field] === null || row[field] === '') {
    errors.push({
      code: 'MISSING_VALUE',
      sheet: location.sheet,
      row: location.row,
      field: field,
      message: field + ' is required.'
    });
  }
}

function toIdSet_(rows, field) {
  var set = {};
  rows.forEach(function (row) {
    if (row[field]) {
      set[row[field]] = true;
    }
  });
  return set;
}

function toObjectById_(rows, field) {
  var result = {};
  rows.forEach(function (row) {
    if (row[field]) {
      result[row[field]] = row;
    }
  });
  return result;
}

function rowLocation_(row) {
  return {
    sheet: row.__sheet || '',
    row: row.__row || 0
  };
}

function stripInternalFields_(rows) {
  rows.forEach(function (row) {
    delete row.__sheet;
    delete row.__row;
  });
}

function isEmptyRow_(row) {
  return row.every(function (value) {
    return cleanString_(value) === '';
  });
}

function cleanString_(value) {
  return value === null || value === undefined ? '' : String(value).trim();
}

function parseBoolean_(value, defaultValue) {
  var normalized = cleanString_(value).toLowerCase();
  if (!normalized) {
    return defaultValue;
  }

  if (['true', '1', 'yes', 'y'].indexOf(normalized) >= 0) {
    return true;
  }

  if (['false', '0', 'no', 'n'].indexOf(normalized) >= 0) {
    return false;
  }

  return defaultValue;
}

function parseNumber_(value) {
  var normalized = cleanString_(value);
  if (!normalized) {
    return null;
  }

  var number = Number(normalized);
  return isNaN(number) ? null : number;
}

function jsonResponse_(payload) {
  return ContentService
    .createTextOutput(JSON.stringify(payload))
    .setMimeType(ContentService.MimeType.JSON);
}
