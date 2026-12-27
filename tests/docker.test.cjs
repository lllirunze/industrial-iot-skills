const test = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { spawnSync } = require('node:child_process');

const cwd = join(__dirname, '../skills/development/assets/docker');
const read = file => readFileSync(join(cwd, file), 'utf8');
const example = read('.env.example');
const compose = read('compose.yaml');

test('scaffold is empty and the telemetry example has no embedded credentials', () => {
  assert.match(read('../docker-empty/compose.yaml'), /^services: \{\}$/m);
  const settings = Object.fromEntries(example.split(/\r?\n/).filter(s => /^[A-Z]/.test(s)).map(s => s.split('=')));
  for (const [, key] of compose.matchAll(/\$\{(\w+)/g)) assert.ok(key in settings, key);
  for (const key of ['MQTT_BACKEND_PASSWORD', 'MQTT_EDGE_D01_PASSWORD', 'EMQX_DASHBOARD_PASSWORD',
    'POSTGRES_PASSWORD', 'POSTGRES_BACKEND_PASSWORD', 'DATA_ROOT', 'COMPOSE_PROJECT_NAME',
    'MQTT_BIND_IP', 'EMQX_DASHBOARD_BIND_IP', 'POSTGRES_BIND_IP']) assert.equal(settings[key], '');
  const acl = read('mqtt/config/acl.conf');
  assert.match(acl, /"edge-D01".*publish.*telemetry\/D01/);
  assert.match(acl, /"backend".*subscribe.*telemetry\/D01/);
  assert.doesNotMatch(acl, /command\/|[+#]/);
  assert.ok(acl.trim().endsWith('{deny, all}.'));
  assert.match(compose, /EMQX_AUTHENTICATION: .*password_based.*built_in_database/);
  assert.match(compose, /EMQX_AUTHORIZATION__NO_MATCH: deny/);
  assert.equal(compose.match(/create_host_path: false/g)?.length, 5);
});

// Render only: no daemon, image pull, site credentials or local .env required.
const available = spawnSync('docker', ['compose', 'version']).status === 0;
function render(overrides = {}) {
  return spawnSync('docker', ['compose', '--env-file', '.env.example', '-f', 'compose.yaml', 'config', '--format', 'json'], {
    cwd, encoding: 'utf8', env: {
      PATH: process.env.PATH, HOME: process.env.HOME, COMPOSE_PROJECT_NAME: 'twin-test-01',
      DATA_ROOT: '/fixture', MQTT_BIND_IP: '127.0.0.1', EMQX_DASHBOARD_BIND_IP: '127.0.0.1',
      POSTGRES_BIND_IP: '127.0.0.1', POSTGRES_PASSWORD: 'fixture-db',
      POSTGRES_BACKEND_PASSWORD: 'fixture-runtime', EMQX_DASHBOARD_PASSWORD: 'fixture-dashboard', ...overrides,
    },
  });
}

test('Compose rejects missing site inputs and honors service overrides', { skip: !available }, () => {
  for (const key of ['DATA_ROOT', 'MQTT_BIND_IP', 'EMQX_DASHBOARD_BIND_IP', 'POSTGRES_BIND_IP',
    'POSTGRES_PASSWORD', 'POSTGRES_BACKEND_PASSWORD', 'EMQX_DASHBOARD_PASSWORD']) {
    const failed = render({ [key]: '' });
    assert.notEqual(failed.status, 0, key);
    assert.match(failed.stderr, new RegExp(key));
  }
  const result = render({ POSTGRES_DATA_DIR: '/second/db', MQTT_PORT: '1884' });
  assert.equal(result.status, 0, result.stderr);
  const { services } = JSON.parse(result.stdout);
  assert.deepEqual(Object.keys(services).sort(), ['db', 'mqtt']);
  assert.equal(services.mqtt.volumes.find(v => !v.read_only).source, '/fixture/mqtt');
  assert.equal(services.db.volumes.find(v => !v.read_only).source, '/second/db');
  assert.ok(services.mqtt.ports.some(p => String(p.published) === '1884'));
  for (const service of Object.values(services)) {
    assert.ok(service.volumes.every(v => v.type === 'bind' && !v.bind?.create_host_path));
    assert.ok(service.ports.every(p => p.host_ip === '127.0.0.1'));
    assert.equal(service.environment.TZ, 'UTC');
    assert.equal(service.restart, 'unless-stopped');
    assert.ok(service.healthcheck && !service.depends_on);
    assert.deepEqual(service.logging.options, { 'max-file': '5', 'max-size': '10m' });
  }
});
