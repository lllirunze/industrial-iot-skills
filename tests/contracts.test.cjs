const test = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');

// Independent packages must agree even when their examples are edited separately.
function examples(skill, reference) {
  const path = join(__dirname, '..', 'skills', skill, 'references', reference);
  const text = readFileSync(path, 'utf8').replaceAll('\r\n', '\n');
  return [...text.matchAll(/^```json\n([\s\S]*?)\n```$/gm)].map(match => JSON.parse(match[1]));
}

const design = examples('architecture', 'data-and-contracts/evidence.md');
const timestamp = '2026-12-29T12:00:00.123Z';
const traceId = '4bf92f3577b34da6a3ce929d0e0e4736';
const device = { deviceId: 'D03', deviceType: 'ShipLoader' };

test('REST uses a typed page and keeps all six fields on failure', () => {
  const api = examples('development', 'engineering/api.md');
  const page = {
    success: true, code: 200, message: 'Success', traceId, timestamp,
    data: { items: [], total: 0, pageIndex: 1, pageSize: 20, totalPages: 0 },
  };
  for (const samples of [design, api]) {
    assert.deepEqual(samples.find(value => value.data?.items), page);
  }
  assert.deepEqual(api.find(value => value.code === 400), {
    success: false, code: 400, message: 'Invalid request parameters', data: null, traceId, timestamp,
  });
  assert.deepEqual(design.find(value => value.filter), {
    filter: { isEnabled: true }, pageIndex: 1, pageSize: 20, sortBy: 'deviceId', sortOrder: 'asc',
  });
});

test('independent MQTT examples agree on identity and flat numeric telemetry', () => {
  const expected = {
    messageId: '550e8400e29b41d4a716446655440000', ...device, traceId, timestamp,
    data: { position: 12.3 },
  };
  for (const samples of [design, examples('development', 'messaging/receipts.md'),
    examples('quality', 'testing/contracts.md')]) {
    assert.deepEqual(samples.find(value => value.deviceId === device.deviceId), expected);
  }
});

test('REST and SignalR agree on one full state but use distinct envelopes', () => {
  const api = examples('development', 'engineering/api.md');
  const state = { ...device, position: 12.3 };
  assert.deepEqual(api.find(value => value.data?.deviceId === device.deviceId), {
    success: true, code: 200, message: 'Success', data: state,
    traceId: 'a3ce929d0e0e47364bf92f3577b34da6', timestamp: '2026-12-29T12:00:01.000Z',
  });
  for (const samples of [design, examples('development', 'messaging/signalr.md')]) {
    const push = samples.find(value => value.data?.deviceId === device.deviceId);
    assert.ok(push);
    assert.equal(new Date(push.timestamp).toISOString(), push.timestamp);
    assert.deepEqual(push, { timestamp: push.timestamp, data: state });
  }
});
