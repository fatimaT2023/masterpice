/* Health page: the header, and the height/weight and doctor-notes cards beside the vaccines.
   Values are shown as the family entered them; nothing is interpreted. */
(() => {
  'use strict';
  const K = window.RafiqServicesKit, { p, el } = K, ar = () => K.lang() === 'ar', say = (en, arabic) => ar() ? arabic : en;
  const date = value => new Date(String(value).length === 10 ? value + 'T12:00:00' : value).toLocaleDateString(ar() ? 'ar-JO-u-nu-latn' : 'en-GB', { day: 'numeric', month: 'long', year: 'numeric' });
  const short = value => new Date(value + 'T12:00:00').toLocaleDateString(ar() ? 'ar-JO-u-nu-latn' : 'en-GB', { day: 'numeric', month: 'short' });
  const has = v => v != null && v !== '';
  const demo = () => { const b = el('span', 'hp-demo', say('Demo example', 'مثال تجريبي')); b.dataset.noTranslate = ''; return b; };
  let state = null;
  const read = type => { try { return window.RafiqHealthRecords.read(type, state.child.id).filter(r => !r._deletedAt).sort((a, b) => String(b.date).localeCompare(String(a.date))); } catch { return []; } };
  const button = (cls, text, click) => { const b = el('button', cls, text); b.type = 'button'; b.onclick = click; return b; };

  function card(icon, title, addText, type) {
    const box = el('section', 'cr-card hp-side-card'), head = el('header'), h = el('h2', '', title);
    head.append(K.icon(icon, 'hp-icon', 21), h); box.append(head);
    const actions = el('div', 'hp-actions');
    actions.append(button('screen-flow-secondary', addText, () => window.RafiqHealthJournal.open(type)));
    return { box, actions };
  }
  function growth() {
    const rows = read('growth'), { box, actions } = card('ruler', say('Height and weight', 'الطول والوزن'), say('Add a measurement', 'أضيفوا قياس'), 'growth');
    if (!rows.length) box.append(el('p', 'hp-hint', say('Copy the numbers from your last visit to the doctor.', 'انقلوا الأرقام من آخر زيارة للطبيب.')));
    else {
      const values = el('dl', 'hp-values');
      for (const [key, label, unit] of [['height', say('Height', 'الطول'), say('cm', 'سم')], ['weight', say('Weight', 'الوزن'), say('kg', 'كغ')]]) {
        const withValue = rows.filter(r => has(r[key])), last = withValue[0]; if (!last) continue;
        const change = withValue[1] ? Math.round((last[key] - withValue[1][key]) * 100) / 100 : 0, item = el('div'), value = el('dd', '', last[key] + ' ');
        value.append(el('small', '', unit)); item.append(el('dt', '', label), value);
        if (change > 0) item.append(el('dd', 'hp-change', '\u200e+' + change + ' ' + unit + say(' since ', ' من ') + short(withValue[1].date)));
        values.append(item);
      }
      box.append(values, el('p', 'hp-hint', say('Measured on ', 'انقاس بتاريخ ') + date(rows[0].date)));
      if (rows.some(r => r.isDemo)) box.append(demo());
    }
    box.append(actions); return box;
  }
  function notes() {
    const rows = read('note'), { box, actions } = card('note', say('Doctor visits and notes', 'زيارات الطبيب والملاحظات'), say('Add a note', 'أضيفوا ملاحظة'), 'note');
    if (!rows.length) box.append(el('p', 'hp-hint', say('What the doctor said, a medicine, or a question for the next visit.', 'شو حكى الطبيب، دوا، أو سؤال للزيارة الجاي.')));
    else {
      const list = el('ul', 'hp-notes');
      for (const row of rows.slice(0, 2)) {
        const li = el('li'), open = button('', '', () => window.RafiqHealthJournal.open('note', row)), title = el('strong', '', row.title || say('Health note', 'ملاحظة صحية'));
        title.dataset.userContent = ''; open.append(title, el('span', '', date(row.date))); li.append(open); if (row.isDemo) li.append(demo()); list.append(li);
      }
      box.append(list);
    }
    box.append(actions); return box;
  }
  function render() {
    if (!state) return;
    const name = state.child.name || say('Your child', 'طفلكم'), title = document.getElementById('healthHeading'), side = document.getElementById('healthSide');
    title.textContent = say(name + '’s health', 'صحة ' + name);
    document.title = title.textContent + ' | ' + say('RAFIQ', 'رفيق');
    side.replaceChildren(growth(), notes());
    window.RafiqJordanVaccines?.render?.();
  }
  function decorate(article, record) { if (record?.isDemo) article.querySelector('h3')?.after(demo()); }
  function mount(child, rerender) { state = { child, rerender }; render(); K.onLang(() => { render(); state.rerender?.(); }); }
  window.RafiqHealthView = { mount, refresh: render, decorate, date };
})();
