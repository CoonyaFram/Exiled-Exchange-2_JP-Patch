'use strict';

const japanesePrices = require('./display.cjs');
const { openArchive } = require('./archive.cjs');
const release = require('./release.json');

// Keep the existing script tag intact for older readers. The release marker
// is part of the verified archive and does not change with the install date.
if (!/^\d+\.\d+\.\d+$/.test(release.version) || !/^\d{4}-\d{2}-\d{2}$/.test(release.published))
  throw Error('パッチのバージョン情報が不正です。');

function dictionary(items, options) {
  if (typeof options?.compact !== 'boolean') {
    throw Error('labels.json の compact には true または false を指定してください。');
  }
  const names = Object.create(null);
  const short = Object.create(null);
  for (const line of items.split(/\r?\n/)) {
    if (!line.trim()) continue;
    const { name, tradeTag } = JSON.parse(line);
    if (typeof name === 'string' && typeof tradeTag === 'string')
      names[tradeTag.toLowerCase()] ??= name;
  }
  for (const key of ['transmute', 'aug', 'regal', 'exalted', 'chaos', 'divine']) {
    if (!names[key]) throw Error('日本語辞書で通貨が見つかりません。 ' + key);
  }

  function merge(to, from) {
    if (!from || typeof from !== 'object' || Array.isArray(from)) throw Error('labels.json の形式が不正です。');
    for (const [key, value] of Object.entries(from)) {
      if (!/^[a-z0-9][a-z0-9._ -]*$/i.test(key) ||
          typeof value !== 'string' || !value.trim() || value.length > 80)
        throw Error('labels.json の指定を確認してください。 ' + key);
      to[key.toLowerCase()] = value;
    }
  }
  merge(names, options.names);
  merge(short, options.short);
  // TradeBulk uses abbreviations in either mode. Keep the column narrow even
  // for an older labels.json without an entry for one of these currencies.
  const bulk = {
    exalt: short.exalt ?? short.exalted ?? '高貴',
    chaos: short.chaos ?? 'カオス',
    div: short.div ?? short.divine ?? '神'
  };
  // Never fall back to a full item name for a rate-table abbreviation.
  short.ex ??= short.exalted ?? bulk.exalt;
  short.c ??= bulk.chaos;
  short.div ??= bulk.div;
  names['no price'] ??= '価格なし';
  const aliases = { ex: 'exalted', exalt: 'exalted', c: 'chaos', div: 'divine' };
  const tiers = { transmute: 'orb-of-transmutation', aug: 'orb-of-augmentation',
                  regal: 'regal-orb', chaos: 'chaos-orb', exalted: 'exalted-orb' };
  for (const [base, suffix] of Object.entries(tiers)) {
    for (const [prefix, tier, ja] of [['g.', 'greater-', '上級'], ['p.', 'perfect-', '完全']]) {
      const key = tier + suffix;
      if (!names[key]) continue;
      if (short[base]) short[key] ??= short[base] + '（' + ja + '）';
      aliases[prefix + ' ' + base] = key;
    }
  }
  for (const [alias, original] of Object.entries(aliases)) {
    names[alias] ??= names[original];
    short[alias] ??= short[original] ?? names[alias];
  }
  return { names, short, bulk, compact: options.compact };
}

// Use only installed faces. Keep Latin, numbers and punctuation in EE2's font.
const defaultFont = 'yu-gothic-ui';
const faces = {
  original: null,
  'yu-gothic-ui': ['Yu Gothic UI Semibold', 'YuGothicUI-Semibold'],
  'yu-demibold': ['Yu Mincho Demibold', 'YuMincho-Demibold'],
  'yu-regular': ['Yu Mincho Regular', 'YuMincho-Regular'],
  'biz-udp': ['BIZ UDPMincho Medium', 'BIZ-UDPMincho-Medium'],
  'ms-pmincho': ['MS PMincho', 'MS-PMincho']
};
const isFont = id => typeof id === 'string' && Object.hasOwn(faces, id);
function fontRules(id) {
  if (!isFont(id)) throw Object.assign(Error('日本語フォントを選び直してください。'), {code: 'TOOL'});
  if (id === 'original') return '';
  const sources = faces[id].map(name => 'local("' + name + '")').join(',');
  return '@font-face{font-family:EE2JP;src:' + sources + ';font-weight:100 900;' +
    'unicode-range:U+3000-30FF,U+31F0-31FF,U+3400-4DBF,U+4E00-9FFF,U+F900-FAFF,U+FF66-FF9F}\n' +
    '[data-ee2-jp-text]{font-family:EE2JP,var(--ee2-jp-base)!important}\n';
}

