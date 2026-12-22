'use strict';

// These tests only operate on an in-memory example packaged in a fresh test folder.
// The placeholder .exe contains plain text and is never run. Windows tests also
// compile local test programs to check the folder logic and off-screen WPF UI.
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const { openArchive, sha256 } = require('../lib/archive.cjs');
const { appName, update, inspect } = require('../lib/direct.cjs');
const { classify, matchesTarget } = require('../lib/bridge.cjs');
const { localize } = require('../lib/localize.cjs');
const labels = require('../labels.json');
const release = require('../lib/release.json');

test('a custom directory must match the selected runtime exactly', () => {
  const dir = 'D:\\ゲーム\\Trade Tool';
  const exe = path.win32.join(dir, appName);
  const other = 'C:\\Program Files\\Exiled Exchange 2';
  assert.ok(matchesTarget(exe, dir, exe));
  assert.ok(matchesTarget(exe, dir.toLowerCase() + '\\', exe.toUpperCase()));
  assert.ok(!matchesTarget(exe, other, exe));
  assert.ok(!matchesTarget(exe, dir, path.win32.join(other, appName)));
  assert.ok(!matchesTarget(exe + '.old', dir, exe + '.old'));
  assert.ok(!matchesTarget(exe, undefined, exe));
  assert.ok(!matchesTarget(exe, dir, undefined));
  for (const root of ['.', '\\Games', '\\\\server\\share']) {
    const file = path.win32.join(root, appName);
    assert.ok(!matchesTarget(file, root, file));
  }
});

function example(version = '0.0.1', html = '<body><main id="app"></main></body>', { bulk = true, controls = true, face } = {}) {
  const header = { files: {} };
  const parts = [];
  let offset = 0;
  function add(name, value) {
    const data = Buffer.from(value);
    const keys = name.split('/');
    const leaf = keys.pop();
    let dir = header;
    for (const key of keys) dir = dir.files[key] ??= { files: {} };
    const hash = sha256(data);
    dir.files[leaf] = {
      offset: String(offset), size: data.length,
      integrity: { algorithm: 'SHA256', hash, blockSize: 4194304, blocks: [hash] }
    };
    parts.push(data);
    offset += data.length;
  }
  add('package.json', JSON.stringify({ name: 'exiled-exchange-2', version, main: 'main.js' }));
  add('index.html', html);
  if (face) add('assets/Fontin-SmallCaps-Hinted-abc.ttf', face);
  add('assets/test.js', '// table-stripped account-status .priceCurrency .normalizedPriceCurrency');
  if (controls) add('assets/controls.js', '// xchgRateCurrency currency_only_exalted filter_exalt_divine currencyText');
  if (bulk) add('assets/bulk.js', '// trade-table-heading xchgExalted trade_result.you_have trade_result.stack');
  add('data/ja/items.ndjson', ['transmute', 'aug', 'regal', 'exalted', 'chaos', 'divine']
    .map(tradeTag => JSON.stringify({ name: 'テスト ' + tradeTag, tradeTag })).join('\n'));
  const json = Buffer.from(JSON.stringify(header));
  const prefix = Buffer.alloc(16 + 4 * Math.ceil(json.length / 4));
  [4, prefix.length - 8, prefix.length - 12, json.length].forEach((n, i) => prefix.writeUInt32LE(n, 4 * i));
  json.copy(prefix, 16);
  return Buffer.concat([prefix, ...parts]);
}

function fixture(t, initial = example()) {
  const output = path.resolve(__dirname, '..', 'dist');
  fs.mkdirSync(output, { recursive: true });
  const parent = fs.realpathSync.native(output);
  const root = fs.mkdtempSync(path.join(parent, 'test-'));
  t.after(() => {
    assert.equal(path.dirname(fs.realpathSync.native(root)), parent);
    assert.match(path.basename(root), /^test-[a-zA-Z0-9]{6}$/);
    fs.rmSync(root, { recursive: true });
  });
  const target = path.join(root, 'resources', 'app.asar');
  const backupDir = path.join(root, 'backups');
  const exe = path.join(root, appName);
  fs.mkdirSync(path.dirname(target));
  fs.writeFileSync(exe, 'placeholder');
  fs.writeFileSync(target, initial);
  const read = () => fs.readFileSync(target);
  const run = (mode, options) => update({
    mode, root, backupDir, readLabels: () => labels, ensureClosed() {},
    expectedHash: sha256(read()), ...options
  });
  const preview = () => {
    const fields = {};
    const result = run('check', { report: part => Object.assign(fields, part) });
    return { ...fields, ...result };
  };
  return { target, backupDir, exe, read, run, preview, display: path.join(backupDir, 'display.json') };
}

