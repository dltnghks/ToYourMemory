const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const test = require('node:test');
const modelSource = fs.readFileSync(path.join(__dirname, 'DashboardModel.html'), 'utf8').replace(/^<script>\s*|\s*<\/script>\s*$/g, '');
const context = vm.createContext({ URL, AbortController, setTimeout, clearTimeout });
vm.runInContext(modelSource, context);
const model = vm.runInContext('PlaytestAnalytics', context);
const plain = object => JSON.parse(JSON.stringify(object));

function entry(sequence, eventName, fields = {}) {
  return { schemaVersion: 1, sessionId: 'a'.repeat(32), sequence, eventName,
    utcTime: new Date(Date.UTC(2026, 9, 19, 0, 0, sequence)).toISOString(), elapsedSeconds: sequence,
    scene: 'Chap_01', ...fields };
}
function puzzleEvents(id = 'attic_ladder') {
  return [
    entry(1, 'session_start', { environment: { appVersion: '0.1', buildGuid: 'build-a', platform: 'WindowsPlayer' } }),
    entry(2, 'puzzle_open', { puzzleId: id, result: 'Available', elapsedSeconds: 10 }),
    entry(3, 'puzzle_close', { puzzleId: id, result: 'InProgress', reason: 'left_unsolved', elapsedSeconds: 30, durationSeconds: 20 }),
    entry(4, 'puzzle_open', { puzzleId: id, result: 'InProgress', elapsedSeconds: 90 }),
    entry(5, 'puzzle_state', { puzzleId: id, result: 'Solved', elapsedSeconds: 120 }),
    entry(6, 'puzzle_rewarded', { puzzleId: id, elapsedSeconds: 125 }),
    entry(7, 'puzzle_close', { puzzleId: id, result: 'Rewarded', reason: 'solved', durationSeconds: 40, elapsedSeconds: 130 }),
    entry(8, 'session_end', { elapsedSeconds: 140 })
  ];
}

test('sorts by sequence, removes duplicate delivery and reports conflicts and bad schemas', () => {
  const data = model.parsePayloads([JSON.stringify(entry(2, 'session_end')), JSON.stringify(entry(1, 'session_start')),
    JSON.stringify(entry(2, 'session_end')), JSON.stringify(entry(2, 'session_end', { result: 'conflict' })),
    '{broken', JSON.stringify(entry(3, 'test_marker', { schemaVersion: 99 })), JSON.stringify(entry(0, 'bad'))]);
  assert.deepEqual(plain(data.health), { invalid: 2, unsupported: 1, duplicates: 2, conflicts: 1 });
  assert.deepEqual(plain(data.sessions[0].events.map(event => event.sequence)), [1, 2]);
  assert.equal(data.sessions[0].hasEnd, true);
});

test('detects missing records without declaring a crash', () => {
  const session = model.parsePayloads([entry(4, 'puzzle_open'), entry(6, 'puzzle_close')]).sessions[0];
  assert.equal(session.missing, 4);
  assert.equal(session.hasStart, false);
  assert.equal(session.hasEnd, false);
  assert.equal('crashed' in session, false);
});

test('excludes an entire assisted session including events preceding the shortcut', () => {
  const sessions = model.parsePayloads([...puzzleEvents(), entry(9, 'development_clear')]).sessions;
  assert.equal(sessions[0].assisted, true);
  assert.equal(model.selectSessions(sessions, { excludeAssisted: true }).length, 0);
  assert.equal(model.selectSessions(sessions, {}).length, 1);
});

test('filters synthetic, restored, version, build, scene, puzzle and UTC start date', () => {
  const sessions = model.parsePayloads([...puzzleEvents(), entry(9, 'session_restored')]).sessions;
  assert.equal(model.selectSessions(sessions, { version: '0.1', build: 'build-a', scene: 'Chap_01', puzzle: 'attic_ladder', from: '2026-10-19', to: '2026-10-19' }).length, 1);
  for (const filter of [{ build: 'other' }, { excludeRestored: true }, { from: '2026-10-20' }, { scene: 'Chap_02' }, { puzzle: 'other' }]) {
    assert.equal(model.selectSessions(sessions, filter).length, 0);
  }
  const synthetic = model.parsePayloads([entry(1, 'session_start', { environment: { platform: 'IntegrationVerification' } })]).sessions;
  assert.equal(model.selectSessions(synthetic, { excludeSynthetic: true }).length, 0);
});

test('filters session start hour in UTC including midnight', () => {
  const sessions = model.parsePayloads([entry(1, 'session_start', { utcTime: '2026-10-19T00:30:00Z' }),
    entry(1, 'session_start', { sessionId: 'b'.repeat(32), utcTime: '2026-10-19T23:30:00Z' })]).sessions;
  assert.equal(model.selectSessions(sessions, { hour: '00' })[0].id, 'a'.repeat(32));
  assert.equal(model.selectSessions(sessions, { hour: '23' })[0].id, 'b'.repeat(32));
  assert.equal(model.selectSessions(sessions, { hour: '12' }).length, 0);
});

test('position events require valid recorded coordinates and keep scenes separate', () => {
  const events = [entry(1, 'session_start', { hasPlayerPosition: false, playerPosition: { x: 0, z: 0 } }),
    entry(2, 'world_click', { hasPlayerPosition: true, playerPosition: { x: 4, z: 7 } }),
    entry(3, 'world_click', { scene: 'Chap_02', hasPlayerPosition: true, playerPosition: { x: -3, z: 5 } }),
    entry(4, 'world_click', { hasPlayerPosition: true, playerPosition: { x: 1 } })];
  const session = model.parsePayloads(events).sessions[0];
  assert.deepEqual(plain(model.positionEvents(session).map(event => event.sequence)), [2, 3]);
  assert.deepEqual(plain(model.positionEvents(session, 'Chap_01').map(event => event.sequence)), [2]);
  assert.deepEqual(plain(model.positionEvents(session, 'Chap_02').map(event => event.sequence)), [3]);
});

test('infers interaction sequence from mapped targets, merges click and open, and breaks at unknown interactions', () => {
  const events = [entry(1, 'session_start'),
    entry(2, 'world_click', { result: 'dispatched', source: 'CH01_Map/Gameplay/Curtain' }),
    entry(3, 'puzzle_open', { puzzleId: 'attic_curtains', source: 'CH01_Map/Gameplay/Curtain' }),
    entry(4, 'world_click', { result: 'dispatched', source: 'unknown' }),
    entry(5, 'puzzle_open', { puzzleId: 'attic_ladder' }),
    entry(6, 'world_click', { result: 'ignored', source: 'CH01_Map/Gameplay/Curtain' }),
    entry(7, 'puzzle_open', { scene: 'Chap_02', puzzleId: 'attic_curtains' })];
  const trail = model.interactionTrail(model.parsePayloads(events).sessions[0]);
  assert.deepEqual(plain(trail.points.map(point => [point.event.sequence, point.anchor.name, point.breakBefore])),
    [[3, '커튼', false], [5, '사다리', true]]);
  assert.equal(trail.skipped, 1);
});

