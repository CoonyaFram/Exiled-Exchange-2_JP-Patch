'use strict';

// V5 uses the same verified backups and receipts as EE2-JP v4.
// The caller provides the installation path. No code from an ASAR is executed.
const fs = require('node:fs');
const path = require('node:path');
const { randomUUID } = require('node:crypto');
const { openArchive, sha256 } = require('./archive.cjs');
const { localize, isFont, defaultFont } = require('./localize.cjs');
const release = require('./release.json');

const appName = 'Exiled Exchange 2.exe';
const samePath = (a, b) => path.resolve(a).toLowerCase() === path.resolve(b).toLowerCase();

function requirePlain(file, directory = false) {
  const stat = fs.lstatSync(file);
  if (stat.isSymbolicLink() || !samePath(fs.realpathSync.native(file), file) ||
      (directory ? !stat.isDirectory() : !stat.isFile() || stat.nlink !== 1)) {
    throw Error('リンクや特殊な保存先は対象外です。 ' + file);
  }
  return stat;
}

function readFile(file) {
  requirePlain(file);
  return fs.readFileSync(file);
}

// SHA-256 of the released display function only, excluding user dictionaries
// and display mode. v4, v5.0.0 and v5.1.0 share one function and are ambiguous.
const historical = new Map([
  ['36d3c623cb4bdda5aab068b9f545de8e86cef934c6e0af2c346e8410418dd004', '5.2.0'],
  ['475718709dbf611d7b16cd18fab7a03e6e9047832c19690aa56aa4a97327c739', '5.2.1'],
  ['83bc04d24367bd7f53cadd393f6ba8e6a69c5da591630904cac41a757c7fae14', '5.3.0'],
  ['f29c75b569bf0aa23baf86c27dbb6b4f44b9e0bdda39ac14901f1795f323ca31', '5.3.1']
]);

function installedRelease(html, script) {
  if (!script) return null;
  const marker = /<!-- EE2-JP v(\d{1,9}\.\d{1,9}\.\d{1,9}) (\d{4}-\d{2}-\d{2}) -->\s*$/
    .exec(html.slice(0, script.index));
  if (marker) {
    const date = new Date(marker[2]);
    if (!Number.isFinite(date.getTime()) || date.toISOString().slice(0, 10) !== marker[2]) return null;
    return { version: marker[1], published: marker[2] };
  }
  const end = script[1].indexOf(')(...[');
  if (end < 1 || !script[1].startsWith('(function japanesePrices(')) return null;
  const fn = script[1].slice(1, end).replace(/\r\n/g, '\n');
  const version = historical.get(sha256(fn));
  // These four GitHub releases were all published on the same date in Japan.
  return version ? { version, published: '2026-12-19' } : null;
}

function inspect(bytes) {
  const pack = openArchive(bytes);
  const pkg = JSON.parse(pack.read('package.json').toString('utf8'));
  if (pkg.name !== 'exiled-exchange-2' || pkg.main !== 'main.js' ||
      typeof pkg.version !== 'string' || !/^\d+\.\d+\.\d+(?:[-+][a-z0-9.+-]+)?$/i.test(pkg.version)) {
    throw Error('対象の EE2 パッケージを識別できません。');
  }
  const html = pack.read('index.html').toString('utf8');
  // Read the display flag and release as data. Never evaluate the script.
  const script = /<script data-ee2-jp>([\s\S]*?)<\/script>/.exec(html);
  const flag = script && /,(true|false)\]\);$/.exec(script[1]);
  const face = script && /<style data-ee2-jp-font="([a-z-]+)">/.exec(html.slice(0, script.index));
  return { version: pkg.version, patched: html.includes('data-ee2-jp'), hash: sha256(bytes),
           activeRelease: installedRelease(html, script),
           activeFont: script ? (face && isFont(face[1]) ? face[1] : 'original') : null,
           activeCompact: flag ? flag[1] === 'true' : null };
}

function checkPair(base, localized) {
  const orig = openArchive(base), jp = openArchive(localized);
  const html = jp.read('index.html').toString('utf8');
  if (!html.includes('<script data-ee2-jp>') ||
      orig.entries.size !== jp.entries.size || !orig.withIndex(html).equals(localized))
    throw Error('パッケージが想定した内容と一致しません。');
  for (const key of orig.entries.keys()) {
    if (key !== 'index.html' && !orig.read(key).equals(jp.read(key)))
      throw Error('index.html 以外の変更を検出しました。 ' + key);
  }
}

