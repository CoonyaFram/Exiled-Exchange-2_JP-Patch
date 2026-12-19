'use strict';

// This function is embedded in the local copy of index.html.
// Edit currency labels only in recognized EE2 controls. Do not change model
// values, event handlers, user input, or the price trend graph.
module.exports = function japanesePrices(names, short, bulk, customFont, compact) {
  const table = 'table.table-stripped';
  const before = new WeakMap();
  const lookup = (code, brief) => {
    const key = code.trim().toLowerCase();
    if (brief && Object.hasOwn(short, key)) return short[key];
    return Object.hasOwn(names, key) ? names[key] : code;
  };

  function useFont(el, enabled) {
    if (!customFont || !el || el.hasAttribute('data-ee2-jp-text') === enabled) return;
    if (enabled) el.style.setProperty('--ee2-jp-base', getComputedStyle(el).fontFamily);
    else el.style.removeProperty('--ee2-jp-base');
    el.toggleAttribute('data-ee2-jp-text', enabled);
  }

  function rewrite(node, format, styleParent = true) {
    if (node?.nodeType !== 3) return false;
    if (node.data === before.get(node)) return true;
    const shown = format(node.data);
    if (styleParent) useFont(node.parentElement, shown !== node.data);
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
    // Two currency names share the price column when a conversion is shown.
    return m[1] + lookup(m[2], compact || Boolean(conversion)) + conversion;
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
      // Only the price after the arrow should change typeface. Keep Vue's
      // original text node so a new quote can update it in place.
      const sibling = arrow.nextSibling;
      const wrapped = sibling?.nodeType === 1 && sibling.hasAttribute('data-ee2-jp-quote');
      const quote = wrapped ? sibling.firstChild : sibling;
      const changed = rewrite(quote, text => text.replace(
        /^(\s*\d[\d.,\s]*?\s+)([a-z][a-z_-]*)(\s*)$/i,
        (_, amount, code, tail) => amount + lookup(code, compact) + tail), false);
      if (customFont && changed && !wrapped) {
        const unit = document.createElement('span');
        unit.setAttribute('data-ee2-jp-quote', '');
        quote.before(unit);
        unit.appendChild(quote);
        useFont(unit, true);
      } else if (wrapped && !changed) {
        if (quote) sibling.replaceWith(quote);
        else sibling.remove();
      }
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

  // Vue slots may put empty text nodes and comment anchors around the label.
  // Replace just the matching text, keeping icons, listeners and child nodes.
  function labelText(el, labels) {
    if (!el) return false;
    let found = false;
    for (const node of el.childNodes) {
      if (node.nodeType !== 3) continue;
      const key = node.data.trim();
      if (!labels.has(key)) continue;
      rewrite(node, text => text.replace(key, () => labels.get(key)));
      // A built-in Japanese filter can already have the requested wording.
      useFont(el, true);
      found = true;
    }
    return found;
  }

  function translateRate(row) {
    if (row.childNodes.length !== 1) return;
    rewrite(row.firstChild, text => text.replace(
      /^(\s*0\.[1-9]\s+)div(\s*⇒\s*[\d.,]+\s+)(ex|c)(\s*)$/i,
      (_, qty, rate, code, tail) => qty + short.div + rate + short[code.toLowerCase()] + tail));
  }

  // ItemQuickPrice's text mode is used for related items, anointment
  // ingredients, and starred searches. Its icon mode and PriceTrend stay intact.
  const quickUnits = new Map([
    ['exalted', bulk.exalt], ['exalt', bulk.exalt], ['ex', short.ex],
    ['chaos', bulk.chaos], ['c', short.c], ['div', short.div], ['divine', bulk.div]
  ]);
  function translateQuick(box) {
    if (box.parentElement.matches('.flex-1.justify-center')) return;
    const unit = box.lastElementChild;
    if (!unit?.matches('span') || !unit.previousElementSibling?.matches('span') ||
        unit.childNodes.length !== 1) return;
    const price = unit.previousElementSibling.textContent;
    if (!/\d/.test(price)) return;
    const changed = rewrite(unit.firstChild, text => text.replace(
      /^(\u00a0)([a-z]+)(\s*)$/i,
      (_, gap, code, tail) => gap + (quickUnits.get(code.toLowerCase()) ?? code) + tail));
    box.toggleAttribute('data-ee2-jp-quick', changed);
  }

  const exName = compact ? bulk.exalt : names.exalted;
  const chaosName = compact ? bulk.chaos : names.chaos;
  const divineName = compact ? bulk.div : names.divine;
  const pair = bulk.exalt + '・' + bulk.div;
  const filters = new Map([
    ['高貴のオーブ', exName], ['高貴なオーブ', exName], ['Exalted Orbs', exName],
    ['混沌のオーブ', chaosName], ['カオスオーブ', chaosName], ['Chaos Orb', chaosName],
    ['神のオーブ', divineName], ['Divine Orb', divineName],
    ['高貴と神のオーブ', exName + '・' + divineName], ['Ex/Div Orbs', pair]
  ]);
  function translateFilters(column) {
    // Currency buttons come after the "any currency" radio. Earlier buttons
    // include league names and must not be treated as currency strings.
    for (const button of column.querySelectorAll(':scope > button.mt-3 ~ button')) {
      if (labelText(button, filters)) button.setAttribute('data-ee2-jp-filter', '');
    }
  }

  const alertLabels = new Map([
    ['Mostly non-standard currency:', '一般的でない通貨での出品が多くあります']
  ]);
  const filterButton = new Map([['Filter by Exalt/Divine', pair + 'で絞り込む']]);
  function translateWarning(panel) {
    const button = panel.querySelector(':scope > .pl-2 > button.btn');
    if (!button?.querySelector('i.fa-history')) return;
    const message = labelText(panel.querySelector(':scope > .mt-1'), alertLabels);
    if (labelText(button, filterButton) || message) panel.setAttribute('data-ee2-jp-warning', '');
  }

  const volumeTitle = '1時間あたりの取引量';
  const settingTitles = new Map([
    ['Primary base currency:', '基準通貨'],
    ['Show Currency Exchange volume per hour:', volumeTitle]
  ]);
  const volumeOptions = new Map([
    ['None', '非表示'], ['Currency / Hour', '通貨'], ['Items / Hour', 'アイテム'], ['Both', '両方']
  ]);
  function translateSettings(group) {
    const title = group.querySelector(':scope > .mb-1.flex-1');
    if (!title) return;
    labelText(title, settingTitles);
    if (title.textContent.trim() !== volumeTitle) return;
    const choices = title.nextElementSibling;
    if (!choices?.matches('.flex')) return;
    choices.setAttribute('data-ee2-jp-volume', '');
    for (const button of choices.querySelectorAll(':scope > button')) labelText(button, volumeOptions);
  }

  function translateTip(box) {
    const title = box.firstElementChild, body = box.lastElementChild;
    if (!title?.matches('.border-b') || !/(?:^|\D)17\s*$/.test(title.textContent) ||
        body.childNodes.length !== 1) return;
    rewrite(body.firstChild, text => text.includes('Exalted only') && text.includes('Online filter')
      ? 'オンラインフィルターでは、「' + exName + 'のみ」や「オフライン & オンライン」などの条件を選べます。'
      : text);
  }

  const rules = [
    ['tr', translateRow],
    ['.mt-auto.w-full.border-dashed', translateTip],
    ['.border-dashed', translateStack],
    // The bulk header also uses div.pl-1. Outside the rate popup its text
    // updates must reach the enclosing tr, including after results arrive.
    ['.tippy-content div.pl-1', translateRate],
    ['.flex.items-center.gap-x-1 > div.overflow-hidden.whitespace-nowrap', translateQuick],
    ['.flex.gap-x-8 > .flex-col.gap-y-1:last-child', translateFilters],
    ['.rounded.border-2 > .flex.leading-none', translateWarning],
    ['.max-w-md.p-2 > div.mb-4', translateSettings]
  ];
  const targets = rules.map(([selector]) => selector).join(',');
  function translate(el) {
    for (const [selector, update] of rules) {
      if (el.matches(selector)) return update(el);
    }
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
        if (child.childElementCount) child.querySelectorAll(targets).forEach(r => pending.add(r));
      }
    }
    for (const el of pending) if (el.isConnected) translate(el);
  });
  observer.observe(document.body, { subtree: true, childList: true, characterData: true });
  document.querySelectorAll(targets).forEach(translate);
};
