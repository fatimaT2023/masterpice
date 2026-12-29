// The calendar (and the list of times) of every date and time field, loaded by Views/Shared/_Layout.cshtml.
// The field stays the browser's own <input type="date|time">: typing, the form and its checks work as before.
// Only the window that opens is ours, because the browser's own window cannot be styled. The look is in calendar.css.
(() => {
  'use strict';
  // An iPhone opens its own wheel on focus and a page cannot stop it, so it keeps it.
  if (CSS.supports('-webkit-touch-callout', 'none') || !HTMLElement.prototype.showPopover) return;

  const ar = () => document.documentElement.lang === 'ar', say = (en, arabic) => ar() ? arabic : en;
  const text = (date, how) => new Intl.DateTimeFormat(ar() ? 'ar-JO-u-nu-latn' : 'en-GB', how).format(date);
  const iso = d => `${String(d.getFullYear()).padStart(4, '0')}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  const day = value => /^\d{4}-\d\d-\d\d$/.test(value) ? new Date(value + 'T12:00:00') : null;
  const make = (tag, name, words) => { const e = document.createElement(tag); if (name) e.className = name; if (words != null) e.textContent = words; if (tag === 'button') e.type = 'button'; return e; };
  const isPicker = e => e instanceof HTMLInputElement && e.offsetParent && (e.type === 'date' || e.type === 'time') && !e.disabled && !e.readOnly;

  let box, field, shown, months = false; // the open window, its field, the day it stands on, choosing a month?

  function open(input, byKeyboard) {
    if (field !== input) {
      close();
      field = input; months = false;
      box = make('div', 'cal'); box.popover = 'manual'; box.setAttribute('role', 'dialog');
      box.setAttribute('aria-label', input.type === 'date' ? say('Choose a date', 'اختيار التاريخ') : say('Choose a time', 'اختيار الوقت'));
      // The window takes the colour of the page: blue, plum or green.
      const style = getComputedStyle(input), colour = style.getPropertyValue('--cp-rgb').trim() || style.getPropertyValue('--ob-rgb').trim();
      if (colour) box.style.setProperty('--cal-rgb', colour);
      // Everything outside an open <dialog> is asleep, so the window goes inside it.
      (input.closest('dialog[open]') || document.body).append(box);
      box.addEventListener('click', e => e.stopPropagation());
      box.addEventListener('keydown', keys);
      shown = day(input.value) || new Date(); shown = inside(shown);
      draw(); box.showPopover(); place();
      if (input.type === 'time') box.querySelector('.is-on,[data-near]')?.scrollIntoView({ block: 'center' });
    }
    if (byKeyboard) box.querySelector('[tabindex="0"]')?.focus();
  }
  function close(back) {
    if (!box) return;
    const input = field; box.remove(); box = field = null;
    if (back && input.isConnected) input.focus();
  }
  function choose(value) {
    const input = field; close(true);
    if (input.value === value) return;
    input.value = value;
    for (const type of ['input', 'change']) input.dispatchEvent(new Event(type, { bubbles: true }));
  }
  const inside = d => { const lo = day(field.min), hi = day(field.max); return hi && d > hi ? hi : lo && d < lo ? lo : d; };
  const allowed = value => (!field.min || value >= field.min) && (!field.max || value <= field.max);
  // The same day in another month; 31 becomes the last day of a shorter month.
  const month = (d, by) => { const last = new Date(d.getFullYear(), d.getMonth() + by + 1, 0, 12); return new Date(last.getFullYear(), last.getMonth(), Math.min(d.getDate(), last.getDate()), 12); };
  const go = (d, focus) => { shown = inside(d); draw(); place(); if (focus) box.querySelector('[tabindex="0"]')?.focus(); };

  function draw() { box.replaceChildren(...(field.type === 'time' ? times() : [head(), months ? monthGrid() : dayGrid(), foot()])); }

  function head() {
    const bar = make('div', 'cal-head'), step = months ? 12 : 1;
    const title = make('button', 'cal-title', months ? shown.getFullYear() : text(shown, { month: 'long', year: 'numeric' }));
    title.setAttribute('aria-expanded', months); title.setAttribute('aria-live', 'polite');
    title.onclick = () => { months = !months; draw(); place(); box.querySelector(months ? '[tabindex="0"]' : '.cal-title').focus(); };
    const arrow = (by, name) => {
      const b = make('button', 'cal-arrow ' + (by < 0 ? 'is-back' : 'is-next')), edge = month(shown, by * step); b.setAttribute('aria-label', name);
      const first = iso(new Date(edge.getFullYear(), months ? 0 : edge.getMonth(), 1, 12)), last = iso(new Date(edge.getFullYear(), months ? 12 : edge.getMonth() + 1, 0, 12));
      b.disabled = by < 0 ? !!field.min && last < field.min : !!field.max && first > field.max;
      b.onclick = () => { go(edge); box.querySelector(by < 0 ? '.is-back' : '.is-next').focus(); };
      return b;
    };
    bar.append(arrow(-1, months ? say('Previous year', 'السنة السابقة') : say('Previous month', 'الشهر السابق')), title, arrow(1, months ? say('Next year', 'السنة التالية') : say('Next month', 'الشهر التالي')));
    return bar;
  }
  function dayGrid() {
    const grid = make('div', 'cal-days'), first = new Date(shown.getFullYear(), shown.getMonth(), 1, 12), today = iso(new Date());
    for (let i = 0; i < 7; i++) { const name = make('span', 'cal-week', text(new Date(2023, 0, 1 + i, 12), { weekday: ar() ? 'narrow' : 'short' }).slice(0, 2)); name.setAttribute('aria-hidden', 'true'); grid.append(name); }
    const count = new Date(shown.getFullYear(), shown.getMonth() + 1, 0).getDate();
    for (let n = 1; n <= count; n++) {
      const d = new Date(shown.getFullYear(), shown.getMonth(), n, 12), value = iso(d), b = make('button', 'cal-day', n);
      if (n === 1) b.style.gridColumnStart = first.getDay() + 1;
      b.classList.toggle('is-today', value === today); b.classList.toggle('is-on', value === field.value);
      b.setAttribute('aria-label', text(d, { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })); b.setAttribute('aria-pressed', value === field.value);
      b.disabled = !allowed(value); b.tabIndex = n === shown.getDate() ? 0 : -1; b.onclick = () => choose(value);
      grid.append(b);
    }
    return grid;
  }
  function monthGrid() {
    const grid = make('div', 'cal-months'), on = field.value.slice(0, 7);
    for (let m = 0; m < 12; m++) {
      const d = new Date(shown.getFullYear(), m, 1, 12), key = iso(d).slice(0, 7), b = make('button', 'cal-month', text(d, { month: ar() ? 'long' : 'short' }));
      b.classList.toggle('is-on', key === on); b.tabIndex = m === shown.getMonth() ? 0 : -1;
      b.disabled = !!field.min && key < field.min.slice(0, 7) || !!field.max && key > field.max.slice(0, 7);
      b.onclick = () => { months = false; go(month(shown, m - shown.getMonth()), true); };
      grid.append(b);
    }
    return grid;
  }
  function foot() {
    const bar = make('div', 'cal-foot'), today = iso(new Date());
    const now = make('button', 'cal-link', say('Today', 'اليوم')); now.disabled = !allowed(today); now.onclick = () => choose(today); bar.append(now);
    if (!field.required && field.value) { const none = make('button', 'cal-link', say('Clear', 'مسح')); none.onclick = () => choose(''); bar.append(none); }
    return bar;
  }
  function times() {
    const grid = make('div', 'cal-times'), value = field.value.slice(0, 5), near = value ? value.slice(0, 3) + (value.slice(3) < '30' ? '00' : '30') : '09:00';
    for (let i = 0; i < 48; i++) {
      const at = String(i >> 1).padStart(2, '0') + (i % 2 ? ':30' : ':00'), b = make('button', 'cal-time', text(new Date('2026-01-01T' + at), { hour: 'numeric', minute: '2-digit', hour12: true }));
      b.classList.toggle('is-on', at === value); if (at === near) b.dataset.near = ''; b.tabIndex = at === near ? 0 : -1; b.disabled = !allowed(at); b.onclick = () => choose(at);
      grid.append(b);
    }
    return [grid];
  }

  function keys(e) {
    const rtl = document.documentElement.dir === 'rtl' || ar(), side = { ArrowLeft: rtl ? 1 : -1, ArrowRight: rtl ? -1 : 1 }[e.key], up = { ArrowUp: -1, ArrowDown: 1 }[e.key];
    if (e.key === 'Tab') { // stays in the window until Escape
      const all = [...box.querySelectorAll('button:not(:disabled)')].filter(b => b.tabIndex === 0), next = all.indexOf(document.activeElement) + (e.shiftKey ? -1 : 1);
      e.preventDefault(); return all[(next + all.length) % all.length]?.focus();
    }
    const cell = e.target.closest('.cal-day,.cal-month,.cal-time');
    if (!cell) return;
    const by = side ?? (up && up * (cell.matches('.cal-day') ? 7 : 3)), page = { PageUp: -1, PageDown: 1 }[e.key];
    if (!by && !page) return;
    e.preventDefault();
    if (cell.matches('.cal-time')) { const all = [...box.querySelectorAll('.cal-time')]; return all[all.indexOf(cell) + (by || page * 6)]?.focus(); }
    if (page) return go(month(shown, page * (months ? 12 : 1)), true);
    if (months) return go(month(shown, by), true);
    const next = new Date(shown); next.setDate(next.getDate() + by); go(next, true);
  }

  function place() {
    if (!field.isConnected) return close();
    const at = field.getBoundingClientRect(), w = box.offsetWidth, h = box.offsetHeight, gap = 8, rtl = getComputedStyle(field).direction === 'rtl';
    if (at.bottom < 0 || at.top > innerHeight) return close();
    const below = at.bottom + gap + h <= innerHeight, above = at.top - gap - h >= 0;
    box.style.left = Math.max(gap, Math.min(rtl ? at.right - w : at.left, document.documentElement.clientWidth - w - gap)) + 'px';
    box.style.top = (below ? at.bottom + gap : above ? at.top - gap - h : Math.max(gap, innerHeight - h - gap)) + 'px';
  }

  document.addEventListener('click', e => { if (isPicker(e.target)) { e.preventDefault(); open(e.target); } }, true);
  document.addEventListener('pointerdown', e => { if (box && e.target !== field && !box.contains(e.target)) close(); }, true);
  document.addEventListener('focusin', e => { if (box && e.target !== field && !box.contains(e.target)) close(); });
  document.addEventListener('keydown', e => {
    if (box && e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); return close(true); }
    if (isPicker(e.target) && (e.key === ' ' || e.key === 'F4' || e.altKey && e.key === 'ArrowDown')) { e.preventDefault(); open(e.target, true); }
  }, true);
  document.addEventListener('input', e => { if (box && e.target === field) { shown = inside(day(field.value) || shown); draw(); } });
  addEventListener('scroll', e => { if (box && !box.contains(e.target)) place(); }, true);
  addEventListener('resize', () => box && place());
})();
