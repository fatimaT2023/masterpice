/* Growth journal: write what you noticed, read it back by date, add what happened next,
   and choose notes to take to a specialist. Nothing is shared until a booking is confirmed. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const get = id => document.getElementById(id), api = window.RafiqSetup, K = window.RafiqServicesKit, { el } = K, view = window.RafiqGrowthView;
  const say = (en, arabic) => K.lang() === 'ar' ? arabic : en, FIRST = 4;
  let child, notes = [], selected = new Set(), all = false;
  const key = () => 'rafiqAgeObservations_' + child.id;
  const mine = () => notes.filter(n => (!n.childId || n.childId === child.id) && !n._deletedAt);
  const button = (cls, label, click) => { const b = el('button', cls, label); b.type = 'button'; b.onclick = click; return b; };
  function error(message) { get('growthError').dataset.noTranslate = ''; get('growthError').textContent = message; get('growthError').hidden = !message; }
  function read() {
    const value = JSON.parse(RafiqData.getItem(key()) || '[]');
    if (!Array.isArray(value) || value.some(n => !n || typeof n.text !== 'string')) throw Error('Invalid observations');
    return value;
  }
  function store(rows) { RafiqData.setItem(key(), JSON.stringify(rows)); window.RafiqFamily.notify(child.id, 'Child observations updated', 'milestones.html'); notes = rows; }
  try {
    const children = api.readChildren(); child = children.find(c => c.id === window.RafiqFamily.selected()) || children[0];
    if (!child) { location.replace('onboarding.html'); return; }
    notes = read();
  } catch { error(say('The journal could not be read. Your notes have not been changed; please reload the page.', 'ما قدرنا نقرأ السجل. ملاحظاتكم ما تغيّرت، حدّثوا الصفحة.')); return; }

  // Fixed texts of the page.
  function texts() {
    const put = (id, en, arabic) => { get(id).textContent = say(en, arabic); };
    put('growthComposeTitle', 'What did you notice today?', 'شو لاحظتوا اليوم؟'); put('growthConcernText', 'This is a question or a worry', 'هاد سؤال أو إشي مقلقني');
    put('growthSave', 'Save', 'حفظ'); put('growthPrivate', 'Only your family sees it, unless you choose to share it with a specialist.', 'بس عيلتكم بتشوفها، إلا إذا اخترتوا تشاركوها مع مختص.');
    put('growthStoryTitle', 'Your notes', 'ملاحظاتكم'); put('growthVisitTitle', 'Take these notes to a specialist', 'خذوا هالملاحظات للمختص');
    put('growthVisitHelp', 'Change anything you like (up to 500 letters). Nothing is sent until you confirm a booking.', 'عدّلوا اللي بدكم (لحد 500 حرف). ما بينبعت إشي لحد ما تأكدوا الحجز.'); put('growthBookLink', 'Choose a specialist', 'اختاروا مختص');
    get('growthNote').placeholder = say('Today she pointed at the moon and looked at me…', 'اليوم أشّر عالقمر واطّلع علي…'); get('growthNote').setAttribute('aria-label', say('What happened?', 'شو صار؟'));
    get('growthBookingNote').setAttribute('aria-label', say('Note for the specialist', 'ملاحظة للمختص')); get('growthFilter').setAttribute('aria-label', say('Show', 'اعرضوا')); get('closeGrowthVisit').setAttribute('aria-label', say('Close', 'إغلاق'));
    const names = { all: ['All notes', 'كل الملاحظات'], observation: ['Notes from home', 'ملاحظات البيت'], concern: ['Questions and worries', 'أسئلة وقلق'], 'daily-moment': ['Play together', 'لعبنا سوا'], 'follow-up': ['After a specialist', 'بعد المختص'] };
    for (const option of get('growthFilter').options) option.textContent = say(...names[option.value]);
  }
  const kinds = { 'daily-moment': ['Play together', 'لعبنا سوا', 'heart'], 'screen-play': ['Played on screen', 'لعبنا على الشاشة', 'puzzle'], concern: ['Question or worry', 'سؤال أو قلق', 'talk'], 'follow-up': ['After a specialist', 'بعد المختص', 'steth'], 'ai-share': ['From Ask Rafiq', 'من «اسألوا رفيق»', 'star'], observation: ['From home', 'من البيت', 'note'] };
  const day = date => date.toLocaleDateString(K.lang() === 'ar' ? 'ar-JO-u-nu-latn' : 'en-GB', { day: 'numeric', month: 'long', year: 'numeric' });

  function selection() {
    const bar = get('growthSelection'); bar.hidden = !selected.size;
    if (selected.size) bar.replaceChildren(el('span', '', say(selected.size === 1 ? '1 note chosen' : selected.size + ' notes chosen', selected.size === 1 ? 'اخترتوا ملاحظة وحدة' : selected.size === 2 ? 'اخترتوا ملاحظتين' : 'اخترتوا ' + selected.size + ' ملاحظات')), button('screen-flow-primary', say('Take them to a specialist', 'خذوها للمختص'), prepare));
  }
  function prepare() {
    const text = mine().filter(n => selected.has(n.id)).map(n => n.text).join(' | ');
    if (!text) return;
    get('growthBookingNote').value = text.slice(0, 500); get('growthVisitPreview').showModal();
  }
  function followUp(note) {
    const form = el('form', 'gj-follow'), input = el('textarea'), status = el('p'), save = el('button', 'screen-flow-primary', say('Save', 'حفظ'));
    input.rows = 2; input.maxLength = 2000; input.placeholder = say('What happened next?', 'شو صار بعدها؟'); input.setAttribute('aria-label', input.placeholder); save.type = 'submit'; status.setAttribute('role', 'status');
    form.append(input, save, status);
    form.onsubmit = event => {
      event.preventDefault(); const text = input.value.trim(); if (!text) return;
      try {
        const latest = read(), i = latest.findIndex(n => n.id === note.id); if (i < 0) throw Error('Missing observation');
        latest[i] = { ...latest[i], followUps: [...(Array.isArray(latest[i].followUps) ? latest[i].followUps : []), { text, createdAt: new Date().toISOString(), createdBy: window.RafiqFamily.owner(), createdByName: window.RafiqFamily.actor().name }] };
        store(latest); render();
      } catch { status.textContent = say('This was not saved. Please try again.', 'ما انحفظت. جرّبوا كمان مرة.'); }
    };
    return form;
  }
  function entry(note) {
    const box = el('article', 'gj-entry'), kind = kinds[note.type || 'observation'] || kinds.observation, body = el('div'), meta = el('p', 'gj-meta'), text = el('p', 'gj-text', note.text), date = new Date(note.createdAt), known = !Number.isNaN(date.getTime());
    text.setAttribute('data-user-content', '');
    const age = known && window.RafiqSetup.ageFromBirth(child.dateOfBirth, date);
    meta.append(el('strong', '', say(kind[0], kind[1])), [known ? day(date) : '', age && window.RafiqChildAge ? window.RafiqChildAge(age, K.lang() === 'ar') : '', view.areaName(note)].filter(Boolean).map(x => ' · ' + x).join(''));
    body.append(meta, text);
    if (note.createdByName && note.createdBy !== window.RafiqFamily.owner()) { const by = el('p', 'gj-meta', say('Added by ', 'أضافها: ')); by.append(Object.assign(el('bdi', '', note.createdByName))); body.append(by); }
    for (const next of Array.isArray(note.followUps) ? note.followUps : []) {
      if (typeof next?.text !== 'string') continue;
      const more = el('div', 'gj-next'), when = new Date(next.createdAt), line = el('p', 'gj-text', next.text); line.setAttribute('data-user-content', '');
      more.append(el('p', 'gj-meta', say('What happened next', 'شو صار بعدها') + (Number.isNaN(when.getTime()) ? '' : ' · ' + day(when))), line); body.append(more);
    }
    if (note.reportBookingId) try {
      const reports = JSON.parse(RafiqData.getItem('rafiqSpecialistReports') || '[]');
      if (reports.some(r => r?.childId === child.id && r.bookingId === note.reportBookingId)) {
        const link = el('a', 'gj-link', say('Open the specialist’s report', 'افتحوا تقرير المختص')); link.href = 'specialist-report.html';
        link.onclick = () => sessionStorage.setItem('rafiqSelectedReportBooking', note.reportBookingId); body.append(link);
      }
    } catch { /* A note stays readable without its report. */ }
    if (note.id) {
      const actions = el('div', 'gj-actions'), add = button('gj-link', say('What happened next?', 'شو صار بعدها؟'), () => { const open = body.querySelector('.gj-follow'); if (open) open.remove(); else { const form = followUp(note); body.append(form); form.querySelector('textarea').focus(); } add.setAttribute('aria-expanded', String(!open)); });
      const choose = el('label', 'gj-choose'), check = el('input'); check.type = 'checkbox'; check.checked = selected.has(note.id);
      check.onchange = () => { check.checked ? selected.add(note.id) : selected.delete(note.id); selection(); };
      choose.append(check, el('span', '', say('For a specialist', 'للمختص'))); add.setAttribute('aria-expanded', 'false'); actions.append(add, choose); body.append(actions);
    }
    box.append(K.icon(kind[2], 'gj-icon', 20), body);
    return box;
  }
  function render() {
    texts();
    const filter = get('growthFilter').value, every = mine(), rows = every.filter(n => filter === 'all' || (n.type || 'observation') === filter).sort((a, b) => (Date.parse(b.createdAt) || 0) - (Date.parse(a.createdAt) || 0));
    get('growthFilter').hidden = !every.length;
    get('growthEmpty').hidden = !!rows.length; get('growthEmpty').textContent = every.length ? say('No notes of this kind yet.', 'لسا ما في ملاحظات من هالنوع.') : say('Your first note will appear here. One small moment is enough.', 'أول ملاحظة بتطلع هون. لحظة صغيرة وحدة بتكفّي.');
    get('growthTimeline').replaceChildren(...rows.slice(0, all ? rows.length : FIRST).map(entry));
    get('growthMore').hidden = all || rows.length <= FIRST; get('growthMore').textContent = say('Show all ' + rows.length + ' notes', 'اعرضوا كل الملاحظات (' + rows.length + ')');
    selection();
  }

  get('growthNoteForm').addEventListener('submit', event => {
    event.preventDefault();
    const text = get('growthNote').value.trim(), status = get('growthSaveStatus');
    if (!text) { status.textContent = say('Write one thing you noticed first.', 'اكتبوا إشي واحد لاحظتوه بالأول.'); get('growthNote').focus(); return; }
    try {
      const now = api.childContext(child), area = view.area();
      store([...read(), { id: 'note_' + (globalThis.crypto?.randomUUID?.() || Date.now()), type: get('growthConcern').checked ? 'concern' : 'observation', childId: child.id, text, createdAt: new Date().toISOString(), createdBy: window.RafiqFamily.owner(), createdByName: window.RafiqFamily.actor().name, chronologicalAgeMonths: now.chronological?.totalMonths ?? null, ageDays: now.chronological?.days ?? null, ageBandId: now.band?.id || null, ageBasis: now.basis, ...(area ? { area } : {}) }]);
      get('growthNoteForm').reset(); view.reset(); error(''); get('growthFilter').value = 'all'; get('growthViewSaved').hidden = false; status.textContent = say('Saved.', 'انحفظت.'); render();
    } catch { error(say('Your note was not saved. What you wrote is still here; please try again.', 'ما انحفظت الملاحظة. اللي كتبتوه لسا موجود، جرّبوا كمان مرة.')); }
  });
  get('growthNote').addEventListener('input', () => { get('growthSaveStatus').textContent = ''; get('growthViewSaved').hidden = true; });
  get('growthFilter').addEventListener('change', () => { all = false; render(); });
  get('growthMore').addEventListener('click', () => { all = true; render(); });
  get('closeGrowthVisit').addEventListener('click', () => get('growthVisitPreview').close());
  get('growthBookLink').addEventListener('click', event => {
    const text = get('growthBookingNote').value.trim();
    if (!text) { event.preventDefault(); get('growthBookingNote').focus(); return; }
    try { window.RafiqConcernBooking.write(child.id, text); } catch { event.preventDefault(); get('growthVisitPreview').close(); error(say('The note could not be prepared. Please try again.', 'ما قدرنا نجهّز الملاحظة. جرّبوا كمان مرة.')); }
  });

  const requested = new URLSearchParams(location.search).get('filter');
  if ([...get('growthFilter').options].some(o => o.value === requested)) get('growthFilter').value = requested;
  get('growthContent').hidden = false; view.mount(child, api.childContext(child)); view.onRerender(render); render();
  if (location.hash === '#savedObservations') setTimeout(() => get('savedObservations').scrollIntoView({ block: 'start' }), 300);
});
