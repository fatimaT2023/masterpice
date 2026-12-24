/* specialists.html: the approved specialists, with one search row and two buttons on each card (book, or read the profile).
   A specialty that matches the family's own support choices comes first and says why; it is never a referral.
   Opens with ?specialty=, ?search= or ?specialist=; "support=1" comes from the autism start guide. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const A = window.RafiqAppointments, K = window.RafiqServicesKit, S = window.RafiqSpecialists, start = window.RafiqSupportStart, { el, svg } = K, root = document.getElementById('specialistHub'), params = new URLSearchParams(location.search);
  const { ar, say, button, link, names, label, stored, asList, keyOf, specialtyName, freeText, book } = S;
  let child, list = [], suggested = [], autism = false, search = '', specialty = '', kind = '', mentions = false, only = null, missing = '';

  const childName = () => child.name || say('your child', 'طفلكم');
  const matches = (s, key) => keyOf(s) === key || (autism && start.matchesSpecialty(s, key));

  function visible() {
    const words = search.trim().toLowerCase().split(/\s+/).filter(Boolean), order = s => { const i = suggested.findIndex(r => r.specialty === keyOf(s)); return i < 0 ? 9 : i; };
    return list.filter(s => {
      if (only) return s.id === only;
      const text = [s.fullName || s.name, s.specialty, s.specialtyAr, ...asList(s.areas), ...(names[keyOf(s)] || [])].join(' ').toLowerCase();
      return words.every(w => text.includes(w)) && (!specialty || matches(s, specialty)) && (!kind || asList(s.consultationTypes).some(x => String(x).replace('inperson', 'in-person') === kind)) && (!mentions || /\bautis(m|tic)\b|توحد/i.test([s.specialty, s.bio, ...asList(s.areas), s.publicProfile?.approach].join(' ')));
    }).sort((a, b) => order(a) - order(b) || String(a.fullName || a.name).localeCompare(String(b.fullName || b.name)));
  }
  function card(s) {
    const box = el('article', 'sp-card'), top = el('div', 'sp-top'), name = S.nameOf(s), who = el('div', 'sp-who'), rating = S.stars(s);
    const h = el('h2', '', name); h.setAttribute('data-user-content', ''); who.append(h, el('p', 'sp-job', specialtyName(s))); top.append(S.face(s), who); if (rating) top.append(rating);
    box.append(top);
    const reason = suggested.find(r => r.specialty === keyOf(s)); if (reason) box.append(el('p', 'sp-suggested', say('Suggested. ', 'مقترح. ') + A.t(reason.reasons[0])));
    const facts = el('ul', 'sp-facts'), fact = (icon, text) => { if (!text) return; const li = el('li'); li.innerHTML = svg(icon, 18); li.append(el('span', '', text)); facts.append(li); };
    fact('check', S.years(s)); fact('home', S.typesText(s)); fact('talk', S.languagesText(s)); box.append(facts);
    const line = el('dl', 'sp-line'), pair = (k, v) => { const d = el('div'); d.append(el('dt', '', k), el('dd', '', v)); line.append(d); };
    pair(say('First free time', 'أقرب موعد'), freeText(s.id)); pair(say('Session', 'الجلسة'), S.priceText(s)); box.append(line);
    const actions = el('div', 'sp-actions'), go = button('screen-flow-primary', say('Book a session', 'احجزوا جلسة'), () => book(s)), more = link('screen-flow-secondary', say('See the profile', 'شوفوا الملف'), 'specialist-profile.html?specialist=' + encodeURIComponent(s.id));
    go.setAttribute('aria-label', go.textContent + ': ' + name); more.setAttribute('aria-label', more.textContent + ': ' + name); actions.append(go, more); box.append(actions); box.dataset.specialist = s.id; return box;
  }
  function results() {
    const grid = root.querySelector('.sp-grid'), items = visible(), status = root.querySelector('.sp-status'), filtered = search.trim() || specialty || kind || mentions || only;
    status.textContent = items.length ? (ar() ? (items.length === 1 ? 'مختص واحد' : items.length === 2 ? 'مختصين اثنين' : items.length + (items.length <= 10 ? ' مختصين' : ' مختص')) : items.length + (items.length === 1 ? ' specialist' : ' specialists')) : list.length ? say('No one matches these choices.', 'ما في حدا مطابق لهالاختيارات.') : say('No specialists yet. Please come back soon.', 'لسا ما في مختصين. ارجعوا قريبًا.');
    root.querySelector('.sp-all').hidden = !filtered; grid.replaceChildren(...items.map(card));
  }
  function draw() {
    document.title = say('Find a specialist | RAFIQ', 'البحث عن مختص | رفيق');
    const head = el('section', 'cr-card sp-head'), row = el('div', 'sp-filters'), input = el('input'), bar = el('div', 'sp-bar'), status = el('p', 'sp-status'), grid = el('div', 'sp-grid'), extra = [];
    status.setAttribute('role', 'status'); head.append(el('h1', '', say('Find a specialist for ' + childName(), 'مختص لـ' + childName())));
    input.type = 'search'; input.maxLength = 120; input.value = search; input.placeholder = say('Search by name or specialty', 'ابحثوا بالاسم أو التخصص'); input.setAttribute('aria-label', input.placeholder); input.oninput = () => { search = input.value; only = null; results(); };
    const select = (id, title, options, value, set) => { const s = el('select'); s.id = id; s.setAttribute('aria-label', title); for (const [v, text] of options) s.append(new Option(text, v)); s.value = value; s.onchange = () => { set(s.value); only = null; missing = ''; root.querySelector('.sp-missing')?.remove(); results(); }; return s; };
    const present = [...new Map(list.map(s => [keyOf(s), specialtyName(s)]))].sort((a, b) => a[1].localeCompare(b[1])); if (specialty && !present.some(x => x[0] === specialty)) present.push([specialty, label(names, specialty)]);
    row.append(input, select('spSpecialty', say('Specialty', 'التخصص'), [['', say('All specialties', 'كل التخصصات')], ...present], specialty, v => { specialty = v; }), select('spKind', say('Type of session', 'نوع الجلسة'), [['', say('Online or clinic', 'أونلاين أو عيادة')], ['online', say('Online', 'أونلاين')], ['in-person', say('In the clinic', 'بالعيادة')]], kind, v => { kind = v; })); head.append(row);
    if (missing) { const m = el('p', 'sp-note sp-missing', say('No one on Rafiq has this specialty yet: ' + missing[0] + '. Here is everyone.', 'لسا ما في حدا على رفيق بهالتخصص: ' + missing[1] + '. هدول كل المختصين.')); m.setAttribute('role', 'status'); extra.push(m); }
    let draft = null; try { draft = window.RafiqConcernBooking.read(child.id); } catch { /* A broken draft must not block browsing. */ }
    if (draft?.text.trim()) { const box = el('div', 'sp-note'); box.append(el('span', '', say('Your answers will go with the booking. You can edit them there.', 'إجاباتكم رح تروح مع الحجز. وبتقدروا تعدّلوها هناك.')), button('sp-link', say('Remove them', 'شيلوها'), () => { try { window.RafiqConcernBooking.clear(child.id); box.remove(); } catch { /* It stays editable on the booking page. */ } })); extra.push(box); }
    if (autism) { const box = el('div', 'sp-autism'), l = el('label'), c = el('input'); c.type = 'checkbox'; c.checked = mentions; c.onchange = () => { mentions = c.checked; only = null; results(); }; l.append(c, el('span', '', say('Mentions autism in the profile', 'بيذكر التوحد بملفه'))); const b = button('sp-link', say('Which specialist do we need?', 'أي مختص بنحتاج؟'), () => window.RafiqSupportStartUI.dialog(child, b)); box.append(l, b); extra.push(box); }
    head.append(...extra); bar.append(status, button('sp-link sp-all', say('Show everyone', 'اعرضوا الكل'), () => { search = specialty = kind = missing = ''; mentions = false; only = null; history.replaceState(null, '', location.pathname); draw(); }));
    const help = el('p', 'sp-help', say('Not sure who you need? ', 'مش متأكدين مين بتحتاجوا؟ ')); help.append(link('sp-link', say('Tell Rafiq what worries you', 'احكوا لرفيق شو مقلقكم'), 'screening.html'));
    const tabs = root.querySelector(':scope>.parent-records-tabs'); root.replaceChildren(...(tabs ? [tabs] : []), head, bar, grid, help); results();
  }

  root.dataset.noTranslate = '';
  try {
    const children = window.RafiqSetup.readChildren(), wanted = params.get('child') || window.RafiqFamily.selected(); child = children.find(c => c.id === wanted) || children[0]; if (!child) { location.replace('onboarding.html'); return; }
    window.RafiqFamily.select(child.id); autism = start.enabled(child);
    const rows = stored('rafiqSpecialists'); list = (Array.isArray(rows) ? rows : []).filter(s => s?.id && s.status === 'approved' && !window.RafiqAccountStatus.inactive({ ...s, role: 'specialist' }));
    try { suggested = A.recommend(child); } catch { suggested = []; }
    search = (params.get('search') || '').slice(0, 120); const asked = params.get('specialty'), id = params.get('specialist');
    if (id && list.some(s => s.id === id)) only = id;
    if (asked && Object.hasOwn(names, asked)) { if (list.some(s => matches(s, asked))) specialty = asked; else missing = names[asked]; }
    draw(); K.onLang(draw);
    // The autism start guide ticks "looked at specialists" from this visit.
    if (autism && child.supportProfile.situation === 'diagnosed_no_followup' && !start.state(child).directoryVisitedAt) try { child = start.save(child, { directoryVisitedAt: new Date().toISOString() }); } catch { /* Optional progress. */ }
  } catch { root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
