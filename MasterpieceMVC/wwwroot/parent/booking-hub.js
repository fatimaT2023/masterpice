/* Booking?specialist=: how, which day, which time and an optional note, with the summary and "send" always beside them.
   It sends a request only. The specialist answers first; the CliQ payment is made later from the appointments page.
   ?date= and ?time= come from the free times on the specialist's profile. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const A = window.RafiqAppointments, K = window.RafiqServicesKit, S = window.RafiqSpecialists, start = window.RafiqSupportStart, draftStore = window.RafiqConcernBooking, { el, svg } = K, { say, link, button } = S;
  const root = document.getElementById('bookingHub'), params = new URLSearchParams(location.search), MAX = 500, FEW = 7;
  let child, s = null, days = [], type = '', day = null, time = null, note = '', fromConcern = false, more = false, sent = null, sending = false, problem = '';
  const childName = () => child.name || say('your child', 'طفلكم');
  const kindTitle = k => k === 'online' ? say('Online', 'أونلاين') : say('In the clinic', 'بالعيادة');
  const longDay = d => (d.add < 2 ? S.dayText(d) + say(', ', '، ') : '') + S.dayText({ ...d, add: 9 });
  const waiting = () => A.read().find(b => b.childId === child.id && b.specialistId === s.id && A.stateOf(b) === 'pending' && !A.passed(b));
  const appointment = b => 'Bookings?booking=' + encodeURIComponent(b.id);
  const whenText = b => S.when(b).text;

  // ---------- the summary beside the choices ----------
  function rows(list) { const dl = el('dl', 'bk-rows'); for (const [k, v, empty] of list) { const d = el('div', empty ? 'is-empty' : ''); const dd = el('dd', '', v); dd.dir = 'auto'; d.append(el('dt', '', k), dd); dl.append(d); } return dl; }
  function summary() {
    const box = root.querySelector('.bk-summary'); if (!box) return; const none = say('Not chosen yet', 'لسا ما اخترتوا');
    const error = el('p', 'bk-error', problem); error.setAttribute('role', 'alert'); error.tabIndex = -1; error.hidden = !problem;
    const go = button('screen-flow-primary', sending ? say('Sending…', 'عم ينبعت…') : say('Send the request', 'ابعتوا الطلب'), send); go.id = 'confirmBookingButton'; go.disabled = sending || S.price(s) === null;
    box.replaceChildren(el('h2', '', say('Your appointment', 'موعدكم')), rows([[say('For', 'لمين'), childName()], [say('With', 'مع مين'), S.nameOf(s)], [say('How', 'كيف'), type ? kindTitle(type) : none, !type], [say('When', 'إمتى'), time ? longDay(day) + say(', ', '، ') + S.timeText(time.slot) : none, !time], [say('Session', 'الجلسة'), S.priceText(s)]]),
      error, go, el('p', 'bk-pay', say('Nothing to pay now. When the request is accepted, you pay with CliQ (a trial payment, no real money).', 'ما في دفع هلأ. بس ينقبل الطلب، بتدفعوا بكليك (دفع تجريبي، بدون مصاري حقيقية).')));
  }
  // ---------- choices ----------
  const step = (title, ...content) => { const f = el('fieldset', 'bk-step'); f.append(el('legend', '', title), ...content); return f; };
  function choice(cls, pressed, label, click) { const b = button(cls, '', click); b.setAttribute('aria-pressed', String(pressed)); b.append(...label); return b; }
  function kindsRow() {
    const box = el('div', 'bk-kinds'); for (const k of S.types(s)) { const icon = el('span'); icon.innerHTML = svg(k === 'online' ? 'video' : 'home', 20); box.append(choice('bk-kind', type === k, [icon, el('span', '', kindTitle(k))], () => { type = k; problem = ''; refresh('.bk-kind'); })); } return box;
  }
  function placeRow() { const box = el('div', 'bk-place'); if (type === 'in-person') box.append(S.place(s, child.id)); else box.hidden = true; return box; }
  function daysRow() {
    const box = el('div', 'bk-days'), shown = more ? days : days.slice(0, FEW);
    for (const d of shown) { const b = choice('bk-day', day === d, [el('small', '', d.add < 2 ? S.dayText(d) : d.date.toLocaleDateString(S.locale(), { weekday: 'short' })), el('strong', '', String(d.date.getDate())), el('small', '', d.date.toLocaleDateString(S.locale(), { month: 'short' }))], () => { if (day !== d) { day = d; time = null; } problem = ''; refresh('.bk-day'); }); b.setAttribute('aria-label', longDay(d)); box.append(b); }
    if (!more && days.length > FEW) box.append(button('bk-day bk-more', say('More days', 'أيام أكثر'), () => { more = true; refresh('.bk-day'); root.querySelectorAll('.bk-day')[FEW]?.focus(); })); return box;
  }
  function timesRow() { const box = el('div', 'bk-times'); for (const x of day.times) box.append(choice('bk-time', time === x, [document.createTextNode(S.timeText(x.slot))], () => { time = x; problem = ''; refresh('.bk-time'); })); return box; }
  // Redraw the choices and the summary only, so the note keeps its cursor; the pressed button keeps the focus.
  function refresh(selector) {
    const held = selector && document.activeElement?.matches(selector) ? [...root.querySelectorAll(selector)].indexOf(document.activeElement) : -1;
    const swap = (name, node) => root.querySelector(name)?.replaceWith(node); swap('.bk-kinds', kindsRow()); swap('.bk-place', placeRow()); swap('.bk-days', daysRow()); swap('.bk-times', timesRow()); summary(); if (held >= 0) root.querySelectorAll(selector)[held]?.focus();
  }
  function noteStep() {
    const area = el('textarea'), count = el('span', 'bk-count'), foot = el('div', 'bk-foot'), hint = el('p', '', say('Goes to the specialist with the request.', 'بتوصل للمختص مع الطلب.')), left = () => { count.textContent = area.value.length + ' / ' + MAX; };
    area.id = 'bookingReason'; area.maxLength = MAX; area.rows = 2; area.dir = 'auto'; area.value = note; area.placeholder = say('For example: we want to know how to help at home.', 'مثلًا: بدنا نعرف كيف نساعد بالبيت.'); area.setAttribute('aria-label', say('What would you like to talk about?', 'عن شو حابين تحكوا؟'));
    area.oninput = () => { note = area.value; left(); if (fromConcern) try { draftStore.write(child.id, note); } catch { /* The note stays on this page. */ } };
    count.dir = 'ltr'; left(); if (fromConcern) { hint.textContent = say('From your talk with Rafiq. Edit it, or remove it.', 'من حكيكم مع رفيق. عدّلوها، أو شيلوها.'); }
    foot.append(hint, count); const f = step(say('What would you like to talk about? (optional)', 'عن شو حابين تحكوا؟ (اختياري)'), area, foot);
    if (fromConcern) foot.insertBefore(button('sp-link', say('Remove it', 'شيلوها'), () => { try { draftStore.clear(child.id); } catch { /* Emptying the box is enough. */ } note = ''; fromConcern = false; draw(); root.querySelector('#bookingReason')?.focus(); }), count);
    return f;
  }
  // ---------- sending ----------
  function fail(message, selector) { problem = message; sending = false; refresh(); root.querySelector(selector || '.bk-error')?.focus(); }
  async function send() {
    if (sending) return; problem = '';
    if (!type) return fail(say('Choose how you would like to meet.', 'اختاروا كيف حابين تكون الجلسة.'), '.bk-kind');
    if (!time) return fail(say('Choose a time first.', 'اختاروا الوقت أول.'), '.bk-time');
    const now = window.RafiqSpecialistPublic.find(s.id); if (!now) { s = null; return draw(); }
    if (S.price(now) !== S.price(s)) { s = now; return fail(say('The fee changed. Look at it, then send again.', 'تغيّر السعر. شوفوه، وابعتوا مرة ثانية.')); }
    let booking; sending = true; summary();
    try { booking = await S.commit(store => A.request({ child, specialist: now, consultationType: type, date: day.iso, time: time.clock, note, parentId: child.parentId || RafiqData.identity('rafiqParentUserId') || null, createdBy: RafiqData.identity('rafiqParentUserId') || null }, store)); }
    catch (error) {
      if (/just booked|not available at this time|in the future/.test(error.said || '')) { day.times = day.times.filter(x => x !== time); time = null; if (!day.times.length) { days = days.filter(d => d !== day); day = days[0] || null; if (!day) return draw(); } }
      return fail(error?.message || say('We could not send the request. Please try again.', 'ما قدرنا نبعت الطلب. جرّبوا مرة ثانية.'));
    }
    sending = false; sent = booking;
    try { draftStore.clear(child.id); } catch { /* The request already holds the note. */ }
    try { sessionStorage.removeItem('rafiqSelectedSpecialistId'); sessionStorage.removeItem('rafiqSelectedSpecialist'); } catch { /* Nothing to clear. */ }
    draw(); window.scrollTo({ top: 0 }); root.querySelector('.bk-done h1')?.focus();
  }
  // ---------- pages ----------
  function done() {
    const box = el('section', 'cr-card bk-done'), h = el('h1', '', say('Your request was sent', 'وصل طلبكم')), mark = el('span', 'bk-mark'), next = el('ol', 'bk-next'), actions = el('div', 'bk-actions'); mark.innerHTML = svg('check', 34); h.tabIndex = -1;
    const item = (title, text) => { const li = el('li'), d = el('div'); d.append(el('strong', '', title), el('p', '', text)); li.append(d); next.append(li); };
    item(say('You get a reply', 'بيوصلكم الرد'), say('The request is accepted, or another time is suggested. You will see it in your notifications.', 'بينقبل الطلب، أو بينقترح وقت ثاني. وبتشوفوه بالإشعارات.')); item(say('You pay with CliQ', 'بتدفعوا بكليك'), say('Only after the request is accepted: ', 'بس بعد ما ينقبل الطلب: ') + S.priceText(sent)); item(say('You meet', 'بتلتقوا'), sent.consultationType === 'online' ? say('The video room opens from the appointment at its time.', 'غرفة الفيديو بتنفتح من صفحة الموعد بوقته.') : say('In the clinic, at the time you chose.', 'بالعيادة، بالوقت اللي اخترتوه.'));
    actions.append(link('screen-flow-primary', say('See my appointment', 'شوفوا موعدكم'), appointment(sent))); actions.append(start.enabled(child) ? link('screen-flow-secondary', say('Prepare for the visit', 'جهّزوا للزيارة'), 'SupportVisit?child=' + encodeURIComponent(child.id)) : link('screen-flow-secondary', say('Back to home', 'ارجعوا للرئيسية'), 'ParentDashboard'));
    const lead = el('p', 'bk-lead', say(childName() + ' with ' + sent.specialistName + ', ' + whenText(sent), childName() + ' مع ' + sent.specialistName + '، ' + whenText(sent))); lead.id = 'successMessage';
    box.append(mark, h, lead, next, actions); return box;
  }
  function message(title, text, ...actions) { const box = el('section', 'cr-card pf-missing'), a = el('div', 'bk-actions'); a.append(...actions); box.append(el('h1', '', title), el('p', '', text), a); return box; }
  function form() {
    const box = el('div', 'bk-top'), main = el('section', 'cr-card bk-main'), top = el('div', 'sp-top'), who = el('div', 'sp-who');
    const h = el('h1', '', say('Book a session for ' + childName(), 'احجزوا جلسة لـ' + childName())), by = el('p', 'sp-job'), name = el('bdi', '', S.nameOf(s)); by.append(name, document.createTextNode(say(', ', '، ') + S.specialtyName(s))); who.append(h, by); top.append(S.face(s), who); main.append(top);
    main.append(step(say('How would you like to meet?', 'كيف حابين تكون الجلسة؟'), kindsRow(), placeRow()), step(say('Which day?', 'أي يوم؟'), daysRow()), step(say('Which time?', 'أي ساعة؟'), timesRow()), noteStep());
    box.append(main, el('aside', 'cr-card bk-summary')); return box;
  }
  function draw() {
    document.title = say('Book a session | RAFIQ', 'حجز جلسة | رفيق'); const tabs = root.querySelector(':scope>.parent-records-tabs'), find = () => link('screen-flow-primary', say('Find a specialist', 'لاقوا مختص'), 'Specialists'); let view, pending;
    if (sent) view = done();
    else if (!s) view = message(say('Choose a specialist first', 'اختاروا المختص أول'), say('Then you will see the free times here.', 'وبعدها بتشوفوا المواعيد الفاضية هون.'), find());
    else if (pending = waiting()) view = message(say('You already sent a request', 'عندكم طلب مبعوت'), say(childName() + ' with ' + S.nameOf(s) + ', ' + whenText(pending) + '. Wait for the reply, or cancel it and choose another time.', childName() + ' مع ' + S.nameOf(s) + '، ' + whenText(pending) + '. استنّوا الرد، أو الغوا الطلب واختاروا وقت ثاني.'), link('screen-flow-primary', say('See my appointment', 'شوفوا موعدكم'), appointment(pending)), link('screen-flow-secondary', say('Other specialists', 'مختصين ثانيين'), 'Specialists'));
    else if (!day || !S.types(s).length) view = message(say('No free times right now', 'ما في مواعيد فاضية هلأ'), say(S.nameOf(s) + ' has no open times yet. Try another specialist, or come back later.', 'لسا ما في مواعيد مفتوحة عند ' + S.nameOf(s) + '. شوفوا مختص ثاني، أو ارجعوا بعدين.'), find());
    else view = form();
    root.replaceChildren(...(tabs ? [tabs] : []), view); summary(); window.dispatchEvent(new Event('rafiq-booking-note'));
  }

  root.dataset.noTranslate = '';
  try {
    const children = window.RafiqSetup.readChildren(), wanted = params.get('child') || window.RafiqFamily.selected(); child = children.find(c => c.id === wanted) || children[0]; if (!child) { location.replace('Onboarding'); return; }
    window.RafiqFamily.select(child.id); s = window.RafiqSpecialistPublic.find(params.get('specialist') || sessionStorage.getItem('rafiqSelectedSpecialistId'));
    if (s) {
      days = S.days(s.id); const asked = days.find(d => d.iso === params.get('date')); day = asked || days[0] || null; time = asked?.times.find(x => x.clock === params.get('time')) || null; more = days.indexOf(day) >= FEW; if (S.types(s).length === 1) type = S.types(s)[0];
      if (params.has('date') && !time) problem = say('That time is no longer free. Choose another one.', 'هالموعد ما عاد فاضي. اختاروا واحد ثاني.');
      if (S.price(s) === null) problem = say('The fee is not set yet, so booking is not open.', 'السعر لسا مش محدد، فالحجز مش مفتوح.');
      try { const draft = draftStore.read(child.id); if (draft?.text.trim()) { note = draft.text; fromConcern = true; } } catch { /* A broken draft never blocks the booking. */ }
    }
    draw(); K.onLang(draw);
  } catch { root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