test('maps NPC clicks as approximate and keeps unattributed dialogue off the map', () => {
  const events = [entry(1, 'session_start'),
    entry(2, 'world_click', { result: 'dispatched', source: 'CH01_Player/NPC/Sebastian' }),
    entry(3, 'dialogue_started', { targetId: 'ch01.room.curtain' }),
    entry(4, 'dialogue_started', { targetId: 'ch01.room.guide_after' }),
    entry(5, 'puzzle_open', { puzzleId: 'attic_ladder' })];
  const trail = model.interactionTrail(model.parsePayloads(events).sessions[0]);
  assert.equal(trail.points[0].anchor.name, '세바스찬');
  assert.equal(trail.points[0].anchor.approximate, true);
  assert.equal(trail.points[0].dialogue.targetId, 'ch01.room.curtain');
  assert.equal(trail.points[1].anchor, null);
  assert.equal(trail.points[1].event.targetId, 'ch01.room.guide_after');
  assert.equal(trail.points[2].breakBefore, true);
});

test('movement session choices require at least one mapped CH1 interaction', () => {
  const data = model.parsePayloads([
    entry(1, 'session_start'), entry(2, 'puzzle_open', { puzzleId: 'attic_curtains' }),
    entry(1, 'session_start', { sessionId: 'b'.repeat(32) }),
    entry(2, 'dialogue_started', { sessionId: 'b'.repeat(32), targetId: 'ch01.room.guide_after' }),
    entry(1, 'session_start', { sessionId: 'c'.repeat(32) }),
    entry(2, 'world_click', { sessionId: 'c'.repeat(32), result: 'dispatched', source: 'CH01_Player/NPC/Sebastian' })
  ]);
  assert.deepEqual(plain(model.movementSessions(data.sessions).map(item => item.session.id).sort()), ['a'.repeat(32), 'c'.repeat(32)]);
  assert.equal(model.movementSessions([data.sessions.find(session => session.id === 'b'.repeat(32))]).length, 0);
});

test('computes first clear across visits, excludes time outside puzzle and separates reward', () => {
  const stat = model.puzzleStats(model.parsePayloads(puzzleEvents()).sessions)[0];
  assert.equal(stat.entered, 1);
  assert.equal(stat.eligible, 1);
  assert.equal(stat.solved, 1);
  assert.equal(stat.rewarded, 1);
  assert.equal(stat.reentries, 1);
  assert.equal(stat.unsolvedExits, 1);
  assert.equal(stat.median, 50);
  assert.equal(stat.durations.length, 1);
  const withoutReward = puzzleEvents().filter(event => event.eventName !== 'puzzle_rewarded').map(event => ({ ...event, result: event.eventName === 'puzzle_close' && event.result === 'Rewarded' ? 'Solved' : event.result }));
  assert.equal(model.puzzleStats(model.parsePayloads(withoutReward).sessions)[0].rewarded, 0);
});

test('solved but unclaimed reward remains a successful clear', () => {
  const events = puzzleEvents().slice(0, 5);
  const stat = model.puzzleStats(model.parsePayloads(events).sessions)[0];
  assert.equal(stat.solved, 1);
  assert.equal(stat.rewarded, 0);
  assert.equal(stat.incompleteVisits, 1);
  assert.equal(stat.median, 50);
});

test('reopening an already solved puzzle does not inflate completion rate', () => {
  const events = [entry(1, 'session_start'), entry(2, 'puzzle_open', { puzzleId: 'mirror', result: 'Completed' }),
    entry(3, 'puzzle_close', { puzzleId: 'mirror', result: 'Completed', durationSeconds: 1 })];
  const stat = model.puzzleStats(model.parsePayloads(events).sessions)[0];
  assert.equal(stat.alreadySolved, 1);
  assert.equal(stat.eligible, 0);
  assert.equal(stat.solved, 0);
  assert.equal(stat.completionRate, null);
});

test('excludes sessions with sequence gaps from duration samples', () => {
  const stat = model.puzzleStats(model.parsePayloads(puzzleEvents().filter(event => event.sequence !== 3)).sessions)[0];
  assert.equal(stat.solved, 1);
  assert.equal(stat.durations.length, 0);
  assert.equal(stat.median, null);
});

test('counts only explicit unsolved exits, preserves unmatched visits separately', () => {
  const events = [entry(1, 'session_start'), entry(2, 'puzzle_open', { puzzleId: 'mirror', result: 'Available' }),
    entry(3, 'puzzle_close', { puzzleId: 'mirror', reason: 'application_quit', durationSeconds: 1 }),
    entry(4, 'puzzle_open', { puzzleId: 'mirror' })];
  const stat = model.puzzleStats(model.parsePayloads(events).sessions)[0];
  assert.equal(stat.unsolvedExits, 0);
  assert.equal(stat.incompleteVisits, 1);
});

test('scene and puzzle filters restrict aggregates as well as session selection', () => {
  const events = [...puzzleEvents(), entry(9, 'puzzle_open', { puzzleId: 'stage2', scene: 'Chap_02' }),
    entry(10, 'puzzle_state', { puzzleId: 'stage2', scene: 'Chap_02', result: 'Solved' })];
  const sessions = model.parsePayloads(events).sessions;
  assert.deepEqual(plain(model.puzzleStats(sessions, { scene: 'Chap_02' }).map(stat => stat.id)), ['stage2']);
  assert.deepEqual(plain(model.puzzleStats(sessions, { puzzle: 'attic_ladder' }).map(stat => stat.id)), ['attic_ladder']);
});

test('groups issues by reason and target, distinguishing affected sessions from occurrences', () => {
  const a = [entry(1, 'world_item_use', { result: 'unavailable', reason: 'no_receiver', itemId: 'ladder', targetId: 'door' }),
    entry(2, 'world_item_use', { result: 'unavailable', reason: 'no_receiver', itemId: 'ladder', targetId: 'door' })];
  const b = [entry(1, 'world_item_use', { sessionId: 'b'.repeat(32), result: 'unavailable', reason: 'no_receiver', itemId: 'ladder', targetId: 'door' })];
  const issue = model.issues(model.parsePayloads([...a, ...b]).sessions)[0];
  assert.equal(issue.count, 3);
  assert.equal(issue.affectedSessions, 2);
});

test('does not interpret feedback, handled item use or keypad edits as failures', () => {
  assert.equal(model.isFailure(entry(1, 'interaction_feedback', { reason: 'saved', result: 'message' })), false);
  assert.equal(model.isFailure(entry(2, 'world_item_use', { result: 'handled' })), false);
  assert.equal(model.isFailure(entry(3, 'keypad_input', { result: 'failed' })), false);
  assert.equal(model.isFailure(entry(4, 'puzzle_open_rejected')), true);
  assert.equal(model.isFailure(entry(5, 'world_click', { result: 'blocked', reason: 'out_of_range' })), true);
});