function runWindowsTest(t, source, extra = []) {
  const { execFileSync } = require('node:child_process');
  const { exe } = fixture(t);
  const cwd = path.dirname(exe);
  const framework = path.join(process.env.SystemRoot, 'Microsoft.NET', 'Framework', 'v4.0.30319');
  const compiler = path.join(framework, 'csc.exe');
  const check = path.join(cwd, 'WindowsTests.exe');
  execFileSync(compiler, ['/nologo', '/utf8output', '/codepage:65001', '/out:' + check,
    '/r:System.Web.Extensions.dll', '/resource:lib\\release.json,release.json',
    'tests\\' + source, 'src\\Engine.cs', 'src\\Installations.cs', ...extra],
    { cwd: path.join(__dirname, '..'), windowsHide: true, stdio: 'inherit' });
  execFileSync(check, [], { cwd, windowsHide: true, timeout: 30000, stdio: 'inherit' });
}

test('Windows folder preference, detection and startup fallback', { skip: process.platform !== 'win32' }, t => {
  runWindowsTest(t, 'Installations.test.cs');
});

test('WPF opens the picker automatically and keeps a valid selection', { skip: process.platform !== 'win32' }, t => {
  const wpf = path.join(process.env.SystemRoot, 'Microsoft.NET', 'Framework', 'v4.0.30319', 'WPF');
  runWindowsTest(t, 'FolderWindow.test.cs', ['/main:FolderWindowTests', '/resource:src\\Window.xaml,Window.xaml',
    '/r:System.Xaml.dll', '/r:System.Windows.Forms.dll', '/r:' + path.join(wpf, 'WindowsBase.dll'),
    '/r:' + path.join(wpf, 'PresentationCore.dll'), '/r:' + path.join(wpf, 'PresentationFramework.dll'),
    'src\\Window.cs', 'src\\Status.cs']);
});

test('separate installations share backups without changing the other copy', t => {
  const installed = fixture(t), second = fixture(t);
  const original = installed.read();
  const backupDir = installed.backupDir;
  assert.equal(installed.run('apply', { compact: false }).outcome, 'applied');
  const applied = installed.read();
  assert.deepEqual(second.read(), original);
  assert.equal(second.run('apply', { backupDir, compact: true }).outcome, 'applied');
  assert.notDeepEqual(second.read(), applied);
  assert.equal(second.run('restore', { backupDir }).outcome, 'restored');
  assert.deepEqual(second.read(), original);
  assert.deepEqual(installed.read(), applied);
  assert.equal(installed.run('restore').outcome, 'restored');
  assert.deepEqual(installed.read(), original);
});

test('check is read-only, apply changes just index.html, restore is byte exact', t => {
  const { run, read, backupDir, exe } = fixture(t);
  const original = read();
  assert.equal(run('check').outcome, 'ready');
  assert.equal(run('restore').outcome, 'clean');
  assert.equal(fs.existsSync(backupDir), false);
  assert.deepEqual(read(), original);
  const first = run('apply');
  assert.equal(first.outcome, 'applied');
  assert.deepEqual(fs.readFileSync(first.backup), original);
  const before = openArchive(original), after = openArchive(read());
  assert.match(after.read('index.html').toString(), /<script data-ee2-jp>/);
  for (const key of before.entries.keys()) {
    if (key !== 'index.html') assert.deepEqual(after.read(key), before.read(key));
  }
  assert.equal(run('check').outcome, 'current');
  assert.equal(run('apply').outcome, 'current');
  const change = { readLabels: () => ({ ...labels, names: { aug: '増強テスト' } }) };
  assert.equal(run('check', change).outcome, 'outdated');
  assert.equal(run('apply', change).backup, first.backup);
  assert.equal(run('restore', { readLabels: () => assert.fail('restore needs no dictionary') }).outcome, 'restored');
  assert.deepEqual(read(), original);
  assert.equal(fs.readFileSync(exe, 'utf8'), 'placeholder');
});

