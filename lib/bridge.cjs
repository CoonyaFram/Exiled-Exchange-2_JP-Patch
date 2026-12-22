'use strict';
// One operation per process. The UI only sends a write command after confirmation.
const fs = require('node:fs');
const path = require('node:path');
const { execFileSync } = require('node:child_process');
const { appName, update } = require('./direct.cjs');
const { isFont } = require('./localize.cjs');

function issue(code, text) {
  return Object.assign(new Error(text), {code});
}

function ensureClosed() {
  const tasklist = path.join(process.env.SystemRoot, 'System32', 'tasklist.exe');
  let lines;
  try {
    lines = execFileSync(tasklist, ['/FI', 'IMAGENAME eq ' + appName, '/FI',
      'PID ne ' + process.pid, '/FO', 'CSV', '/NH'], {encoding:'utf8', timeout:15000, windowsHide:true});
  } catch {
    throw issue('PROCESS', '実行中のアプリを確認できないため、処理を中止しました。');
  }
  if (lines.toLowerCase().includes('"' + appName.toLowerCase() + '"'))
    throw issue('RUNNING', 'Exiled Exchange 2 が起動しています。');
}

function classify(error, phase) {
  const kinds = { RUNNING:'running', PROCESS:'process', CHANGED:'changed',
    EACCES:'permission', EPERM:'permission', EROFS:'permission',
    ENOSPC:'space', EBUSY:'locked', ENOMEM:'memory', TOOL:'tool' };
  if (phase === 'after') return 'after';
  if (kinds[error.code]) return kinds[error.code];
  if (phase === 'labels' || error.message.includes('labels.json')) return 'labels';
  if (phase === 'backup') return 'backup';
  if (error.message.includes('ファイルの検証に失敗')) return 'damaged';
  if (['package','layout','verify'].includes(phase)) return 'update';
  if (error.code === 'ENOENT') return 'missing';
  if (phase === 'write') return 'write';
  return 'unknown';
}

function matchesTarget(runtime, expectedRoot, expectedExe) {
  if (![runtime, expectedRoot, expectedExe].every(p => typeof p === 'string' && /^[a-z]:[\\/]/i.test(p))) return false;
  const win = path.win32;
  const same = (a, b) => win.resolve(a).toLowerCase() === win.resolve(b).toLowerCase();
  return same(runtime, expectedExe) && same(runtime, win.join(expectedRoot, appName));
}

function run(mode, expectedHash, choice, expectedLabelsHash, font) {
  const result = { kind:'unknown', phase:'start', patch:'unknown', backup:'unknown' };
  try {
    const runtime = path.resolve(process.execPath);
    const root = path.dirname(runtime);
    if (!['check','apply','restore'].includes(mode) || process.platform !== 'win32' ||
        process.env.ELECTRON_RUN_AS_NODE !== '1' || process.env.ELECTRON_NO_ASAR !== '1' ||
        !process.env.LOCALAPPDATA || !matchesTarget(runtime, process.env.EE2JP_ROOT, process.env.EE2JP_EXE))
      throw issue('TOOL','EE2-JP.exe から操作してください。');
    if (mode !== 'check' && !/^[a-f0-9]{64}$/.test(expectedHash || ''))
      throw issue('CHANGED','事前の状態確認が必要です。');
    if (mode === 'apply' && (!['full', 'compact'].includes(choice) || !isFont(font) ||
        !/^[a-f0-9]{64}$/.test(expectedLabelsHash || '')))
      throw issue('CHANGED','通貨名の表示設定を再確認してください。');
    const answer = update({
      mode, root, expectedHash: mode==='check' ? null : expectedHash,
      compact: mode === 'apply' ? choice === 'compact' : undefined,
      font: mode === 'apply' ? font : undefined,
      expectedLabelsHash: mode === 'apply' ? expectedLabelsHash : undefined,
      backupDir: path.join(process.env.LOCALAPPDATA, 'EE2-JP-Backups'),
      readLabels: () => JSON.parse(fs.readFileSync(path.join(__dirname, '..', 'labels.json'), 'utf8').replace(/^\uFEFF/,'')),
      ensureClosed,
      report: fields => Object.assign(result,fields)
    });
    Object.assign(result,{kind:answer.outcome,version:answer.version,hash:answer.hash,phase:'done'});
    if (answer.outcome === 'applied')
      Object.assign(result,{patch:'on',backup:'verified',activeRelease:result.targetRelease,activeCompact:result.compact,activeFont:result.font});
    if (answer.outcome === 'restored')
      Object.assign(result,{patch:'off',backup:'verified',activeRelease:null,activeCompact:null,activeFont:null});
  } catch (error) {
    result.kind = classify(error,result.phase);
    result.reason = error.message;
    if (result.kind==='backup') result.backup='invalid';
  }
  return result;
}

if (require.main === module) {
  process.stdout.write(JSON.stringify(run(...process.argv.slice(2)))+'\n');
}
module.exports = { classify, matchesTarget };
