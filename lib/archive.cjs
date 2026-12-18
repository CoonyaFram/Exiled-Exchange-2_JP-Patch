'use strict';

const { createHash } = require('node:crypto');
const sha256 = bytes => createHash('sha256').update(bytes).digest('hex');

// Minimal read/replace for a Chromium Pickle ASAR header. No file paths from
// inside the archive are used as filesystem paths. Keep all other bodies intact.
function openArchive(bytes) {
  const start = 8 + bytes.readUInt32LE(4);
  const count = bytes.readUInt32LE(12);
  if (bytes.readUInt32LE(0) !== 4 || start > bytes.length ||
      start - count < 16 || start - count > 19 ||
      bytes.readUInt32LE(8) !== start - 12) {
    throw Error('この app.asar 形式には対応していません。');
  }

  const header = JSON.parse(bytes.toString('utf8', 16, 16 + count));
  const entries = new Map();
  function visit(dir, prefix) {
    for (const [name, entry] of Object.entries(dir.files)) {
      const nameInArchive = prefix + name;
      if (entry.files) visit(entry, nameInArchive + '/');
      else if (!entry.unpacked && !entry.link && entry.offset != null) {
        const n = Number(entry.offset);
        if (!Number.isSafeInteger(n) || n < 0 || !Number.isSafeInteger(entry.size) ||
            entry.size < 0 || start + n + entry.size > bytes.length) {
          throw Error('app.asar 内のファイル位置が不正です。');
        }
        entries.set(nameInArchive, entry);
      }
    }
  }
  visit(header, '');

  function read(name) {
    const entry = entries.get(name);
    if (!entry) throw Error('必要なファイルが見つかりません。 ' + name);
    const pos = start + Number(entry.offset);
    const body = bytes.subarray(pos, pos + entry.size);
    if (entry.integrity && (entry.integrity.algorithm !== 'SHA256' ||
        entry.integrity.hash !== sha256(body))) {
      throw Error('ファイルの検証に失敗しました。 ' + name);
    }
    return body;
  }

  function withIndex(html) {
    const original = read('index.html');
    const entry = entries.get('index.html');
    const offset = Number(entry.offset);
    const body = Buffer.from(html, 'utf8');
    const delta = body.length - original.length;
    const blocks = [];
    const blockSize = entry.integrity?.blockSize ?? 4194304;
    if (!Number.isSafeInteger(blockSize) || blockSize < 1) throw Error('ASAR blockSize');
    for (let i = 0; i < body.length; i += blockSize) {
      blocks.push(sha256(body.subarray(i, i + blockSize)));
    }

    // Work on a separate header so the input remains read-only.
    const updated = JSON.stringify(header, (key, value) => {
      if (value === entry) {
        return { ...value, size: body.length,
          integrity: { algorithm: 'SHA256', hash: sha256(body), blockSize, blocks } };
      }
      if (key === 'offset' && Number(value) >= offset + original.length)
        return String(Number(value) + delta);
      return value;
    });
    const json = Buffer.from(updated);
    const head = Buffer.alloc(16 + Math.ceil(json.length / 4) * 4);
    head.writeUInt32LE(4, 0);
    head.writeUInt32LE(head.length - 8, 4);
    head.writeUInt32LE(head.length - 12, 8);
    head.writeUInt32LE(json.length, 12);
    json.copy(head, 16);
    const pos = start + offset;
    const out = Buffer.concat([head, bytes.subarray(start, pos), body,
      bytes.subarray(pos + original.length)]);
    const check = openArchive(out);
    if (!check.read('index.html').equals(body) ||
        !check.read('package.json').equals(read('package.json'))) {
      throw Error('日本語版のパッケージを検証できませんでした。');
    }
    return out;
  }

  return { entries, read, withIndex };
}

module.exports = { openArchive, sha256 };