test('check reports EE2, the verified applied release and the bundled release separately', t => {
  const { run, read } = fixture(t);
  const check = (options = {}) => {
    const fields = {};
    const result = run('check', { ...options, report: r => Object.assign(fields, r) });
    return { ...fields, ...result };
  };
  assert.match(release.version, /^\d+\.\d+\.\d+$/);
  assert.equal(new Date(release.published).toISOString().slice(0, 10), release.published);
  const initial = check();
  assert.equal(initial.version, '0.0.1');
  assert.equal(initial.activeRelease, null);
  assert.deepEqual(initial.targetRelease, release);
  for (const compact of [true, false]) {
    run('apply', { compact });
    const installed = read();
    const current = check();
    assert.equal(current.outcome, 'current');
    assert.deepEqual(current.activeRelease, release);
    assert.deepEqual(current.targetRelease, release);
    assert.equal(current.activeCompact, compact);
    const settings = check({ readLabels: () => ({ ...labels, short: { ...labels.short, aug: '別名' } }) });
    assert.equal(settings.outcome, 'outdated');
    assert.deepEqual(settings.activeRelease, settings.targetRelease);
    assert.deepEqual(read(), installed);
  }
  run('restore');
  assert.equal(check().activeRelease, null);
});

test('unrecognized legacy code has no guessed release and a marker needs a real calendar date', () => {
  const script = '<script data-ee2-jp>(function japanesePrices(){throw Error()})(...[{},true]);</script>';
  const parse = header => inspect(example('1.0.3', '<body>'+header+script+'</body>'));
  assert.equal(parse('').activeRelease, null);
  assert.equal(parse('').activeCompact, true);
  assert.equal(parse('<!-- EE2-JP v1.2.3 2025-02-29 -->\n').activeRelease, null);
  assert.deepEqual(parse('<!-- EE2-JP v1.2.3 2024-02-29 -->\n').activeRelease,
    { version: '1.2.3', published: '2024-02-29' });
});

test('check never reports an applied version from an unverified backup', t => {
  const { run } = fixture(t);
  const applied = run('apply');
  fs.writeFileSync(applied.backup, 'damaged');
  const fields = {};
  assert.throws(() => run('check', { report: value => Object.assign(fields, value) }), /SHA-256/);
  assert.equal(fields.activeRelease, undefined);
  assert.deepEqual(fields.targetRelease, release);
});

test('a clean install defaults to full names and keeps custom or already applied choices', t => {
  const { run } = fixture(t);
  const check = (config = labels) => {
    const preview = {};
    run('check', { readLabels: () => config, report: fields => Object.assign(preview, fields) });
    return preview;
  };
  assert.equal(check().compact, false);
  const preferShort = { ...labels, compact: true };
  assert.equal(check(preferShort).compact, true);
  run('apply');
  assert.equal(check(preferShort).compact, false);
  run('apply', { compact: true });
  assert.equal(check().compact, true);
  run('restore');
  assert.equal(check().compact, true);
});

test('the tool UI font remains the default and an explicit font survives restoration', t => {
  const { run, read } = fixture(t);
  const clean = read();
  const preview = {};
  run('check', { report: fields => Object.assign(preview, fields) });
  assert.equal(preview.activeFont, null);
  assert.equal(preview.font, 'yu-gothic-ui');
  assert.equal(preview.compact, false);
  assert.deepEqual(read(), clean);
  run('apply');
  assert.equal(inspect(read()).activeFont, 'yu-gothic-ui');
  assert.deepEqual(read(), localize(clean, labels, 'yu-gothic-ui').bytes);
  run('apply', { font: 'yu-demibold' });
  assert.equal(run('apply').outcome, 'current');
  assert.equal(inspect(read()).activeFont, 'yu-demibold');
  run('restore');
  run('check', { report: fields => Object.assign(preview, fields) });
  assert.equal(preview.font, 'yu-demibold');
  assert.equal(preview.remembered, true);
  assert.equal(preview.activeFont, null);
});