// Each distinct official build has its own immutable backup. A small record
// keyed by the exact patched hash binds this installation to that backup.
const backupFile = (dir, version, hash) => path.join(dir, 'v' + version + '-' + hash + '.asar.bak');
const receiptFile = (dir, hash) => path.join(dir, 'patch-' + hash + '.json');

function readOriginal(dir, live, state) {
  const record = receiptFile(dir, state.hash);
  if (!fs.existsSync(record)) throw Error('この適用済みファイルに対応する記録がありません。上書きしません。');
  const saved = JSON.parse(readFile(record).toString('utf8'));
  if (saved.format !== 4 || saved.version !== state.version || saved.patched !== state.hash ||
      typeof saved.original !== 'string' || !/^[a-f0-9]{64}$/.test(saved.original))
    throw Error('適用記録と現在の EE2 が一致しません。');
  const file = backupFile(dir, state.version, saved.original);
  if (!fs.existsSync(file)) throw Error('この版のバックアップが見つかりません。 ' + file);
  const bytes = readFile(file);
  if (sha256(bytes) !== saved.original) throw Error('バックアップの SHA-256 が一致しません。');
  const info = inspect(bytes);
  if (info.patched || info.version !== state.version) throw Error('バックアップの版が一致しません。');
  checkPair(bytes, live);
  return bytes;
}

function stage(file, bytes) {
  const tmp = path.join(path.dirname(file), '.ee2-jp-' + randomUUID() + '.tmp');
  const fd = fs.openSync(tmp, 'wx');
  let complete = false;
  try {
    try {
      fs.writeFileSync(fd, bytes);
      fs.fsyncSync(fd);
    } finally { fs.closeSync(fd); }
    if (!readFile(tmp).equals(bytes)) throw Error('一時ファイルの照合に失敗しました。');
    complete = true;
    return tmp;
  } finally {
    if (!complete) fs.unlinkSync(tmp);
  }
}

function saveOnce(file, bytes) {
  if (!fs.existsSync(file)) {
    const tmp = stage(file, bytes);
    try {
      fs.copyFileSync(tmp, file, fs.constants.COPYFILE_EXCL);
    } finally { fs.unlinkSync(tmp); }
  }
  if (!readFile(file).equals(bytes)) throw Error('既存のバックアップまたは適用記録の内容が異なります。 ' + file);
}

// These two preferences belong to the Windows user, not to a particular EE2 build.
// Never use them to identify a patch or to authorize a restore.
function readDisplay(file) {
  try {
    if (requirePlain(file).size > 1024) return null;
    const { font, compact } = JSON.parse(fs.readFileSync(file, 'utf8'));
    // Keep the display mode from v5.6.0 even if its font is no longer selectable.
    if ((isFont(font) || font === 'original') && typeof compact === 'boolean') return { font, compact };
  } catch { /* Missing or invalid preferences leave the initial choices in effect. */ }
  return null;
}

function saveDisplay(file, selection) {
  try {
    requirePlain(path.dirname(file), true);
    if (fs.lstatSync(file, { throwIfNoEntry: false })) requirePlain(file);
    const bytes = Buffer.from(JSON.stringify(selection, null, 2) + '\n');
    const tmp = stage(file, bytes);
    try {
      fs.renameSync(tmp, file);
    } catch (error) {
      fs.unlinkSync(tmp);
      throw error;
    }
    return readFile(file).equals(bytes);
  } catch {
    // A settings error must not turn a verified patch into a reported failure.
    return false;
  }
}