test('warning is distinct from error, tracks diagnostic suppression and drops', () => {
  const events = [entry(1, 'diagnostic', { severity: 'Warning', reason: 'message' }),
    entry(2, 'diagnostic', { severity: 'Exception', reason: 'message', stackTrace: 'one' }),
    entry(3, 'diagnostic', { severity: 'Exception', reason: 'message', stackTrace: 'two' }),
    entry(4, 'performance_sample', { suppressedDiagnostics: 8, droppedDiagnostics: 2 })];
  const sessions = model.parsePayloads(events).sessions;
  assert.equal(sessions[0].errors, 2);
  assert.equal(sessions[0].warnings, 1);
  assert.equal(sessions[0].suppressed, 8);
  assert.equal(sessions[0].dropped, 2);
  assert.equal(model.issues(sessions).length, 3);
  assert.equal(model.timeline(sessions[0], { failuresOnly: true }).length, 2);
});

test('counts the lowercase diagnostic levels emitted by the Unity recorder and groups mixed case consistently', () => {
  const events = [entry(1, 'diagnostic', { severity: 'warning', reason: 'display warning' }),
    entry(2, 'diagnostic', { severity: 'error', reason: 'collider error', stackTrace: 'same stack' }),
    entry(3, 'diagnostic', { severity: 'Error', reason: 'collider error', stackTrace: 'same stack' }),
    entry(4, 'diagnostic', { severity: ' EXCEPTION ', reason: 'exception' }),
    entry(5, 'diagnostic', { severity: 'assert', reason: 'assertion' })];
  const sessions = model.parsePayloads(events).sessions;
  assert.equal(sessions[0].errors, 4);
  assert.equal(sessions[0].warnings, 1);
  assert.equal(model.timeline(sessions[0], { failuresOnly: true }).length, 4);
  const issue = model.issues(sessions).find(group => group.label === 'collider error');
  assert.equal(issue.count, 2);
  assert.equal(issue.severity, 'error');
  assert.equal(sessions[0].events[2].severity, 'Error');
});

test('graphs separate puzzle visits and places first clear before reward and closing time', () => {
  const session = model.parsePayloads(puzzleEvents()).sessions[0];
  const graph = model.timelineGraph(session);
  assert.equal(graph.duration, 140);
  assert.deepEqual(plain(graph.visits.map(visit => [visit.start, visit.end, visit.status, visit.number, visit.incomplete])),
    [[10, 30, 'unsolved', 1, false], [90, 130, 'solved', 2, false]]);
  assert.equal(graph.visits[1].solvedAt, 120);
  assert.equal(graph.visits[1].solvedEvent.sequence, 5);
  assert.equal(graph.markers.find(point => point.event.eventName === 'puzzle_rewarded').time, 125);
  assert.equal(graph.puzzles.length, 1);
  assert.equal(graph.usedUtc, false);
});

test('graphs solved revisits without adding a fresh clear, ignores initial restored state', () => {
  const session = model.parsePayloads([
    entry(1, 'puzzle_state', { puzzleId: 'mirror', result: 'Completed' }),
    entry(2, 'puzzle_open', { puzzleId: 'mirror', result: 'Completed' }),
    entry(3, 'puzzle_state', { puzzleId: 'mirror', result: 'Rewarded' }),
    entry(4, 'puzzle_close', { puzzleId: 'mirror', result: 'Rewarded' })
  ]).sessions[0];
  const graph = model.timelineGraph(session);
  assert.equal(graph.visits[0].status, 'revisit');
  assert.equal(graph.visits[0].solvedAt, null);
  assert.equal(graph.markers.length, 0);
});

test('graphs missing closes as bounded incomplete visits without fabricating abandonment', () => {
  const session = model.parsePayloads([
    entry(1, 'puzzle_close', { puzzleId: 'no_open', reason: 'left_unsolved' }),
    entry(2, 'puzzle_open', { puzzleId: 'ladder' }),
    entry(3, 'puzzle_open', { puzzleId: 'ladder' }),
    entry(4, 'puzzle_state', { puzzleId: 'ladder', result: 'Solved' }),
    entry(5, 'session_end')
  ]).sessions[0];
  const graph = model.timelineGraph(session);
  assert.deepEqual(plain(graph.visits.map(visit => [visit.start, visit.end, visit.status, visit.incomplete])),
    [[2, 3, 'incomplete', true], [3, 5, 'solved', true]]);
  assert.equal(graph.visits[1].closeEvent, null);
  assert.equal(graph.visits.some(visit => visit.status === 'unsolved'), false);
  assert.equal(graph.puzzles.length, 1);
});

test('reconstructs full visits before filtering and keeps different scenes separate', () => {
  const session = model.parsePayloads([...puzzleEvents(),
    entry(9, 'puzzle_open', { puzzleId: 'attic_ladder', scene: 'Chap_02', elapsedSeconds: 150 }),
    entry(10, 'puzzle_close', { puzzleId: 'attic_ladder', scene: 'Chap_02', elapsedSeconds: 170 }),
    entry(11, 'world_item_use', { itemId: 'ladder', elapsedSeconds: 175 })
  ]).sessions[0];
  assert.equal(model.timelineGraph(session).puzzles.length, 2);
  const graph = model.timelineGraph(session, { scene: 'Chap_02', puzzle: 'attic_ladder' });
  assert.equal(graph.duration, 175);
  assert.equal(graph.visits.length, 1);
  assert.equal(graph.visits[0].end, 170);
  assert.equal(graph.visits[0].number, 1);
  assert.equal(graph.markers.length, 0);
  assert.equal(model.timelineGraph(session, { puzzle: 'other' }).visits.length, 0);
});

test('graphs major actions and failures without counting snapshots, messages or successful rhythm judgements', () => {
  const session = model.parsePayloads([
    entry(1, 'inventory_snapshot_item'), entry(2, 'interaction_feedback', { result: 'shown' }),
    entry(3, 'rhythm_judgement', { result: 'perfect' }), entry(4, 'item_acquired'),
    entry(5, 'world_item_use', { result: 'handled' }), entry(6, 'world_item_use', { result: 'blocked' }),
    entry(7, 'diagnostic', { severity: ' warning ' }), entry(8, 'diagnostic', { severity: 'Error' }),
    entry(9, 'flow_flag'), entry(10, 'puzzle_milestone'), entry(11, 'diagnostic', { severity: 'Log' })
  ]).sessions[0];
  const graph = model.timelineGraph(session);
  assert.deepEqual(plain(graph.markers.map(marker => [marker.event.sequence, marker.lane, marker.tone])),
    [[4, 'item', 'item'], [5, 'item', 'item'], [6, 'issue', 'error'], [7, 'issue', 'warning'], [8, 'issue', 'error'], [9, 'progress', 'progress'], [10, 'progress', 'progress']]);
});