test('the retired font in saved preferences keeps the mode and migrates only after apply', t => {
  const { run, preview, read, display, backupDir } = fixture(t);
  fs.mkdirSync(backupDir);
  const clean = read();
  for (const compact of [true, false]) {
    const old = JSON.stringify({ font: 'original', compact });
    fs.writeFileSync(display, old);
    const ready = preview();
    assert.equal(ready.font, 'yu-gothic-ui');
    assert.equal(ready.compact, compact);
    assert.equal(ready.displaySaved, false);
    assert.equal(fs.readFileSync(display, 'utf8'), old);
    assert.deepEqual(read(), clean);
    run('apply');
    assert.deepEqual(JSON.parse(fs.readFileSync(display)), { font: 'yu-gothic-ui', compact });
    assert.equal(preview().activeFont, 'yu-gothic-ui');
    assert.equal(preview().activeCompact, compact);
    run('restore');
  }
});

test('an app update keeps the last applied settings without applying or reusing a backup', t => {
  const { run, preview, read, target, display } = fixture(t);
  const choice = { font: 'yu-regular', compact: true };
  const old = run('apply', choice);
  assert.deepEqual(JSON.parse(fs.readFileSync(display)), choice);
  const next = example('0.0.2');
  fs.writeFileSync(target, next);
  const ready = preview();
  assert.equal(ready.outcome, 'ready');
  assert.notEqual(ready.backupPath, old.backup);
  assert.equal(fs.existsSync(ready.backupPath), false);
  assert.equal(ready.activeRelease, null);
  assert.equal(ready.activeFont, null);
  assert.equal(ready.activeCompact, null);
  assert.equal(ready.remembered, true);
  assert.equal(ready.font, choice.font);
  assert.equal(ready.compact, choice.compact);
  assert.deepEqual(read(), next);
  run('apply');
  assert.equal(preview().activeFont, choice.font);
  assert.equal(preview().activeCompact, choice.compact);
  assert.deepEqual(fs.readFileSync(ready.backupPath), next);
  run('restore');
  assert.deepEqual(read(), next);
  assert.deepEqual(JSON.parse(fs.readFileSync(display)), choice);
});

test('a preview or failed reapplication cannot replace the last successful settings', t => {
  const { run, preview, display, target } = fixture(t);
  const applied = { font: 'ms-pmincho', compact: false };
  run('apply', applied);
  const edit = { font: 'yu-gothic-ui', compact: true };
  run('check', edit);
  let count = 0;
  assert.throws(() => run('apply', { ...edit, ensureClosed() {
    if (++count === 2) fs.writeFileSync(target, example('0.0.3'));
  }}), { code: 'CHANGED' });
  assert.deepEqual(JSON.parse(fs.readFileSync(display)), applied);
  assert.equal(preview().font, applied.font);
  assert.equal(preview().compact, false);
  run('apply', edit);
  assert.deepEqual(JSON.parse(fs.readFileSync(display)), edit);
});

test('the verified patch takes precedence, and settings can be saved without touching it', t => {
  const { run, preview, read, display } = fixture(t);
  const choice = { font: 'biz-udp', compact: true };
  run('apply', choice);
  const installed = read();
  fs.writeFileSync(display, JSON.stringify({ font: 'original', compact: false }));
  const current = preview();
  assert.equal(current.font, choice.font);
  assert.equal(current.compact, choice.compact);
  assert.equal(current.remembered, false);
  assert.equal(current.displaySaved, false);
  assert.equal(run('apply').outcome, 'current');
  assert.equal(preview().displaySaved, true);
  assert.deepEqual(JSON.parse(fs.readFileSync(display)), choice);
  assert.deepEqual(read(), installed);
});

test('invalid or unwritable preferences cannot block applying or restoring the app', t => {
  const { run, preview, read, backupDir, display } = fixture(t);
  const clean = read();
  fs.mkdirSync(backupDir);
  for (const invalid of ['{', 'null', '{"font":"__proto__","compact":true}',
                         '{"font":"original","compact":"false"}', ' '.repeat(1025)]) {
    fs.writeFileSync(display, invalid);
    const ready = preview();
    assert.equal(ready.remembered, false);
    assert.equal(ready.font, 'yu-gothic-ui');
    assert.equal(ready.compact, false);
    assert.equal(fs.readFileSync(display, 'utf8'), invalid);
  }
  fs.unlinkSync(display);
  fs.mkdirSync(display);
  assert.equal(run('apply').outcome, 'applied');
  assert.equal(preview().displaySaved, false);
  assert.equal(preview().outcome, 'current');
  assert.equal(run('restore').outcome, 'restored');
  assert.deepEqual(read(), clean);
  assert.equal(fs.statSync(display).isDirectory(), true);
});