function update({ mode, root, backupDir, readLabels, ensureClosed, expectedHash,
                  compact, font, expectedLabelsHash, report = () => {} }) {
  if (!['apply', 'restore', 'check'].includes(mode)) throw Error('操作の指定が不正です。');
  requirePlain(root, true);
  const resources = path.join(root, 'resources');
  requirePlain(resources, true);
  const target = path.join(resources, 'app.asar');
  const exe = path.join(root, appName);
  const exeStat = requirePlain(exe);
  if (mode !== 'check') ensureClosed();
  const live = readFile(target);
  report({ phase: 'package', targetRelease: release });
  const state = inspect(live);
  const version = state.version;
  report({ phase: 'backup', version, hash: state.hash, patch: state.patched ? 'on' : 'off',
           activeCompact: state.activeCompact });
  if (mode !== 'check' && expectedHash && expectedHash !== state.hash)
    throw Object.assign(Error('状態確認後に EE2 のファイルが変わりました。'), { code: 'CHANGED' });
  if (mode === 'restore' && !state.patched)
    return { outcome: 'clean', version, hash: state.hash };

  if (fs.existsSync(backupDir)) requirePlain(backupDir, true);
  const base = state.patched ? readOriginal(backupDir, live, state) : live;
  const original = sha256(base);
  const backup = backupFile(backupDir, version, original);
  const existingBackup = fs.existsSync(backup);
  if (!state.patched && existingBackup && !readFile(backup).equals(base))
    throw Error('既存のバックアップが破損しています。上書きしません。');
  // Only identify an installed patch after verifying its receipt and backup.
  report({ backup: existingBackup ? 'verified' : 'none', backupPath: backup, activeFont: state.activeFont,
           activeRelease: state.activeRelease });
  const displayFile = path.join(backupDir, 'display.json');
  let next = base, selection, displaySaved;
  if (mode !== 'restore') {
    report({ phase: 'labels' });
    const labels = readLabels();
    const labelsHash = sha256(JSON.stringify(labels));
    if (expectedLabelsHash && expectedLabelsHash !== labelsHash)
      throw Object.assign(Error('表示例の確認後に labels.json が変わりました。'), { code: 'CHANGED' });
    if (typeof labels?.compact !== 'boolean')
      throw Error('labels.json の compact には true または false を指定してください。');
    // An explicit selection wins. Only an unpatched installation uses saved choices.
    const saved = readDisplay(displayFile);
    const previous = state.patched ? null : saved;
    const selected = compact ?? state.activeCompact ?? previous?.compact ?? labels.compact;
    const priorFont = state.activeFont ?? previous?.font;
    const selectedFont = font ?? (isFont(priorFont) ? priorFont : defaultFont);
    selection = { font: selectedFont, compact: selected };
    displaySaved = saved?.font === selectedFont && saved?.compact === selected;
    report({ phase: 'layout' });
    const jp = localize(base, { ...labels, compact: selected }, selectedFont);
    next = jp.bytes;
    report({ phase: 'verify' });
    checkPair(base, next);
    const examples = ['transmute', 'aug', 'regal'];
    report({ ...selection, remembered: !!previous, displaySaved, labelsHash, priceTypeface: jp.priceTypeface,
             preview: examples.map(k => jp.data.names[k]),
             shortPreview: examples.map(k => jp.data.short[k] ?? jp.data.names[k]),
             unit: jp.data.short.ex });
  }

  if (mode === 'check')
    return { outcome: state.patched ? (next.equals(live) ? 'current' : 'outdated') : 'ready',
             version, hash: state.hash, backup };
  if (next.equals(live)) {
    if (mode === 'apply' && !displaySaved)
      report({ displaySaved: saveDisplay(displayFile, selection) });
    return { outcome: 'current', version, hash: state.hash, backup };
  }

  const nextHash = sha256(next);
  if (mode === 'apply') {
    report({ phase: 'backup' });
    requirePlain(path.dirname(backupDir), true);
    if (!fs.existsSync(backupDir)) fs.mkdirSync(backupDir);
    requirePlain(backupDir, true);
    saveOnce(backup, base);
    const record = { format: 4, version, original, patched: nextHash };
    saveOnce(receiptFile(backupDir, nextHash), Buffer.from(JSON.stringify(record, null, 2) + '\n'));
  }

  // Stage in the same directory. Never delete or rename the installed file first.
  report({ phase: 'write' });
  const tmp = stage(target, next);
  let replaced = false;
  try {
    ensureClosed();
    const now = requirePlain(exe);
    if (now.size !== exeStat.size || now.mtimeMs !== exeStat.mtimeMs || now.ino !== exeStat.ino ||
        !readFile(target).equals(live))
      throw Object.assign(Error('処理中に EE2 が更新されました。再実行してください。'), { code: 'CHANGED' });
    fs.renameSync(tmp, target);
    replaced = true;
  } finally {
    if (!replaced) fs.unlinkSync(tmp);
  }
  report({ phase: 'after' });
  if (sha256(readFile(target)) !== nextHash)
    throw Error('書き込み後の確認に失敗しました。EE2 を開かず、バックアップを保管してください。');
  if (mode === 'apply' && !displaySaved)
    report({ displaySaved: saveDisplay(displayFile, selection) });
  return { outcome: mode === 'apply' ? 'applied' : 'restored', version, hash: nextHash, backup };
}

module.exports = { update, inspect, appName };