test('uses UTC only when elapsed time is absent, with a consistent elapsed anchor', () => {
  const session = model.parsePayloads([
    entry(1, 'session_start', { elapsedSeconds: 0 }),
    entry(5, 'puzzle_open', { puzzleId: 'curtain', elapsedSeconds: undefined }),
    entry(9, 'puzzle_close', { puzzleId: 'curtain', elapsedSeconds: null, reason: 'left_unsolved' })
  ]).sessions[0];
  const graph = model.timelineGraph(session);
  assert.equal(graph.usedUtc, true);
  assert.deepEqual(plain(graph.visits.map(visit => [visit.start, visit.end])), [[4, 8]]);
  const withoutStart = model.parsePayloads([entry(10, 'puzzle_open', { puzzleId: 'curtain', elapsedSeconds: 50 }),
    entry(15, 'puzzle_close', { puzzleId: 'curtain', elapsedSeconds: undefined })]).sessions[0];
  assert.equal(model.timelineGraph(withoutStart).visits[0].end, 55);
  const zero = model.timelineGraph(model.parsePayloads([entry(1, 'item_acquired', { elapsedSeconds: 0 })]).sessions[0]);
  assert.equal(zero.usedUtc, false);
  assert.equal(zero.markers[0].time, 0);
});

test('marks reversed visit clocks instead of drawing a negative duration', () => {
  const graph = model.timelineGraph(model.parsePayloads([
    entry(1, 'puzzle_open', { puzzleId: 'ladder', elapsedSeconds: 20 }),
    entry(2, 'puzzle_close', { puzzleId: 'ladder', elapsedSeconds: 10 })
  ]).sessions[0]);
  assert.equal(graph.visits[0].start, 20);
  assert.equal(graph.visits[0].end, 20);
  assert.equal(graph.visits[0].clockReversed, true);
});

test('bounds graph navigation and retains at least five seconds at maximum zoom', () => {
  assert.deepEqual(plain(model.timelineWindow(100)), { start: 0, end: 100 });
  assert.deepEqual(plain(model.timelineWindow(100, { start: -10, end: 10 })), { start: 0, end: 20 });
  assert.deepEqual(plain(model.timelineWindow(100, { start: 95, end: 115 })), { start: 80, end: 100 });
  assert.deepEqual(plain(model.timelineWindow(100, { start: 40, end: 41 })), { start: 40, end: 45 });
  assert.deepEqual(plain(model.timelineWindow(2, { start: 1, end: 1.1 })), { start: 0, end: 2 });
  assert.deepEqual(plain(model.timelineWindow(0)), { start: 0, end: 1 });
});

test('clusters dense points per lane, preserves every sequence, and promotes errors above warnings', () => {
  const markers = [
    { lane: 'issue', tone: 'warning', time: 0, event: entry(1, 'diagnostic') },
    { lane: 'issue', tone: 'error', time: 1, event: entry(2, 'diagnostic') },
    { lane: 'item', tone: 'item', time: 1, event: entry(3, 'item_acquired') },
    { lane: 'issue', tone: 'warning', time: 100, event: entry(4, 'diagnostic') },
    { lane: 'issue', tone: 'error', time: 101, event: entry(5, 'diagnostic') }
  ];
  const clusters = model.timelineClusters(markers, { start: 0, end: 100 }, 810);
  assert.equal(clusters.length, 3);
  assert.deepEqual(plain(clusters.flatMap(cluster => cluster.markers.map(marker => marker.event.sequence)).sort()), [1, 2, 3, 4]);
  assert.equal(clusters.find(cluster => cluster.lane === 'issue').tone, 'error');
  assert.equal(model.timelineClusters(markers, { start: 0, end: 5 }, 810).length, 3);
  assert.equal(markers.length, 5);
});

function comparisonSessions() {
  return model.parsePayloads([...puzzleEvents(), ...puzzleEvents().map(event => ({ ...event, sessionId: 'b'.repeat(32),
    elapsedSeconds: event.eventName === 'session_start' ? 0 : event.elapsedSeconds + 50 }))]).sessions;
}

test('compares sessions on the same elapsed axis while preserving independent visits and event identity', () => {
  const sessions = comparisonSessions(), before = JSON.stringify(sessions);
  const comparison = model.compareTimelines(sessions);
  assert.equal(comparison.sessions.length, 2);
  assert.equal(comparison.start, 0);
  assert.equal(comparison.end, 190);
  assert.deepEqual(plain(comparison.sessions.map(layer => layer.visits[0].start)), [10, 60]);
  assert.equal(comparison.puzzles.length, 1);
  assert.deepEqual(plain(comparison.sessions.map(layer => layer.visits[1].solvedEvent.sequence)), [5, 5]);
  assert.notEqual(comparison.sessions[0].visits[1].solvedEvent.sessionId, comparison.sessions[1].visits[1].solvedEvent.sessionId);
  assert.equal(JSON.stringify(sessions), before);
  assert.equal(model.compareTimelines([sessions[0], sessions[0]]).sessions.length, 1);
});

test('aligns each session by first puzzle entry and shifts visits, clear, reward and context points together', () => {
  const comparison = model.compareTimelines(comparisonSessions(), {}, 'attic_ladder');
  assert.equal(comparison.start, -60);
  assert.equal(comparison.end, 130);
  assert.deepEqual(plain(comparison.sessions.map(layer => layer.offset)), [10, 60]);
  for (const layer of comparison.sessions) {
    assert.deepEqual(plain(layer.visits.map(visit => [visit.start, visit.end, visit.solvedAt])), [[0, 20, null], [80, 120, 110]]);
    assert.equal(layer.markers.find(marker => marker.event.eventName === 'puzzle_rewarded').time, 115);
    assert.equal(layer.points.find(point => point.event.sequence === 2).time, 0);
  }
});

test('does not silently align sessions without a puzzle entry to zero', () => {
  const sessions = model.parsePayloads([...puzzleEvents(), ...puzzleEvents('other_puzzle').map(event => ({ ...event, sessionId: 'b'.repeat(32) }))]).sessions;
  const comparison = model.compareTimelines(sessions, {}, 'attic_ladder');
  assert.equal(comparison.sessions.length, 1);
  assert.deepEqual(plain(comparison.omitted), ['b'.repeat(32)]);
  assert.deepEqual(plain(comparison.anchors), ['attic_ladder', 'other_puzzle']);
  assert.equal(comparison.puzzles.some(puzzle => puzzle.id === 'other_puzzle'), false);
  const empty = model.compareTimelines(sessions, {}, 'not_visited');
  assert.equal(empty.sessions.length, 0);
  assert.equal(empty.omitted.length, 2);
  assert.deepEqual(plain(model.comparisonWindow(empty)), { start: 0, end: 1 });
});

test('chooses the first visit in the selected scene and keeps scene rows distinct', () => {
  const sessions = model.parsePayloads([
    entry(1, 'puzzle_open', { puzzleId: 'ladder', elapsedSeconds: 10, scene: 'Chap_01' }),
    entry(2, 'puzzle_close', { puzzleId: 'ladder', elapsedSeconds: 30, scene: 'Chap_01' }),
    entry(3, 'puzzle_open', { puzzleId: 'ladder', elapsedSeconds: 90, scene: 'Chap_02' }),
    entry(4, 'puzzle_close', { puzzleId: 'ladder', elapsedSeconds: 110, scene: 'Chap_02' })
  ]).sessions;
  assert.equal(model.compareTimelines(sessions).puzzles.length, 2);
  const comparison = model.compareTimelines(sessions, { scene: 'Chap_02', puzzle: 'ladder' }, 'ladder');
  assert.equal(comparison.sessions[0].offset, 90);
  assert.equal(comparison.puzzles.length, 1);
  assert.deepEqual(plain(comparison.sessions[0].visits.map(visit => [visit.start, visit.end])), [[0, 20]]);
});