// Only the local preview uses these bytes. Missing or changed assets must
// not stop an otherwise compatible installation from being localized.
function priceTypeface(pack) {
  for (const [path, entry] of pack.entries) {
    if (!/^assets\/Fontin-SmallCaps(?:-Hinted)?(?:-[\w-]+)?\.ttf$/i.test(path) ||
        entry.size < 12 || entry.size > 256 * 1024) continue;
    const face = pack.read(path);
    if (face.readUInt32BE(0) === 0x00010000) return face.toString('base64');
  }
  return null;
}

function localize(bytes, options, font = defaultFont) {
  const pack = openArchive(bytes);
  const text = file => pack.read(file).toString('utf8');
  const pkg = JSON.parse(text('package.json'));
  if (pkg.name !== 'exiled-exchange-2') throw Error('Exiled Exchange 2 のパッケージを指定してください。');
  const html = text('index.html');
  // Only patch recognized price controls. Leave the built-in updater alone.
  const markers = new Set(['table-stripped', 'account-status', '.priceCurrency', '.normalizedPriceCurrency',
    'trade-table-heading', 'xchgExalted', 'trade_result.you_have', 'trade_result.stack',
    'xchgRateCurrency', 'currency_only_exalted', 'filter_exalt_divine', 'currencyText']);
  for (const name of pack.entries.keys()) {
    if (!/^assets\/.*\.js$/.test(name)) continue;
    const script = text(name);
    for (const marker of markers) if (script.includes(marker)) markers.delete(marker);
    if (markers.size === 0) break;
  }
  if (markers.size || !html.includes('id="app"') ||
      (html.match(/<\/body>/gi) ?? []).length !== 1 || html.includes('data-ee2-jp') ||
      /content-security-policy/i.test(html)) {
    throw Error('EE2 v' + pkg.version + ' の画面構成には未対応です。書き込みは行いません。');
  }

  const data = dictionary(text('data/ja/items.ndjson'), options);
  // Values in the editable JSON are plain text, even if they contain HTML characters.
  const fontCss = fontRules(font);
  // Keep compact last for earlier versions that read the current display mode.
  const args = JSON.stringify([data.names, data.short, data.bulk, !!fontCss, data.compact])
    .replace(/</g, '\\u003c').replace(/>/g, '\\u003e').replace(/&/g, '\\u0026');
  const extra = '<style data-ee2-jp-font="' + font + '">\n' + fontCss +
    'table.table-stripped:has(span[data-ee2-jp])>thead>tr>th.w-full{width:auto}\n' +
    'table.table-stripped:has(span[data-ee2-jp])>tbody>tr>td:first-child{white-space:normal;word-break:keep-all;text-wrap:pretty;overflow-wrap:anywhere}\n' +
    '[data-ee2-jp-ratio]{justify-content:center;align-items:center}\n' +
    '[data-ee2-jp-ratio]>span:first-child{flex:none;width:max-content;min-width:2rem;max-width:8em;white-space:normal;word-break:keep-all;overflow-wrap:break-word}\n' +
    'table.table-stripped:has([data-ee2-jp-ratio])>tbody>tr>td:nth-child(2){text-align:right;padding-right:.5rem}\n' +
    'table.table-stripped:has([data-ee2-jp-ratio])>tbody>tr>td:nth-child(2)>span:last-child{text-align:left}\n' +
    '[data-ee2-jp-stack]{line-height:1.5;word-break:keep-all;overflow-wrap:anywhere}\n' +
    '[data-ee2-jp-stack]:first-child{width:54%}[data-ee2-jp-stack]:nth-child(2){width:46%}[data-ee2-jp-stack]:only-child{width:100%}\n' +
    '[data-ee2-jp-stack]>i.fa-arrow-right{padding-left:0}\n' +
    '[data-ee2-jp-warning]{flex-wrap:wrap;align-items:center;row-gap:.375rem;line-height:1.5}\n' +
    '[data-ee2-jp-warning]>div:last-child{margin-left:auto}\n' +
    '[data-ee2-jp-filter]{word-break:keep-all;overflow-wrap:anywhere;text-wrap:balance}\n' +
    '[data-ee2-jp-quick]{overflow:visible;white-space:normal;overflow-wrap:anywhere;word-break:keep-all}\n' +
    '[data-ee2-jp-volume]{flex-wrap:wrap;row-gap:.25rem}\n' +
    '</style>\n' +
    '<!-- EE2-JP v' + release.version + ' ' + release.published + ' -->\n' +
    '<script data-ee2-jp>(' + japanesePrices.toString() + ')(...' + args + ');</script>\n';
  const localized = html.replace(/<\/body>/i, tag => extra + tag);
  return { version: pkg.version, bytes: pack.withIndex(localized), data, priceTypeface: priceTypeface(pack) };
}

module.exports = { localize, dictionary, isFont, defaultFont };
