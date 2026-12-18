'use strict';

// This function is embedded in the local copy of index.html.
// Only an existing price text node is edited. There is no network or EE2 API access.
module.exports = function japanesePrices(names, short, compact) {
  const table = 'table.table-stripped';
  const before = new WeakMap();
  const lookup = (code, brief) => {
    const key = code.trim().toLowerCase();
    if (brief && Object.hasOwn(short, key)) return short[key];
    return Object.hasOwn(names, key) ? names[key] : code;
  };

  function translate(row) {
    if (!row.closest(table) || !row.querySelector('.account-status')) return;
    const span = row.querySelector(':scope > td:first-child > span:first-child');
    if (!span || span.childNodes.length !== 1 || span.firstChild.nodeType !== 3) return;
    const node = span.firstChild;
    const text = node.data;
    if (text === before.get(node)) return;
    // "1 G. aug (0.3 ex)" -> quantity, trade tag, optional normalized amount and tag.
    const m = /^([0-9][0-9.,]*\s+)([^()]+?)(?:(\s+\([^()]*\s+)([a-z_-]+)(\)))?$/i.exec(text);
    if (!m) return;
    const main = lookup(m[2], compact);
    const conversion = m[3] ? m[3] + lookup(m[4], true) + m[5] : '';
    const shown = m[1] + main + conversion;
    if (shown !== text) {
      before.set(node, shown);
      node.data = shown;
      span.setAttribute('data-ee2-jp', '');
    } else if (span.hasAttribute('data-ee2-jp')) {
      span.removeAttribute('data-ee2-jp');
    }
  }

  // Vue may replace the whole table, insert a row or update just one text node.
  const observer = new MutationObserver(records => {
    const rows = new Set();
    for (const change of records) {
      const target = change.target.nodeType === 1 ? change.target : change.target.parentElement;
      const row = target?.closest('tr');
      if (row) rows.add(row);
      for (const child of change.addedNodes) {
        if (child.nodeType !== 1) continue;
        if (child.matches('tr')) rows.add(child);
        else if (!row) child.querySelectorAll('tr').forEach(r => rows.add(r));
      }
    }
    for (const row of rows) {
      if (row.isConnected) translate(row);
    }
  });
  observer.observe(document.body, { subtree: true, childList: true, characterData: true });
  document.querySelectorAll(table + ' tbody tr').forEach(translate);
};