test('preserves pre-anchor markers and incomplete or restored visits without inventing clear times', () => {
  const sessions = model.parsePayloads([
    entry(1, 'session_start', { elapsedSeconds: 0 }),
    entry(2, 'item_acquired', { elapsedSeconds: 5, itemId: 'cloth' }),
    entry(3, 'puzzle_open', { elapsedSeconds: 20, puzzleId: 'repair', result: 'Rewarded' }),
    entry(4, 'session_end', { elapsedSeconds: 50 })
  ]).sessions;
  const comparison = model.compareTimelines(sessions, {}, 'repair'), layer = comparison.sessions[0];
  assert.equal(layer.markers[0].time, -15);
  assert.equal(layer.visits[0].status, 'revisit');
  assert.equal(layer.visits[0].incomplete, true);
  assert.equal(layer.visits[0].solvedAt, null);
  assert.equal(layer.visits[0].end, 30);
});

test('comparison uses the same UTC fallback as individual timelines', () => {
  const sessions = model.parsePayloads([
    entry(1, 'session_start', { elapsedSeconds: 0 }),
    entry(5, 'puzzle_open', { elapsedSeconds: undefined, puzzleId: 'curtain' }),
    entry(9, 'puzzle_close', { elapsedSeconds: null, puzzleId: 'curtain' })
  ]).sessions;
  const layer = model.compareTimelines(sessions, {}, 'curtain').sessions[0];
  assert.equal(layer.usedUtc, true);
  assert.equal(layer.offset, 4);
  assert.equal(layer.visits[0].end, 4);
});

test('comparison zoom and panning retain negative time and clamp at both session bounds', () => {
  const bounds = { start: -60, end: 130 };
  assert.deepEqual(plain(model.comparisonWindow(bounds)), bounds);
  assert.deepEqual(plain(model.comparisonWindow(bounds, { start: -80, end: -30 })), { start: -60, end: -10 });
  assert.deepEqual(plain(model.comparisonWindow(bounds, { start: 120, end: 150 })), { start: 100, end: 130 });
  assert.deepEqual(plain(model.comparisonWindow(bounds, { start: -1, end: 1 })), { start: -1, end: 4 });
  assert.deepEqual(plain(model.comparisonWindow({ start: -10, end: 0 })), { start: -10, end: 0 });
  assert.equal(model.compareTimelines([]).sessions.length, 0);
});

