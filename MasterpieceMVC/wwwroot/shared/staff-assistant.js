/* The Rafiq assistant of the admin and specialist pages (AssistantController).
   The server answers from the database. A card is an action it prepared: nothing happens until the person
   confirms it here, and it is then posted to the same action the normal page uses. */
(() => {
  'use strict';
  if (window.top !== window) return;
  const role = document.currentScript.dataset.role, server = window.RafiqServerData || {};
  const ar = () => document.documentElement.lang === 'ar';
  const t = (en, arText) => (ar() ? arText : en);
  const READY = role === 'admin' ? [
    ['overview', 'What needs my attention?', 'شو بيستناني؟'], ['tickets', 'Open support requests', 'طلبات الدعم المفتوحة'],
    ['payouts', 'Transfers due', 'التحويلات المستحقة'], ['refunds', 'Refunds due', 'الاسترجاعات المستحقة'], ['revenue', 'Revenue this month', 'إيرادات هالشهر']
  ] : [
    ['today', 'My appointments today', 'مواعيدي اليوم'], ['requests', 'Requests waiting for me', 'الطلبات اللي بتستناني'],
    ['unanswered', 'Messages to answer', 'رسائل بدها رد'], ['reports_due', 'Reports to write', 'تقارير لازم أكتبها'], ['earnings', 'My earnings', 'أرباحي']
  ];

  function el(tag, cls, text) {
    const n = document.createElement(tag);
    if (cls) n.className = cls;
    if (text != null) n.textContent = text;
    if (tag === 'button') n.type = 'button';
    return n;
  }
  async function post(path, fields) {
    const r = await fetch(path, { method: 'POST', credentials: 'same-origin', body: new URLSearchParams({ __RequestVerificationToken: server.token || '', ...fields }) });
    const text = await r.text();
    if (!r.ok) throw new Error(text && text.length < 300 && !text.startsWith('{') ? text : t('This did not work. Reload the page and try again.', 'ما زبطت. حدّثوا الصفحة وجرّبوا مرة ثانية.'));
    if (r.redirected || /^\s*</.test(text)) throw new Error(t('Your session ended. Sign in again.', 'انتهت الجلسة. سجّلوا الدخول مرة ثانية.'));
    return text;
  }

  // ---------- the window ----------
  const root = el('div', 'sa'); root.setAttribute('data-no-translate', '');
  const open = el('button', 'sa-open');
  open.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 5.5h14a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2h-7l-4.5 3.2v-3.2H5a2 2 0 0 1-2-2v-8a2 2 0 0 1 2-2Z"/><path d="M8 10h8M8 13.2h5"/></svg><span></span>';
  const panel = el('section', 'sa-panel'); panel.hidden = true; panel.setAttribute('role', 'dialog');
  const head = el('header', 'sa-head'), title = el('strong'), clear = el('button', 'sa-clear'), close = el('button', 'sa-close', '×');
  head.append(title, clear, close);
  const log = el('div', 'sa-log'); log.setAttribute('aria-live', 'polite');
  const ready = el('div', 'sa-ready');
  const form = el('form', 'sa-form'), input = el('input'), send = el('button', 'sa-send');
  input.maxLength = 1000; input.autocomplete = 'off'; send.type = 'submit';
  send.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 19V5M6 11l6-6 6 6"/></svg>';
  form.append(input, send);
  const note = el('p', 'sa-note');
  panel.append(head, log, ready, form, note);
  root.append(open, panel);
  document.body.append(root);

  let busy = false, loaded = false;
  const bottom = () => { log.scrollTop = log.scrollHeight; };
  function bubble(sender, text) {
    const b = el('div', 'sa-msg ' + (sender === 'user' ? 'is-user' : 'is-ai'), text);
    b.dir = 'auto'; log.append(b); bottom();
    return b;
  }
  function welcome() {
    log.querySelector('.sa-hello')?.remove();
    if (log.children.length) return;
    bubble('ai', role === 'admin'
      ? t('Hi! Ask me about the platform, or ask me to do something, for example: “record the transfer to Dr. Lina”.', 'أهلًا! اسألوني عن المنصة، أو اطلبوا مني أعمل إشي، مثلًا: «سجّل التحويل للدكتورة لينا».')
      : t('Hi! Ask me about your work, or ask me to do something, for example: “accept Sami’s request”.', 'أهلًا! اسألوني عن شغلكم، أو اطلبوا مني أعمل إشي، مثلًا: «اقبل طلب سامي».')).classList.add('sa-hello');
  }
  function labels() {
    const name = t('Rafiq assistant', 'مساعد رفيق');
    open.querySelector('span').textContent = title.textContent = name;
    open.setAttribute('aria-label', name); panel.setAttribute('aria-label', name);
    clear.textContent = t('Clear', 'مسح'); close.setAttribute('aria-label', t('Close', 'إغلاق'));
    input.placeholder = t('Ask or request something…', 'اسألوا أو اطلبوا إشي…'); input.setAttribute('aria-label', input.placeholder);
    send.setAttribute('aria-label', t('Send', 'إرسال'));
    note.textContent = t('Nothing changes until you confirm it.', 'ما بيتغيّر إشي إلا بعد تأكيدكم.');
    ready.replaceChildren(...READY.map(([intent, en, arText]) => {
      const b = el('button', '', t(en, arText));
      b.addEventListener('click', () => ask(b.textContent, intent));
      return b;
    }));
    if (loaded) welcome();
  }

  // ---------- asking ----------
  async function ask(question, intent) {
    if (busy || !question.trim()) return;
    busy = true; send.disabled = true;
    bubble('user', question);
    const wait = bubble('ai', ''); wait.classList.add('is-wait'); wait.innerHTML = '<i></i><i></i><i></i>';
    try {
      const a = JSON.parse(await post('/assistant/ask', { question, intent: intent || '', lang: ar() ? 'ar' : 'en' }));
      wait.remove(); bubble('ai', a.text);
      (a.cards || []).forEach(c => log.append(card(c)));
      if (a.links?.length) {
        const row = el('div', 'sa-links');
        a.links.forEach(l => { const x = el('a', '', l.label); x.href = l.href; row.append(x); });
        log.append(row);
      }
    } catch (e) { wait.remove(); bubble('ai', e.message).classList.add('is-error'); }
    busy = false; send.disabled = false; bottom();
  }

  // ---------- a card: choose, then confirm ----------
  function card(c) {
    const box = el('article', 'sa-card'); box.dir = 'auto';
    const buttons = el('div', 'sa-actions');
    box.append(el('strong', '', c.title), el('p', '', c.detail), buttons);
    c.actions.forEach(a => {
      const b = el('button', a.danger ? 'is-danger' : '', a.label);
      b.addEventListener('click', () => confirmStep(box, buttons, a));
      buttons.append(b);
    });
    return box;
  }
  function confirmStep(box, buttons, a) {
    const step = el('form', 'sa-confirm'); let field;
    if (a.input) {
      const label = el('label', '', a.input.label);
      field = el('textarea'); field.rows = 2; field.maxLength = a.input.field ? 4000 : 500; field.value = a.input.value || '';
      label.append(field); step.append(label);
    } else step.append(el('p', '', t('Are you sure?', 'متأكدين؟')));
    const error = el('p', 'sa-error'); error.setAttribute('role', 'alert');
    const row = el('div', 'sa-actions'), yes = el('button', a.danger ? 'is-danger' : 'is-yes', t('Confirm: ', 'تأكيد: ') + a.label), no = el('button', '', t('Back', 'رجوع'));
    yes.type = 'submit'; row.append(yes, no); step.append(error, row);
    buttons.hidden = true; box.append(step); (field || yes).focus(); bottom();
    no.addEventListener('click', () => { step.remove(); buttons.hidden = false; });
    step.addEventListener('submit', async e => {
      e.preventDefault();
      const value = field ? field.value.trim() : '';
      if (field && value.length < a.input.min) { error.textContent = a.input.label; field.focus(); return; }
      const fields = { ...a.fields };
      if (field && a.input.field) fields[a.input.field] = value;
      if (field && a.input.json && value) {
        const data = JSON.parse(fields.json), path = a.input.json.split('.'), last = path.pop();
        path.reduce((o, k) => (o[k] ??= {}), data)[last] = value;
        fields.json = JSON.stringify(data);
      }
      yes.disabled = no.disabled = true; error.textContent = '';
      try {
        await post(a.path, fields);
        step.remove(); buttons.remove();
        const done = el('p', 'sa-done', '✓ ' + a.done), again = el('button', 'sa-reload', t('Refresh the page to see it', 'حدّثوا الصفحة لتشوفوها'));
        again.addEventListener('click', () => { try { sessionStorage.setItem('rafiqAssistantOpen', '1'); } catch { } location.reload(); });
        box.append(done, again);
        post('/assistant/note', { text: '✓ ' + a.done }).catch(() => { });
      } catch (x) { error.textContent = x.message; yes.disabled = no.disabled = false; }
      bottom();
    });
  }

  // ---------- open, close, history ----------
  async function show() {
    panel.hidden = false; open.hidden = true;
    if (!loaded) {
      loaded = true;
      try {
        const r = await fetch('/assistant/history', { credentials: 'same-origin' });
        if (r.ok && !r.redirected) (await r.json()).forEach(m => bubble(m.sender, m.text));
      } catch { /* the chat still works without its history */ }
      welcome();
    }
    bottom(); input.focus();
  }
  function hide() { panel.hidden = true; open.hidden = false; open.focus(); }
  open.addEventListener('click', show);
  close.addEventListener('click', hide);
  panel.addEventListener('keydown', e => { e.stopPropagation(); if (e.key === 'Escape') hide(); });
  form.addEventListener('submit', e => { e.preventDefault(); if (busy) return; const q = input.value; input.value = ''; ask(q); });
  clear.addEventListener('click', async () => {
    if (busy) return;
    try { await post('/assistant/clear', {}); log.replaceChildren(); welcome(); } catch (e) { bubble('ai', e.message).classList.add('is-error'); }
  });
  new MutationObserver(labels).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  labels();
  try { if (sessionStorage.getItem('rafiqAssistantOpen')) { sessionStorage.removeItem('rafiqAssistantOpen'); show(); } } catch { }
})();