test('changing just the Japanese font persists independently of the display mode', t => {
  const { run, read } = fixture(t);
  const original = read();
  const check = () => {
    const fields = {};
    const result = run('check', { report: r => Object.assign(fields, r) });
    return { ...fields, ...result };
  };
  const first = run('apply');
  assert.equal(check().font, 'yu-gothic-ui');
  const initial = read();
  const fonts = [
    ['yu-demibold', 'YuMincho-Demibold'], ['yu-regular', 'YuMincho-Regular'],
    ['biz-udp', 'BIZ-UDPMincho-Medium'], ['ms-pmincho', 'MS-PMincho'],
    ['yu-gothic-ui', 'YuGothicUI-Semibold']
  ];
  for (const [font, name] of fonts) {
    const result = run('apply', { font });
    assert.equal(result.outcome, 'applied');
    assert.equal(result.backup, first.backup);
    const current = check();
    assert.equal(current.font, font);
    assert.equal(current.activeFont, font);
    assert.equal(current.compact, false);
    assert.equal(current.outcome, 'current');
    const html = openArchive(read()).read('index.html').toString();
    assert.ok(html.includes('local("' + name + '")'));
    assert.match(html, /unicode-range:U\+3000-30FF/);
    assert.doesNotMatch(html, /url\(/);
    assert.equal(run('apply').outcome, 'current');
  }
  run('apply', { compact: true });
  assert.equal(check().font, 'yu-gothic-ui');
  run('apply', { font: 'ms-pmincho' });
  assert.equal(check().compact, true);
  run('apply', { compact: false, font: 'yu-gothic-ui' });
  assert.deepEqual(read(), initial);
  run('restore');
  assert.deepEqual(read(), original);
});

test('the retired font can be recognized in old patches but cannot be applied', t => {
  const { run, read, backupDir } = fixture(t);
  const original = read();
  for (const font of ['original', 'other', '__proto__', 'constructor', 'x"></style>', ['yu-regular']]) {
    assert.throws(() => run('apply', { font }), /フォント/);
    assert.equal(fs.existsSync(backupDir), false);
    assert.deepEqual(read(), original);
  }
  const legacy = inspect(example('1.0.1', '<body><script data-ee2-jp>f(...[{},false]);</script></body>'));
  assert.equal(legacy.activeFont, 'original');
  assert.equal(legacy.activeCompact, false);
});

test('the optional English preview font comes from the local archive only', t => {
  const face = Buffer.concat([Buffer.from([0, 1, 0, 0]), Buffer.from('synthetic font sample')]);
  const {run,read}=fixture(t, example(undefined,undefined,{face}));
  const report={};
  run('check',{report:r=>Object.assign(report,r)});
  assert.equal(report.priceTypeface,face.toString('base64'));
  run('apply',{font:'yu-regular'});
  assert.equal(openArchive(read()).read('index.html').includes(report.priceTypeface), false);
  assert.equal(localize(example(),labels).priceTypeface, null);
  for (const invalid of [Buffer.alloc(2), Buffer.alloc(30), Buffer.alloc(300000)]) {
    assert.equal(localize(example(undefined, undefined, {face:invalid}), labels).priceTypeface, null);
  }
});

test('previews are read-only and selecting either display mode survives a fresh check', t => {
  const { run, read, backupDir } = fixture(t);
  const original = read();
  const config = { ...labels, names: { transmute: '変成のオーブ' }, short: { ...labels.short, aug: '増' } };
  const check = () => {
    const values = {};
    const result = run('check', { readLabels: () => config, report: fields => Object.assign(values, fields) });
    return { ...values, ...result };
  };
  const ready = check();
  assert.equal(ready.activeCompact, null);
  assert.equal(ready.compact, labels.compact);
  assert.deepEqual(ready.preview, ['変成のオーブ', 'テスト aug', 'テスト regal']);
  assert.deepEqual(ready.shortPreview, ['変成', '増', '王者']);
  assert.equal(ready.unit, '高貴');
  assert.deepEqual(read(), original);
  assert.equal(fs.existsSync(backupDir), false);
  let backup;
  for (const compact of [true, false, true]) {
    const before = check();
    const result = run('apply', { compact, readLabels: () => config, expectedLabelsHash: before.labelsHash });
    assert.equal(result.outcome, 'applied');
    assert.deepEqual(read(), localize(original, { ...config, compact }).bytes);
    backup ??= result.backup;
    assert.equal(result.backup, backup);
    const current = check();
    assert.equal(current.activeCompact, compact);
    assert.equal(current.compact, compact);
    assert.equal(current.outcome, 'current');
    assert.equal(config.compact, labels.compact);
  }
  assert.equal(run('restore').outcome, 'restored');
  assert.deepEqual(read(), original);
});

test('stale preview cannot overwrite later dictionary edits or affect the installed files', t => {
  const { run, read, backupDir } = fixture(t);
  const original = read();
  let expectedLabelsHash;
  run('check', { report: e => { if (e.labelsHash) expectedLabelsHash = e.labelsHash; } });
  assert.match(expectedLabelsHash, /^[a-f0-9]{64}$/);
  const changed = { ...labels, short: { transmute: '更新' } };
  assert.throws(() => run('apply', { compact: true, expectedLabelsHash, readLabels: () => changed }),
    { code: 'CHANGED' });
  assert.deepEqual(read(), original);
  assert.equal(fs.existsSync(backupDir), false);
});

test('each build gets its own backup and cannot restore the previous version', t => {
  const { run, target, read } = fixture(t);
  const old = run('apply');
  const next = example('0.0.2');
  fs.writeFileSync(target, next);
  assert.equal(run('restore').outcome, 'clean');
  assert.notEqual(run('apply').backup, old.backup);
  run('restore');
  assert.deepEqual(read(), next);
});

test('unrecognized layout prompts an update and leaves the files alone', t => {
  const unsupported = example('0.0.3', '<body>different layout</body>');
  const { run, read, backupDir } = fixture(t, unsupported);
  let phase;
  assert.throws(() => run('apply', { report: e => { phase = e.phase ?? phase; } }),
    error => classify(error, phase) === 'update' && /未対応/.test(error.message));
  assert.deepEqual(read(), unsupported);
  assert.equal(fs.existsSync(backupDir), false);
});

test('refuses a running application, stale confirmation, or concurrent update', t => {
  const { run, read, target } = fixture(t);
  const original = read();
  assert.throws(() => run('apply', { ensureClosed() { throw Error('running'); } }), /running/);
  assert.throws(() => run('apply', { expectedHash: '0'.repeat(64) }), { code: 'CHANGED' });
  assert.deepEqual(read(), original);
  let checks = 0;
  const next = example('0.0.4');
  assert.throws(() => run('apply', {
    ensureClosed() { if (++checks === 2) fs.writeFileSync(target, next); }
  }), { code: 'CHANGED' });
  assert.deepEqual(read(), next);
  assert.deepEqual(fs.readdirSync(path.dirname(target)), ['app.asar']);
});

test('refuses a corrupt backup or an unknown modification', t => {
  const { run, read, target } = fixture(t);
  const result = run('apply');
  const patched = read();
  fs.writeFileSync(result.backup, 'bad');
  assert.throws(() => run('restore'), /SHA-256/);
  assert.deepEqual(read(), patched);
  const pack = openArchive(patched);
  const unknown = pack.withIndex(pack.read('index.html').toString() + ' ');
  fs.writeFileSync(target, unknown);
  assert.throws(() => run('apply'), /記録/);
  assert.deepEqual(read(), unknown);
});

test('bulk headings, stack prices and listing prices follow the same currency dictionary', () => {
  const options = { ...labels, names: { exalted: '高貴なオーブ', divine: '神のオーブ' },
                    short: { ...labels.short, exalted: '短い名前' } };
  for (const compact of [false, true]) {
    const { data } = localize(example(), { ...options, compact });
    assert.deepEqual(data.bulk, { exalt: '短い名前', chaos: 'カオス', div: '神' });
    const dict = compact ? data.short : data.names;
    assert.equal(dict.exalt, compact ? '短い名前' : '高貴なオーブ');
    assert.equal(dict.exalt, dict.exalted);
    assert.equal(dict.exalt, dict.ex);
    assert.equal(dict.div, dict.divine);
    assert.equal(dict.c, dict.chaos);
  }
});

test('bulk labels stay abbreviated without changing full names or the selected stack mode', () => {
  for (const compact of [false, true]) {
    const { data } = localize(example(), { ...labels, compact, short: {} });
    assert.deepEqual(data.bulk, { exalt: '高貴', chaos: 'カオス', div: '神' });
    assert.equal(data.names.exalted, 'テスト exalted');
    assert.equal(data.compact, compact);
  }
});

// Exercise the script generated from our synthetic example, never an installed archive.
function displayExample(options, elements, font) {
  const { bytes } = localize(example(), options, font);
  const html = openArchive(bytes).read('index.html').toString();
  const script = /<script data-ee2-jp>([\s\S]*?)<\/script>/.exec(html)[1];
  let update;
  vm.runInNewContext(script, {
    getComputedStyle: () => ({ fontFamily: 'FontinSmallCaps, FrizQuadrataC' }),
    document: { body: {}, querySelectorAll: () => elements },
    MutationObserver: class {
      constructor(fn) { update = fn; }
      observe() {}
    }
  });
  return el => update([{ target: el.firstChild, addedNodes: [] }]);
}

function textElement(node) {
  const attrs = new Set();
  const styles = new Map();
  const el = {
    firstChild: node, childNodes: [node], hasAttribute: name => attrs.has(name),
    toggleAttribute: (name, on) => on ? attrs.add(name) : attrs.delete(name),
    style: {
      setProperty: (k, v) => styles.set(k, v), removeProperty: k => styles.delete(k),
      getPropertyValue: k => styles.get(k) ?? ''
    }
  };
  node.parentElement = el;
  return el;
}

test('a recycled price cell restores its original font for unrecognized text', () => {
  const node = { nodeType: 3, data: '2 exalted' };
  const price = textElement(node);
  const row = {
    firstChild: node, isConnected: true, matches: selector => selector === 'tr',
    closest: () => row, querySelector: selector => selector.includes('td:first-child') ? price :
      selector === '.account-status' ? {} : null
  };
  price.closest = () => row;
  const refresh = displayExample(labels, [row]);
  refresh(row);
  assert.equal(price.hasAttribute('data-ee2-jp-text'), true);
  assert.equal(price.style.getPropertyValue('--ee2-jp-base'), 'FontinSmallCaps, FrizQuadrataC');
  node.data = '2 unknown';
  refresh(row);
  assert.equal(price.hasAttribute('data-ee2-jp-text'), false);
  assert.equal(price.style.getPropertyValue('--ee2-jp-base'), '');
});

test('search results use two short labels for converted prices and the selected mode for plain prices', () => {
  for (const compact of [false, true]) {
    const node = { nodeType: 3, data: '1 transmute (0.3 ex)' };
    const price = textElement(node);
    const row = {
      firstChild: node, isConnected: true, matches: selector => selector === 'tr',
      closest: () => row,
      querySelector: selector => selector.includes('td:first-child') ? price :
        selector === '.account-status' ? {} : null
    };
    price.closest = () => row;
    const refresh = displayExample({
      ...labels, compact, names: { aug: '増強のオーブ' }, short: { ...labels.short, aug: '増' }
    }, [row]);
    assert.equal(node.data, '1 変成 (0.3 高貴)');
    for (const [input, expected] of [
      ['1 aug', compact ? '1 増' : '1 増強のオーブ'],
      ['12 AUG (0.5 DIV)', '12 増 (0.5 神)'],
      ['1,000 aug (2.1 c)', '1,000 増 (2.1 カオス)'],
      ['2 unknown (1 ex)', '2 unknown (1 高貴)'],
      ['1 aug', compact ? '1 増' : '1 増強のオーブ']
    ]) {
      node.data = input;
      refresh(row);
      refresh(row);
      assert.equal(node.data, expected);
    }
  }
});

test('async currency changes in #price-window keep the bulk heading short in both modes', () => {
  for (const compact of [false, true]) {
    const text = { nodeType: 3, data: 'exalt' };
    const label = textElement(text);
    label.matches = selector => selector === 'span';
    // The real header has div.flex.pl-1 inside a table row, outside the rate popup.
    const cells = [label, { textContent: '\u2009/\u2009' }, { textContent: '一括' }];
    const ratio = {
      firstElementChild: label, children: cells, childNodes: cells, isConnected: true,
      matches: selector => selector.includes('#price-window div.pl-1'),
      toggleAttribute() {}
    };
    const row = {
      isConnected: true, matches: selector => selector === 'tr',
      closest: selector => selector === 'table.table-stripped' ? {} : null,
      querySelector: selector => selector.includes('th.trade-table-heading') ? ratio : null
    };
    label.closest = selectors => [ratio, row].find(el =>
      selectors.split(',').some(selector => el.matches(selector.trim())));
    const refresh = displayExample({ ...labels, compact }, [row]);
    assert.equal(text.data, '高貴');
    assert.equal(label.hasAttribute('data-ee2-jp-text'), true);
    for (const [key, expected] of [['div', '神'], ['exalt', '高貴'], ['chaos', 'カオス']]) {
      text.data = key;
      refresh(label);
      assert.equal(text.data, expected);
    }
    assert.equal(cells[2].textContent, '一括');
  }
});

test('rate rows always use short units, even after a live update or with an older dictionary', () => {
  for (const compact of [false, true]) {
    const node = { nodeType: 3, data: '0.1 div ⇒ 27 ex' };
    const rate = textElement(node);
    rate.isConnected = true;
    rate.matches = selector => selector.includes('.tippy-content');
    rate.closest = () => rate;
    const refresh = displayExample({ ...labels, compact, short: {} }, [rate]);
    assert.equal(node.data, '0.1 神 ⇒ 27 高貴');
    node.data = '0.9 div ⇒ 2,300 c';
    refresh(rate);
    assert.equal(node.data, '0.9 神 ⇒ 2,300 カオス');
    node.data = '0.9 div ⇒ 23 unknown';
    refresh(rate);
    assert.equal(node.data, '0.9 div ⇒ 23 unknown');
    assert.equal(rate.hasAttribute('data-ee2-jp-text'), false);
  }
});

test('reference prices keep their spacing and short names, excluding graph and icon prices', () => {
  function price(text, graph = false) {
    const node = { nodeType: 3, data: text };
    const span = { matches: tag => tag === 'span', textContent: '19' };
    return {
      matches: selector => selector.includes('whitespace-nowrap'),
      parentElement: { matches: () => graph },
      lastElementChild: { ...span, previousElementSibling: span, firstChild: node, childNodes: [node] },
      toggleAttribute() {}
    };
  }
  for (const compact of [false, true]) {
    const boxes = [price('\u00a0exalted'), price('\u00a0chaos'), price('\u00a0div'),
      price('\u00a0div', true), price(' ×'), price('\u00a0other')];
    displayExample({ ...labels, compact, short: { ...labels.short, exalted: '任意' } }, boxes);
    assert.deepEqual(boxes.map(box => box.lastElementChild.firstChild.data),
      ['\u00a0任意', '\u00a0カオス', '\u00a0神', '\u00a0div', ' ×', '\u00a0other']);
  }
});

for (const view of ['bulk', 'controls']) {
  test('unsupported ' + view + ' view reports the need to update before writing', t => {
    const initial = example('0.0.5', undefined, { [view]: false });
    const { run, read, backupDir } = fixture(t, initial);
    let phase;
    assert.throws(() => run('apply', { report: e => { phase = e.phase ?? phase; } }),
      error => classify(error, phase) === 'update' && /未対応/.test(error.message));
    assert.deepEqual(read(), initial);
    assert.equal(fs.existsSync(backupDir), false);
  });
}

test('custom currency labels are escaped and bad settings are reported separately', () => {
  const input = '</script><b>test</b>';
  const result = localize(example(), { ...labels, names: { transmute: input } });
  assert.equal(result.data.names.transmute, input);
  assert.equal(openArchive(result.bytes).read('index.html').toString().includes(input), false);
  assert.throws(() => localize(example(), { ...labels, compact: 1 }),
    error => classify(error, 'layout') === 'labels');
});
