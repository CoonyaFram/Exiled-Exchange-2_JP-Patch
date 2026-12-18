'use strict';

// This function is embedded in the local copy of index.html.
// Edit the displayed currency text only. There is no network or EE2 API access.
module.exports = function japanesePrices(names, short, bulk, compact) {
  const table = 'table.table-stripped';
  const before = new WeakMap();
  const lookup = (code, brief) => {
    const key = code.trim().toLowerCase();
    if (brief && Object.hasOwn(short, key)) return short[key];
    return Object.hasOwn(names, key) ? names[key] : code;
  };

  function rewrite(node, format) {
    if (node?.nodeType !== 3) return false;
    if (node.data === before.get(node)) return true;
    const shown = format(node.data);
    if (shown === node.data) return false;
    before.set(node, shown);
    node.data = shown;
    return true;
  }

  function listingPrice(text) {
    // "1 G. aug (0.3 ex)" -> quantity, trade tag, optional normalized amount and tag.
    const m = /^([0-9][0-9.,]*\s+)([^()]+?)(?:(\s+\([^()]*\s+)([a-z_-]+)(\)))?$/i.exec(text);
    if (!m) return text;
    const conversion = m[3] ? m[3] + lookup(m[4], true) + m[5] : '';
    return m[1] + lookup(m[2], compact) + conversion;
  }

  function translateRow(row) {
    if (!row.closest(table)) return;
    // The bulk header stays abbreviated even when stack values use full names.
    const ratio = row.querySelector(':scope > th.trade-table-heading:nth-child(2) > div.flex');
    if (ratio && ratio.children.length === 3 && ratio.children[1].textContent.trim() === '/') {
      const label = ratio.firstElementChild;
      if (label.matches('span') && label.childNodes.length === 1)
        ratio.toggleAttribute('data-ee2-jp-ratio', rewrite(label.firstChild, code => {
          const key = code.trim().toLowerCase();
          return Object.hasOwn(bulk, key) ? bulk[key] : code;
        }));
      return;
    }
    const span = row.querySelector(':scope > td:first-child > span:first-child');
    if (!span || span.childNodes.length !== 1 || !row.querySelector('.account-status')) return;
    span.toggleAttribute('data-ee2-jp', rewrite(span.firstChild, listingPrice));
  }

  function translateStack(box) {
    // StackValue renders two independent quotes. Preserve the exact amount,
    // including the hair spaces around a decimal point in EE2.
    for (const arrow of box.querySelectorAll(':scope > div.flex.leading-none > div > i.fa-arrow-right')) {
      const cell = arrow.parentElement;
      if (cell.querySelector(':scope > span.font-sans')?.textContent.trim() !== '×') continue;
      const changed = rewrite(arrow.nextSibling, text => text.replace(
        /^(\s*\d[\d.,\s]*?\s+)([a-z][a-z_-]*)(\s*)$/i,
        (_, amount, code, tail) => amount + lookup(code, compact) + tail));
      cell.toggleAttribute('data-ee2-jp-stack', changed);
      const line = cell.querySelector(':scope > br[data-ee2-jp-line]');
      if (changed && !line) {
        const br = document.createElement('br');
        br.setAttribute('data-ee2-jp-line', '');
        arrow.before(br);
      } else if (!changed && line) {
        line.remove();
      }
    }
  }

  const targets = 'tr, .border-dashed';
  function translate(el) {
    if (el.matches('tr')) translateRow(el);
    else translateStack(el);
  }

  // Vue may replace a table, insert a row or update a single price in place.
  const observer = new MutationObserver(records => {
    const pending = new Set();
    for (const change of records) {
      const target = change.target.nodeType === 1 ? change.target : change.target.parentElement;
      const section = target?.closest(targets);
      if (section) pending.add(section);
      for (const child of change.addedNodes) {
        if (child.nodeType !== 1) continue;
        if (child.matches(targets)) pending.add(child);
        else if (!section) child.querySelectorAll(targets).forEach(r => pending.add(r));
      }
    }
    for (const el of pending) if (el.isConnected) translate(el);
  });
  observer.observe(document.body, { subtree: true, childList: true, characterData: true });
  document.querySelectorAll(targets).forEach(translate);
};