test('parses Sheets CSV with BOM, escaped JSON quotes, commas, CRLF and multiline stacks', () => {
  const payload = JSON.stringify(entry(1, 'diagnostic', { reason: 'a,b "quoted"', stackTrace: 'line one\r\nline two' }));
  const csv = '\uFEFFsession_id,event_name,payload_json\r\n' + 'a,diagnostic,"' + payload.replace(/"/g, '""') + '"\r\n';
  assert.deepEqual(plain(model.parseCsv(csv)), [payload]);
  assert.deepEqual(plain(model.parseCsv('session_id,event_name,payload_json\n"a\nb",diagnostic,"{}"')), ['{}']);
  assert.throws(() => model.parseCsv('session_id,last_sequence\na,1'), /Events/);
  assert.throws(() => model.parseCsv('session_id,event_name,payload_json\na,x,"unfinished'), /CSV/);
  assert.throws(() => model.parseCsv('session_id,event_name,payload_json\na,x,"{}"bad'), /CSV/);
});

function dashboardServer(payloads, options = {}) {
  const headers = ['received_at_utc', 'event_at_utc', 'session_id', 'sequence', 'event_name', ...Array(19).fill('unused'), 'payload_json'];
  const reads = [], opens = [];
  let lastRow = payloads.length + 1;
  const sheet = { getLastRow: () => lastRow, getLastColumn: () => 25, getRange(row, column, count, width) {
    reads.push([row, column, count, width]);
    return { getValues: () => row === 1 ? [headers] : payloads.slice(row - 2, row - 2 + count).map(value => [value]) };
  } };
  const spreadsheet = { getId: () => properties.get('PLAYTEST_SPREADSHEET_ID'), getSheetByName: name => name === 'Events' ? sheet : null, getName: () => 'Playtest', getUrl: () => 'https://example.invalid/sheet' };
  const menu = [];
  const properties = new Map([['PLAYTEST_SPREADSHEET_ID', 'test-sheet'],
    ['PLAYTEST_UPLOAD_TOKEN', 'upload-verification-token-0123456789abcdef']]);
  const html = { shell: true, addMetaTag() { return this; }, setTitle(title) { this.title = title; return this; } };
  const server = vm.createContext({ SpreadsheetApp: { getActiveSpreadsheet: () => options.unbound ? null : spreadsheet,
    openById(id) { opens.push(id); return spreadsheet; },
    getUi: () => ({ createMenu: name => ({ addItem(label, handler) { menu.push([name, label, handler]); return this; }, addToUi() {} }) }) },
    PropertiesService: { getScriptProperties: () => ({ getProperties: () => Object.fromEntries(properties), getProperty: key => properties.get(key) }) },
    ContentService: { MimeType: { JSON: 'json' }, createTextOutput: value => ({setMimeType() {return this;}, getContent: () => value}) }
  });
  vm.runInContext(fs.readFileSync(path.join(__dirname, 'Code.gs'), 'utf8'), server);
  vm.runInContext(fs.readFileSync(path.join(__dirname, 'Dashboard.gs'), 'utf8'), server);
  return { server, reads, opens, headers, menu, properties,
    read: request => server.getPlaytestDashboardPage(request),
    truncate: row => { lastRow = row; },
    append: values => { payloads.push(...values); lastRow = payloads.length + 1; },
    replace: values => { payloads.splice(0, payloads.length, ...values); lastRow = payloads.length + 1; } };
}

test('reads frozen snapshot in bounded pages without writing source or exposing configuration', () => {
  const payloads = Array.from({ length: 4500 }, (_, index) => JSON.stringify(entry(index + 1, 'test_marker')));
  const { read, reads } = dashboardServer(payloads);
  const first = read({});
  assert.equal(first.payloads.length, 2000);
  assert.equal(first.snapshotLastRow, 4501);
  assert.equal(first.nextRow, 2002);
  assert.equal(first.done, false);
  const second = read({ startRow: first.nextRow, snapshotLastRow: first.snapshotLastRow });
  const third = read({ startRow: second.nextRow, snapshotLastRow: first.snapshotLastRow });
  assert.equal(third.payloads.length, 500);
  assert.equal(third.done, true);
  assert.equal(reads.every(read => read[0] === 1 || (read[1] === 25 && read[2] <= 2000 && read[3] === 1)), true);
  assert.equal(JSON.stringify(first).includes('UPLOAD_TOKEN'), false);
  assert.equal(JSON.stringify(first).includes('upload-verification-token'), false);
});

test('caps page payload size and handles empty data', () => {
  const large = dashboardServer(Array(200).fill('x'.repeat(45000)));
  const page = large.read({});
  assert.equal(page.payloads.length, 46);
  assert.equal(page.nextRow, 48);
  const empty = dashboardServer([]).read({});
  assert.equal(empty.done, true);
  assert.equal(empty.payloads.length, 0);
});

test('reads from configured spreadsheet without an active bound spreadsheet in web app context', () => {
  const service = dashboardServer([JSON.stringify(entry(1, 'session_start'))], { unbound: true });
  assert.equal(service.read({}).payloads.length, 1);
  assert.deepEqual(service.opens, ['test-sheet']);
});

test('public reads work without read or upload tokens and ignore leftover read-token configuration', () => {
  const service = dashboardServer(['public payload'], { unbound: true });
  service.properties.delete('PLAYTEST_UPLOAD_TOKEN');
  for (const legacyToken of [undefined, '', 'old-shared-key']) {
    if (legacyToken === undefined) service.properties.delete('PLAYTEST_READ_TOKEN');
    else service.properties.set('PLAYTEST_READ_TOKEN', legacyToken);
    for (const request of [undefined, {}, { readToken: 'obsolete-client-value' }]) {
      assert.deepEqual(plain(service.read(request).payloads), ['public payload']);
    }
  }
  assert.equal(service.opens.length, 9);
});

test('public follow-up pages need no credentials while spreadsheet configuration remains required', () => {
  const service = dashboardServer(Array(2200).fill('{}'));
  const first = service.read({});
  const next = service.read({ startRow: first.nextRow, snapshotLastRow: first.snapshotLastRow });
  assert.equal(next.payloads.length, 200);
  assert.equal(next.done, true);
  service.properties.delete('PLAYTEST_SPREADSHEET_ID');
  const openedBeforeFailure = service.opens.length;
  assert.throws(() => service.read({}), /PLAYTEST_SPREADSHEET_ID/);
  assert.equal(service.opens.length, openedBeforeFailure);
});

test('GET serves API status without touching sheets or exposing keys', () => {
  const service = dashboardServer(['private payload'], { unbound: true });
  const status = JSON.parse(service.server.doGet().getContent());
  assert.deepEqual(status, {apiVersion: 1, ok: true, service: 'ToYourMemory Playtest API'});
  assert.equal(service.reads.length, 0);
  assert.equal(service.opens.length, 0);
  assert.equal(JSON.stringify(status).includes('upload-verification-token'), false);
});

test('HTTP read API returns a versioned JSON page without any authentication fields', () => {
  const service = dashboardServer([JSON.stringify(entry(1,'session_start'))], {unbound:true});
  const send = request => JSON.parse(service.server.doPost({postData:{contents:JSON.stringify(request)}}).getContent());
  const result = send({action:'dashboard_read'});
  assert.equal(result.apiVersion,1);
  assert.equal(result.ok,true);
  assert.equal(result.page.payloads.length,1);
  assert.equal(JSON.stringify(result).includes(service.properties.get('PLAYTEST_UPLOAD_TOKEN')),false);
  service.properties.delete('PLAYTEST_SPREADSHEET_ID');
  assert.deepEqual(send({action:'dashboard_read'}),{apiVersion:1,ok:false,error:'PLAYTEST_READ_FAILED'});
});

const testEndpoint = 'https://script.google.com/macros/s/verification-deployment/exec';
test('standalone fetch uses a simple public POST without keys or browser credentials', async () => {
  let sent;
  const page = {sourceId:'sheet',payloads:['{}']};
  const result = await model.readApi(async (url,options) => { sent={url,options}; return {ok:true,json:async()=>({apiVersion:1,ok:true,page})}; },
    testEndpoint,{knownSnapshot:{sourceId:'sheet',lastRow:2,lastPayload:'{}'}});
  assert.equal(result,page);
  assert.equal(sent.url,testEndpoint);
  assert.equal(sent.options.method,'POST');
  assert.equal(sent.options.credentials,'omit');
  assert.equal(sent.options.headers['Content-Type'],'text/plain;charset=utf-8');
  assert.equal(sent.options.referrerPolicy,'no-referrer');
  assert.equal(sent.options.redirect,'follow');
  assert.equal(JSON.parse(sent.options.body).action,'dashboard_read');
  assert.deepEqual(JSON.parse(sent.options.body),{action:'dashboard_read',knownSnapshot:{sourceId:'sheet',lastRow:2,lastPayload:'{}'}});
});

test('rejects unsupported or misleading web-app endpoints', () => {
  for (const endpoint of ['http://script.google.com/macros/s/x/exec','https://script.google.com.attacker.invalid/macros/s/x/exec',
    'https://attacker.invalid/exec','https://user:password@script.google.com/macros/s/x/exec',testEndpoint+'?key=unsafe',testEndpoint+'#unsafe',testEndpoint.replace('/exec','/dev')]) {
    assert.throws(()=>model.apiEndpoint(endpoint),/웹앱/);
  }
  assert.equal(model.apiEndpoint('  '+testEndpoint+'  '),testEndpoint);
});

test('explains old deployments, server failures, malformed responses and timeouts', async () => {
  const call = result => model.readApi(async()=>({ok:true,json:async()=>result}),testEndpoint,{});
  await assert.rejects(call({ok:false,error:'unauthorized'}),/조회 API가 아직/);
  await assert.rejects(call({apiVersion:1,ok:false,error:'PLAYTEST_READ_FAILED'}),/시트 로그를 읽지/);
  await assert.rejects(call({apiVersion:1,ok:false,error:'PLAYTEST_READ_NOT_INSTALLED'}),/합본 Code.gs/);
  await assert.rejects(model.readApi(async()=>({ok:false,status:503}),testEndpoint,{}),/HTTP 503/);
  await assert.rejects(model.readApi(async()=>({ok:true,json:async()=>{throw new Error('html');}}),testEndpoint,{}),/JSON 조회 API/);
  await assert.rejects(model.readApi(async()=>{throw new TypeError('network');},testEndpoint,{}),/웹앱에 연결하지/);
  await assert.rejects(model.readApi((_,options)=>new Promise((resolve,reject)=>options.signal.addEventListener('abort',()=>{
    const error=new Error('aborted');error.name='AbortError';reject(error);
  })),testEndpoint,{},5),/응답 시간이 초과/);
});

test('rejects malformed cursors, changed schema and source truncation', () => {
  const current = dashboardServer(['{}', '{}']);
  for (const request of [{ startRow: 1 }, { startRow: 2.1 }, { snapshotLastRow: 0 }, { startRow: 10 }, { snapshotLastRow: '3' }]) {
    assert.throws(() => current.read(request), /페이지/);
  }
  current.truncate(1);
  assert.equal(current.read({ startRow: 2, snapshotLastRow: 3 }).resetRequired, true);
  current.headers[24] = 'wrong';
  assert.throws(() => current.read({}), /헤더/);
});

test('loads 1717 ordinary log rows in one call and checks unchanged data without redownloading', async () => {
  const payloads = Array.from({ length: 1717 }, (_, i) => JSON.stringify(entry(i + 1, 'test_marker')));
  const service = dashboardServer(payloads);
  const first = await model.loadSheet(service.read, {});
  assert.equal(first.pageCount, 1);
  assert.equal(first.payloads.length, 1717);
  service.reads.length = 0;
  const next = await model.loadSheet(service.read, { previous: first.snapshot, payloads: first.payloads });
  assert.equal(next.pageCount, 1);
  assert.equal(next.addedCount, 0);
  assert.equal(next.payloads, first.payloads);
  assert.deepEqual(service.reads, [[1, 1, 1, 25], [1718, 25, 1, 1]]);
});

test('full, paged, incremental and reset reads contain only cursor state without credentials', async () => {
  const service = dashboardServer(Array.from({ length: 2201 }, (_, i) => JSON.stringify(entry(i + 1, 'test_marker'))));
  const requests = [];
  const fetchPage = request => { requests.push(plain(request)); return service.read(request); };
  const first = await model.loadSheet(fetchPage, {});
  assert.equal(requests.length, 2);
  assert.deepEqual(requests[0], {});
  assert.deepEqual(Object.keys(requests[1]).sort(), ['expectedSourceId', 'snapshotLastRow', 'startRow']);
  requests.length = 0;
  await model.loadSheet(fetchPage, { previous: first.snapshot, payloads: first.payloads });
  assert.deepEqual(Object.keys(requests[0]), ['knownSnapshot']);
  service.replace([JSON.stringify(entry(1, 'test_marker'))]);
  requests.length = 0;
  await model.loadSheet(fetchPage, { previous: first.snapshot, payloads: first.payloads });
  assert.equal(requests.length, 2);
  assert.deepEqual(requests[1], {});
});

test('appends only new rows, recomputes sticky assisted flag and retains previous input unchanged', async () => {
  const service = dashboardServer([JSON.stringify(entry(1, 'session_start'))]);
  const first = await model.loadSheet(service.read, {});
  service.append([JSON.stringify(entry(2, 'development_clear')), JSON.stringify(entry(3, 'session_end'))]);
  const next = await model.loadSheet(service.read, { previous: first.snapshot, payloads: first.payloads });
  assert.equal(next.incremental, true);
  assert.equal(next.addedCount, 2);
  assert.equal(next.payloads.length, 3);
  assert.equal(first.payloads.length, 1);
  assert.equal(model.parsePayloads(next.payloads).sessions[0].assisted, true);
  assert.equal(next.snapshot.lastRow, 4);
});

test('incremental refresh handles an initially empty sheet', async () => {
  const service = dashboardServer([]);
  const first = await model.loadSheet(service.read, {});
  assert.equal(first.snapshot.lastRow, 1);
  service.append([JSON.stringify(entry(1, 'session_start'))]);
  const next = await model.loadSheet(service.read, { previous: first.snapshot, payloads: first.payloads });
  assert.equal(next.addedCount, 1);
  assert.equal(next.payloads.length, 1);
});

test('source switch, truncation or changed anchor automatically falls back to a full snapshot', async () => {
  for (const change of ['source', 'truncate', 'anchor']) {
    const service = dashboardServer([JSON.stringify(entry(1, 'session_start')), JSON.stringify(entry(2, 'test_marker'))]);
    const first = await model.loadSheet(service.read, {});
    if (change === 'source') service.properties.set('PLAYTEST_SPREADSHEET_ID', 'other-sheet');
    if (change === 'truncate') service.replace([JSON.stringify(entry(1, 'session_start'))]);
    if (change === 'anchor') service.replace([first.payloads[0], JSON.stringify(entry(2, 'test_marker', { value: 'changed' }))]);
    const next = await model.loadSheet(service.read, { previous: first.snapshot, payloads: first.payloads });
    assert.equal(next.incremental, false);
    assert.equal(next.pageCount, 2);
    assert.equal(next.payloads.length, change === 'truncate' ? 1 : 2);
    if (change === 'anchor') assert.equal(JSON.parse(next.payloads[1]).value, 'changed');
  }
});

test('force full refresh skips incremental checkpoint', async () => {
  const service = dashboardServer([JSON.stringify(entry(1, 'session_start'))]);
  const first = await model.loadSheet(service.read, {});
  const requests = [];
  const result = await model.loadSheet(request => { requests.push(request); return service.read(request); },
    { forceFull: true, previous: first.snapshot, payloads: first.payloads });
  assert.equal(result.incremental, false);
  assert.equal(requests[0].knownSnapshot, undefined);
});

test('failed later page leaves the last completed snapshot untouched', async () => {
  const service = dashboardServer([JSON.stringify(entry(1, 'session_start'))]);
  const first = await model.loadSheet(service.read, {});
  const before = JSON.stringify(first);
  service.append(Array.from({ length: 2200 }, (_, i) => JSON.stringify(entry(i + 2, 'test_marker'))));
  let calls = 0;
  await assert.rejects(model.loadSheet(request => {
    if (++calls === 2) throw new Error('temporary failure');
    return service.read(request);
  }, { previous: first.snapshot, payloads: first.payloads }), /temporary failure/);
  assert.equal(JSON.stringify(first), before);
});

test('rejects stalled or incompatible responses and repeated source changes', async () => {
  const service = dashboardServer(['{}']);
  await assert.rejects(model.loadSheet(() => ({ ...service.read({}), nextRow: 2, done: false, payloads: [] }), {}), /조회 응답/);
  await assert.rejects(model.loadSheet(() => ({ resetRequired: true }), {}), /계속 변경/);
  const page = service.read({}); delete page.sourceId;
  await assert.rejects(model.loadSheet(() => page, {}), /같은 버전/);
  assert.throws(() => service.read({ knownSnapshot: { sourceId: 'test-sheet', lastRow: -1, lastPayload: '' } }), /조회 상태/);
});

test('keeps the deployed API independent of HTML while bundling the local dashboard', () => {
  const api = fs.readFileSync(path.join(__dirname,'Code.gs'),'utf8') + '\n' + fs.readFileSync(path.join(__dirname,'Dashboard.gs'),'utf8');
  new vm.Script(api);
  assert.equal(api.includes('HtmlService'),false);
  const template = fs.readFileSync(path.join(__dirname, 'Dashboard.html'), 'utf8');
  assert.equal((template.match(/includePlaytestDashboard_/g) || []).length, 2);
  assert.equal(/<script[^>]+src=|<link[^>]+href=/.test(template), false);
  const client = fs.readFileSync(path.join(__dirname, 'DashboardClient.html'), 'utf8');
  new vm.Script(client.replace(/^<script>\s*|\s*<\/script>\s*$/g, ''));
  assert.equal(/innerHTML|insertAdjacentHTML|document\.write/.test(client), false);
  assert.equal(/read-token|PLAYTEST_READ_TOKEN/.test(template), false);
});

function dashboardClient(fetcher, indexedDB) {
  class Element {
    constructor(tag = 'div', text = '') {
      this.tagName = tag; this.children = []; this.text = text; this.listeners = new Map(); this.attributes = {};
      this.style = {}; this.dataset = {}; this.value = ''; this.type = ''; this.checked = false; this.hidden = false; this.disabled = false;
    }
    get textContent() { return this.text + this.children.map(child => child.textContent).join(''); }
    set textContent(value) { this.text = String(value); this.children = []; }
    appendChild(child) { this.children.push(child); return child; }
    replaceChildren(...children) { this.text = ''; this.children = children; }
    add(child) { this.appendChild(child); }
    setAttribute(name, value) { this.attributes[name] = String(value); }
    addEventListener(name, handler) {
      if (!this.listeners.has(name)) this.listeners.set(name, []);
      this.listeners.get(name).push(handler);
    }
    dispatch(name) { for (const handler of this.listeners.get(name) || []) handler({ target: this, preventDefault() {} }); }
  }
  const template = fs.readFileSync(path.join(__dirname, 'Dashboard.html'), 'utf8');
  const elements = new Map([...template.matchAll(/\bid="([^"]+)"/g)].map(match => [match[1], new Element()]));
  for (const name of ['excludeAssisted', 'excludeSynthetic', 'excludeRestored', 'endedOnly']) elements.get(name).type = 'checkbox';
  elements.get('excludeAssisted').checked = elements.get('excludeSynthetic').checked = true;
  elements.get('api-url').value = testEndpoint;
  const document = {
    getElementById(id) { assert.ok(elements.has(id), 'Client referenced missing element: ' + id); return elements.get(id); },
    querySelectorAll: () => [], createElement: tag => new Element(tag), createElementNS: (_, tag) => new Element(tag),
    createTextNode: text => new Element('#text', text)
  };
  const clientContext = vm.createContext({ document, window: { fetch: fetcher, indexedDB }, Node: Element,
    Option: class extends Element { constructor(text, value) { super('option', text); this.value = value; } },
    PlaytestAnalytics: model, URL, AbortController, setTimeout, clearTimeout, performance });
  const clientSource = fs.readFileSync(path.join(__dirname, 'DashboardClient.html'), 'utf8').replace(/^<script>\s*|\s*<\/script>\s*$/g, '');
  vm.runInContext(clientSource, clientContext);
  return { elements, async complete() {
    for (let i = 0; i < 20; i++) {
      await new Promise(resolve => setImmediate(resolve));
      if (!elements.get('connect').disabled) return;
    }
    assert.fail('Client did not finish the request.');
  } };
}

test('client connects and refreshes without a key, retains data on old-server failure, and disconnects cleanly', async () => {
  const service = dashboardServer([JSON.stringify(entry(1, 'session_start'))]);
  const requests = [];
  let oldServer = false;
  const client = dashboardClient(async (_, options) => {
    const request = JSON.parse(options.body); requests.push(request);
    const result = oldServer ? { apiVersion: 1, ok: false, error: 'PLAYTEST_READ_UNAUTHORIZED' } :
      JSON.parse(service.server.doPost({ postData: { contents: options.body } }).getContent());
    return { ok: true, json: async () => result };
  });
  const elements = client.elements;
  await client.complete();
  assert.equal(elements.has('read-token'), false);
  assert.equal(elements.get('connection').hidden, false);
  assert.equal(elements.get('refresh').disabled, true);
  elements.get('connection').dispatch('submit');
  await client.complete();
  assert.deepEqual(requests[0], { action: 'dashboard_read' });
  assert.match(elements.get('source').textContent, /1개 이벤트/);
  assert.equal(elements.get('connection').hidden, true);
  assert.equal(elements.get('disconnect').hidden, false);
  assert.equal(elements.get('refresh').disabled, false);
  service.append([JSON.stringify(entry(2, 'session_end'))]);
  elements.get('refresh').dispatch('click');
  await client.complete();
  assert.ok(requests.at(-1).knownSnapshot);
  assert.match(elements.get('source').textContent, /2개 이벤트/);
  elements.get('full-refresh').dispatch('click');
  await client.complete();
  assert.deepEqual(requests.at(-1), { action: 'dashboard_read' });
  const previousSource = elements.get('source').textContent;
  oldServer = true;
  elements.get('refresh').dispatch('click');
  await client.complete();
  assert.equal(elements.get('source').textContent, previousSource);
  assert.match(elements.get('status').textContent, /공개 조회 API/);
  assert.match(elements.get('status').textContent, /기존 화면은 유지/);
  assert.equal(elements.get('connection').hidden, true);
  assert.equal(elements.get('refresh').disabled, false);
  elements.get('disconnect').dispatch('click');
  await client.complete();
  assert.equal(elements.get('connection').hidden, false);
  assert.equal(elements.get('disconnect').hidden, true);
  assert.equal(elements.get('refresh').disabled, true);
  assert.match(elements.get('source').textContent, /0개 이벤트/);
});

function memoryIndexedDB() {
  const records = new Map();
  let created = false;
  return { records, open() {
    const request = {};
    const db = { createObjectStore() {}, close() {}, transaction() {
      const transaction = { objectStore() { return {
        get(key) { return operation(() => records.get(key)); },
        put(value, key) { return operation(() => { records.set(key, structuredClone(value)); }); },
        delete(key) { return operation(() => records.delete(key)); }
      }; } };
      function operation(fn) {
        const op = {};
        setImmediate(() => { op.result = fn(); op.onsuccess?.(); transaction.oncomplete?.(); });
        return op;
      }
      return transaction;
    } };
    setImmediate(() => { request.result = db; if (!created) { created = true; request.onupgradeneeded?.(); } request.onsuccess?.(); });
    return request;
  } };
}

test('persists sheet snapshot across reopening and fetches only new rows', async () => {
  const database = memoryIndexedDB(), service = dashboardServer([JSON.stringify(entry(1, 'session_start'))]);
  const requests = [];
  const fetcher = async (_, options) => {
    requests.push(JSON.parse(options.body));
    return { ok: true, json: async () => JSON.parse(service.server.doPost({ postData: { contents: options.body } }).getContent()) };
  };
  const first = dashboardClient(fetcher, database);
  await first.complete(); first.elements.get('connection').dispatch('submit'); await first.complete();
  assert.equal(database.records.size, 1);
  service.append([JSON.stringify(entry(2, 'session_end'))]);
  const second = dashboardClient(fetcher, database);
  await second.complete();
  assert.ok(requests.at(-1).knownSnapshot);
  assert.match(second.elements.get('source').textContent, /2개 이벤트/);
  assert.match(second.elements.get('status').textContent, /새 로그 1행 반영/);
  second.elements.get('disconnect').dispatch('click'); await second.complete();
  assert.equal(database.records.size, 0);
});
