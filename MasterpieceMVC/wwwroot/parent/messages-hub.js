/* Messages: the family's conversations with specialists. The list is on one side and the chosen conversation on the other;
   a phone shows one at a time. Only the chosen child's conversations are here, with one line to those of each other child. ?thread= opens a conversation, ?specialist=&child= opens (or offers) the one with that specialist.
   A conversation opens for writing only after the specialist accepts follow-up (shared/direct-messages.js, shared/care-connections.js). */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const K = window.RafiqServicesKit, S = window.RafiqSpecialists, D = window.RafiqDirectMessages, C = window.RafiqCareConnections, { el, svg } = K, { say, link, button } = S;
  const root = document.getElementById('messagesHub'), params = new URLSearchParams(location.search), small = matchMedia('(max-width:820px)'), id = encodeURIComponent, LIMIT = 2000;
  const drafts = new Map(), SHARED = 'Selected child observations shared by the parent:\n';
  let viewer, chosen = null, wanted = null, showChat = false, search = '', problem = '', sending = false, pastOpen = false, childId = window.RafiqFamily.selected();

  const threads = () => { const box = D.inbox(viewer); const own = list => list.map(x => x.thread).filter(t => t.childId === childId); return { current: own(box.current), past: own(box.past) }; };
  const everyone = () => { const box = D.inbox(viewer); return [...box.current, ...box.past].map(x => x.thread); };
  const childName = () => (window.RafiqFamily.child(childId) || {}).name || '';
  // The whole page, its colours and the navbar follow one child, so a conversation about another child opens as that child.
  function goTo(t, href) { window.RafiqFamily.select(t.childId); href ? location.assign(href) : location.reload(); }
  // One line for each other child with conversations: nothing is hidden, and nothing is mixed.
  function others() {
    const groups = new Map(); for (const t of everyone()) if (t.childId !== childId) groups.set(t.childId, [...(groups.get(t.childId) || []), t]); if (!groups.size) return null;
    const box = el('div', 'ms-others');
    for (const list of groups.values()) { const unread = list.reduce((n, t) => n + D.unread(t, viewer), 0), b = button('sp-link', '', () => goTo(list[0], 'Messages')); b.append(el('span', '', say('Conversations about ', 'محادثات ')), bdi(list[0].childName)); if (unread) { const n = el('b', 'ms-new', String(unread)); n.setAttribute('aria-label', say(unread + ' new', unread + ' جديدة')); b.append(n); } box.append(b); }
    return box;
  }
  const statusOf = t => D.connection(t)?.status || 'none', person = t => D.specialists().find(s => s.id === t.specialistId) || { id: t.specialistId, fullName: t.specialistName };
  const bdi = text => el('bdi', '', text), ask = (specialist, child) => 'FollowUpRequest?specialist=' + id(specialist) + '&child=' + id(child || '');
  const picture = (name, size = 22) => { const i = el('span', 'ms-icon'); i.innerHTML = svg(name, size); return i; };
  const words = m => m.text.startsWith(SHARED) ? say('Notes you shared', 'ملاحظات شاركتوها') : m.text;
  const mine = m => m.senderRole === 'parent';

  // ---------- dates ----------
  const day = d => { const x = new Date(d); x.setHours(0, 0, 0, 0); return x.getTime(); };
  function dayName(d) { const gap = Math.round((day(new Date()) - day(d)) / 864e5); return gap === 0 ? say('Today', 'اليوم') : gap === 1 ? say('Yesterday', 'مبارح') : new Date(d).toLocaleDateString(S.locale(), { day: 'numeric', month: 'long', ...(gap < 7 ? { weekday: 'long' } : {}) }); }
  const shortTime = d => day(d) === day(new Date()) ? S.timeText(new Date(d)) : Math.round((day(new Date()) - day(d)) / 864e5) === 1 ? say('Yesterday', 'مبارح') : new Date(d).toLocaleDateString(S.locale(), { day: 'numeric', month: 'short' });

  // ---------- saving ----------
  const reasons = [[/unavailable|not currently available/, 'هالمختص مش متاح هلأ.'], [/message limit/, 'هالمحادثة وصلت للحد الأقصى.'], [/previous follow-up date/, 'اختاروا تاريخ بين ميلاد الطفل واليوم.'], [/too long/, 'الملاحظات طويلة على رسالة وحدة. اختاروا أقل.'], [/at least one/, 'اختاروا ملاحظة وحدة على الأقل.'], [/changed/, 'هالطلب تغيّر بشاشة ثانية. حدّثوا الصفحة.'], [/after the specialist accepts/, 'بتقدروا تكتبوا بعد ما يقبل المختص.']];
  // Runs a change, waits for the server, and puts the page's copy back if the server did not keep it.
  async function keep(change) {
    const keys = ['rafiqDirectConversations', 'rafiqCareConnections', 'rafiqNotifications'], old = keys.map(k => RafiqData.getItem(k)); document.getElementById('rafiqSaveError')?.remove();
    try { change(); if (await RafiqData.saved() === false || document.getElementById('rafiqSaveError')) throw Error('save'); }
    catch (error) {
      const lost = error.message === 'save'; if (lost) { document.getElementById('rafiqSaveError')?.remove(); keys.forEach((k, i) => { try { old[i] === null ? RafiqData.removeItem(k) : RafiqData.setItem(k, old[i]); } catch { /* Reloading shows what is saved. */ } }); }
      throw Error(lost ? say('This was not saved. Check your connection and try again.', 'ما انحفظ. تأكدوا من الإنترنت وجرّبوا مرة ثانية.') : S.ar() ? reasons.find(([r]) => r.test(error.message))?.[1] || 'ما زبطت. جرّبوا مرة ثانية.' : error.message);
    }
  }

  // ---------- the list ----------
  function row(t) {
    const s = person(t), state = statusOf(t), last = t.messages.at(-1), unread = D.unread(t, viewer), b = button('ms-row', '', () => open(t.id)), text = el('span', 'ms-words'), top = el('span', 'ms-line'), name = el('strong', '', S.nameOf(s)); name.dir = 'auto';
    b.dataset.thread = t.id; b.setAttribute('aria-pressed', String(t.id === chosen)); top.append(name); if (last) top.append(el('time', '', shortTime(last.createdAt)));
    const under = el('span', 'ms-line'), peek = el('small', '', last ? words(last) : say('No messages yet', 'ما في رسائل لسا')); peek.dir = 'auto'; under.append(peek);
    if (unread) { const n = el('b', 'ms-new', String(unread)); n.setAttribute('aria-label', say(unread + ' new', unread + ' جديدة')); under.append(n); }
    const tags = el('span', 'ms-tags'); tags.append(el('span', 'ms-child', t.childName)); if (state === 'pending') tags.append(el('span', 'ap-pill is-todo', say('Waiting for a reply', 'بانتظار الرد')));
    text.append(top, under, tags); b.append(S.face(s), text); return b;
  }
  function list(all) {
    const side = el('aside', 'ms-side'), rows = el('div', 'ms-rows'); side.setAttribute('aria-label', say('Conversations', 'المحادثات'));
    const none = el('p', 'ms-none', say('No conversation with this name.', 'ما في محادثة بهالاسم.')), past = el('details', 'ms-past');
    if (all.current.length + all.past.length > 4) { const i = el('input', 'ms-search'); i.type = 'search'; i.placeholder = say('Search by name', 'دوّروا بالاسم'); i.setAttribute('aria-label', i.placeholder); i.value = search; i.oninput = () => { search = i.value; filter(); }; side.append(i); }
    rows.append(...all.current.map(row)); if (!all.current.length) rows.append(el('p', 'ms-none', say('No open conversations now.', 'ما في محادثات مفتوحة هلأ.')));
    if (all.past.length) { past.open = pastOpen || all.past.some(t => t.id === chosen); past.ontoggle = () => { pastOpen = past.open; }; past.append(el('summary', '', say('Earlier', 'السابقة') + ' (' + all.past.length + ')'), ...all.past.map(row)); rows.append(past); }
    none.hidden = true; rows.append(none); side.append(rows); const more = others(); if (more) side.append(more);
    function filter() { const q = search.trim().toLowerCase(); let shown = 0; rows.querySelectorAll('.ms-row').forEach(r => { r.hidden = !!q && !r.textContent.toLowerCase().includes(q); if (!r.hidden) shown++; }); none.hidden = shown > 0; if (q && past.isConnected) past.open = true; }
    if (search) filter(); return side;
  }

  // ---------- one conversation ----------
  const decisions = { reviewed: ['Read. Nothing more to do now.', 'انقرأت، وما في إشي مطلوب هلأ.'], clarification: ['A few more details would help.', 'بتساعد تفاصيل أكتر منكم.'], adapt_activity: ['Suggests changing the activity.', 'في اقتراح لتعديل النشاط.'], appointment: ['Suggests a follow-up appointment.', 'في اقتراح لموعد متابعة.'] };
  function bubble(m, t) {
    const a = el('article', 'ms-bubble' + (mine(m) ? ' is-mine' : '')), shared = m.text.startsWith(SHARED), p = el('p', '', shared ? m.text.slice(SHARED.length) : m.text), time = el('time', '', S.timeText(new Date(m.createdAt))); p.dir = 'auto'; time.dateTime = m.createdAt;
    const who = mine(m) ? m.senderId === viewer.id ? say('You', 'أنتم') : m.senderName || t.parentName : m.senderName || t.specialistName; a.setAttribute('aria-label', who);
    if (mine(m) && m.senderId !== viewer.id) a.append(el('small', '', who)); if (shared) a.append(el('strong', 'ms-shared', say('Notes you shared', 'ملاحظات شاركتوها'))); a.append(p, time); return a;
  }
  function reply(r, records) {
    const a = el('article', 'ms-bubble ms-review'), quote = el('blockquote', '', records.find(x => x.id === r.recordId)?.text || r.recordTitle || ''), note = el('p', '', r.note), time = el('time', '', S.timeText(new Date(r.createdAt))); quote.dir = note.dir = 'auto'; time.dateTime = r.createdAt;
    a.append(el('strong', 'ms-shared', say('A reply to your note', 'رد على ملاحظتكم'))); if (quote.textContent) a.append(quote); a.append(note); const d = decisions[r.decision]; if (d) a.append(el('small', 'ms-decision', say(...d))); if (r.activityGuidance) a.append(el('small', '', say('This also guides the activities we suggest.', 'وهاد كمان بيوجّه الأنشطة اللي منقترحها.'))); a.append(time); return a;
  }
  function log(t) {
    const box = el('div', 'ms-log'), inner = el('div', 'ms-flow'); box.tabIndex = 0; box.setAttribute('role', 'log'); box.setAttribute('aria-label', say('Messages', 'الرسائل'));
    let reviews = [], records = []; try { reviews = C.reviews(viewer, t.id); records = C.records(viewer, t.id); } catch { /* The conversation stays readable without them. */ }
    const items = [...t.messages.map(m => ({ at: m.createdAt, node: () => bubble(m, t) })), ...reviews.map(r => ({ at: r.createdAt, node: () => reply(r, records) }))].sort((a, b) => new Date(a.at) - new Date(b.at)); let last;
    for (const x of items) { if (day(x.at) !== last) { last = day(x.at); inner.append(el('p', 'ms-day', dayName(x.at))); } inner.append(x.node()); }
    if (!items.length && statusOf(t) === 'active') { const p = el('div', 'ms-hello'); p.append(picture('wave', 30), el('p', '', say('Say hello and write what you would like help with.', 'سلّموا واكتبوا بشو بدكم مساعدة.'))); inner.append(p); }
    box.append(inner); return box;
  }
  // The appointment or report this conversation belongs to, in one line.
  function booking(t) {
    const found = window.RafiqCareJourney?.context(viewer, t, params.get('booking')); if (!found) return null; const { booking: b, report } = found, w = S.when(b); let text, go;
    if (report) { text = say('The session report is ready', 'تقرير الجلسة جاهز'); go = link('sp-link', say('Read the report', 'اقرؤوا التقرير'), 'SpecialistReport?booking=' + id(b.id)); go.addEventListener('click', () => window.RafiqCareJourney.openReport(b)); }
    else if (['cancelled', 'completed', 'rejected'].includes(b.status) || !w.at || w.at < Date.now()) return null;
    else { text = say('Next session: ', 'الجلسة الجاية: ') + w.text; go = link('sp-link', say('See the appointment', 'شوفوا الموعد'), 'Bookings?booking=' + id(b.id)); go.addEventListener('click', () => window.RafiqFamily.select(b.childId)); }
    const strip = el('div', 'ms-strip'); strip.append(picture(report ? 'note' : 'calendar', 20), el('span', '', text), go); return strip;
  }
  function composer(t) {
    const form = el('form', 'ms-compose'), area = el('textarea'), send = el('button', 'ms-send'), notes = button('ms-tool', '', () => shareNotes(t)), left = el('small', 'ms-left'); form.id = 'messageCompose'; area.id = 'messageText'; area.rows = 1; area.maxLength = LIMIT; area.dir = 'auto'; area.value = drafts.get(t.id) || '';
    area.placeholder = say('Write a message', 'اكتبوا رسالة'); area.setAttribute('aria-label', area.placeholder); send.type = 'submit'; send.innerHTML = '<svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 19V5m-7 7 7-7 7 7"/></svg>'; send.setAttribute('aria-label', say('Send', 'ابعتوا'));
    notes.append(picture('note', 21)); notes.title = say('Send growth notes', 'ابعتوا ملاحظات النمو'); notes.setAttribute('aria-label', notes.title); left.setAttribute('role', 'status');
    const starters = el('div', 'ms-starters'), size = () => { area.style.height = 'auto'; area.style.height = Math.min(area.scrollHeight, 130) + 'px'; const rest = LIMIT - area.value.length; left.textContent = rest <= 200 ? say(rest + ' letters left', 'ضل ' + rest + ' حرف') : ''; send.disabled = sending || !area.value.trim(); starters.hidden = !!area.value; };
    if (t.messages.filter(m => mine(m)).length < 2) for (const text of [say('What can we practise at home this week?', 'شو نطبّق بالبيت هالأسبوع؟'), say('Something new happened today: ', 'صار إشي جديد اليوم: '), say('We noticed something: ', 'لاحظنا إشي: ')]) starters.append(button('ms-chip', text.replace(/: $/, ''), () => { area.value = text; drafts.set(t.id, text); size(); area.focus(); }));
    area.addEventListener('input', () => { drafts.set(t.id, area.value); size(); });
    area.addEventListener('keydown', e => { if (e.key === 'Enter' && !e.shiftKey && !e.isComposing && !matchMedia('(pointer:coarse)').matches) { e.preventDefault(); form.requestSubmit(); } });
    form.addEventListener('submit', async e => {
      e.preventDefault(); const text = area.value.trim(); if (sending || !text) return; sending = true; problem = ''; area.readOnly = true; send.disabled = true;
      try { await keep(() => D.send(viewer, t.id, text)); drafts.delete(t.id); } catch (error) { problem = error.message; }
      sending = false; draw('#messageText');
    });
    const wrap = el('div', 'ms-foot'), error = el('p', 'bk-error', problem); error.setAttribute('role', 'alert'); error.hidden = !problem; form.append(notes, area, send); wrap.append(error); if (starters.childElementCount) wrap.append(starters); wrap.append(form, left); requestAnimationFrame(size); return wrap;
  }
  // Pending, stopped and declined conversations are read-only: say why and give the one next step.
  function closed(t) {
    const state = statusOf(t), foot = el('div', 'ms-foot ms-closed'), text = { pending: say('Your request was sent. You can write to each other once it is accepted.', 'وصل طلبكم. بتقدروا تراسلوا بعض أول ما ينقبل.'), declined: say('This request was not accepted. You can ask again later, or choose another specialist.', 'ما انقبل هالطلب. بتقدروا تطلبوا مرة ثانية بعدين، أو تختاروا مختص ثاني.'), revoked: say('Follow-up is stopped. Your earlier messages stay here.', 'المتابعة متوقفة. رسائلكم السابقة بتضل هون.'), active: say('This specialist is not available now. Your messages stay here.', 'هالمختص مش متاح هلأ. رسائلكم بتضل هون.') }[state] || say('Ask for follow-up to write to this specialist.', 'اطلبوا متابعة لحتى تراسلوا هالمختص.');
    foot.append(el('p', '', text)); if (!['pending', 'active'].includes(state) && person(t).status === 'approved') foot.append(link('screen-flow-secondary', say('Ask for follow-up', 'اطلبوا متابعة'), ask(t.specialistId, t.childId))); return foot;
  }
  function chat(t) {
    const s = person(t), state = statusOf(t), box = el('section', 'ms-chat'), head = el('header', 'ms-head'), who = el('div', 'ms-who'), h = el('h2'), back = button('ms-back', '', () => { showChat = false; draw('.ms-row[aria-pressed=true]'); }); box.setAttribute('aria-label', S.nameOf(s));
    back.innerHTML = '<svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M15 5l-7 7 7 7"/></svg>'; back.setAttribute('aria-label', say('All conversations', 'كل المحادثات')); h.tabIndex = -1;
    if (s.status === 'approved') { const a = link('', S.nameOf(s), 'SpecialistProfile?specialist=' + id(s.id)); a.dir = 'auto'; h.append(a); } else h.append(bdi(S.nameOf(s)));
    const line = el('p'), job = s.specialty || s.specialtyKey ? S.specialtyName(s) : ''; line.append(job ? job + say(', for ', '، لـ') : say('For ', 'لـ'), bdi(t.childName)); who.append(h, line); head.append(back, S.face(s), who);
    if (['pending', 'active'].includes(state)) { const b = button('screen-flow-secondary ms-manage', '', () => sharing(t)); b.append(picture('lock', 18), el('span', '', say('What we share', 'شو منشارك'))); head.append(b); }
    box.append(head); const strip = booking(t); if (strip) box.append(strip); box.append(log(t), D.canReply(viewer, t) ? composer(t) : closed(t)); return box;
  }

  // ---------- what the specialist can see ----------
  function check(form, key, title, text, change) { const l = el('label', 'fu-check'), i = el('input'), w = el('span'); i.type = 'checkbox'; i.name = key; i.checked = form[key]; i.onchange = () => { form[key] = i.checked; change?.(); }; w.append(el('strong', '', title), el('small', '', text)); l.append(i, w); return l; }
  function sharing(t) {
    const state = C.state(viewer, t.id), active = state?.status === 'active', name = S.nameOf(person(t)), body = el('div', 'ms-window'), error = el('p', 'bk-error'), acts = el('div', 'ap-actions'), form = { observations: !!state?.scopes?.includes('observations'), activities: !!state?.scopes?.includes('activities'), earlier: state?.includeEarlierRecords !== false, guidance: state?.allowActivityGuidance === true, before: !!state?.previousRelationshipSince, since: state?.previousRelationshipSince || '' };
    error.setAttribute('role', 'alert'); error.hidden = true; let busy = false, d;
    const run = async change => { if (busy) return; busy = true; error.hidden = true; acts.querySelectorAll('button').forEach(b => { b.disabled = true; }); try { await keep(change); busy = false; d.close(); draw('.ms-head h2'); } catch (e) { busy = false; acts.querySelectorAll('button').forEach(b => { b.disabled = false; }); error.textContent = e.message; error.hidden = false; } };
    const expected = { expectedConnection: JSON.stringify(state) }, stop = button('sp-link ap-cancel', active ? say('Stop the follow-up', 'وقّفوا المتابعة') : say('Cancel the request', 'ألغوا الطلب'), () => {
      const sure = button('screen-flow-primary ap-danger', active ? say('Yes, stop it', 'آه، وقّفوها') : say('Yes, cancel it', 'آه، ألغوه'), () => run(() => C.change(viewer, t.id, 'revoke', [], expected)));
      body.replaceChildren(el('p', '', active ? say(name + ' will no longer see your notes, and you will not be able to write to each other. Earlier messages stay here.', 'ما رح يقدر ' + name + ' يشوف ملاحظاتكم، وما رح تقدروا تراسلوا بعض. الرسائل السابقة بتضل هون.') : say('The request will be taken back. You can ask again later.', 'رح ينسحب الطلب. بتقدروا تطلبوا مرة ثانية بعدين.')), error, acts); acts.replaceChildren(sure, button('screen-flow-secondary', say('Go back', 'رجوع'), () => d.close())); sure.focus();
    });
    if (active) {
      const checks = el('div', 'fu-checks'), date = el('input'), when = el('label', 'ms-since', say('Since when?', 'من إمتى؟')); date.type = 'date'; date.value = form.since; date.max = new Date().toLocaleDateString('en-CA'); date.onchange = () => { form.since = date.value; }; when.append(date); when.hidden = !form.before;
      checks.append(check(form, 'observations', say('Growth notes', 'ملاحظات النمو'), say('What you wrote about growth and worries', 'اللي كتبتوه عن النمو والأشياء اللي بتقلقكم')), check(form, 'activities', say('Activities', 'الأنشطة'), say('What you played and how it went', 'شو لعبتوا وكيف مشي')), check(form, 'earlier', say('Older notes too', 'والملاحظات القديمة كمان'), say('Not only what you write from now on', 'مش بس اللي بتكتبوه من اليوم')), check(form, 'guidance', say('Suggest activities for us', 'اقتراح أنشطة إلنا'), say('This changes the games Rafiq offers', 'هاد بيغيّر الألعاب اللي بيقترحها رفيق')), check(form, 'before', say('We already followed with this specialist', 'كنّا نتابع معه من قبل'), say('For example at the clinic', 'مثلًا بالعيادة'), () => { when.hidden = !form.before; }));
      acts.append(button('screen-flow-primary', say('Save', 'احفظوا'), () => { if (form.before && !form.since) { error.textContent = say('Choose since when, or untick it.', 'اختاروا من إمتى، أو شيلوا العلامة.'); error.hidden = false; return; } run(() => C.change(viewer, t.id, 'sharing', ['observations', 'activities'].filter(k => form[k]), { includeEarlierRecords: form.earlier, allowActivityGuidance: form.guidance, previousRelationshipSince: form.before ? form.since : null, ...expected })); }), stop);
      body.append(checks, when, el('p', '', say('Photos, health records and reports are never shared from here.', 'الصور والسجلات الصحية والتقارير ما بتنشارك من هون أبدًا.')), error, acts);
    } else { acts.append(stop); body.append(el('p', '', say(name + ' sees nothing until the request is accepted.', 'ما بيشوف ' + name + ' إشي قبل ما ينقبل الطلب.')), error, acts); }
    d = S.dialog(active ? say('What can ', 'شو بيقدر يشوف ') + name + say(' see?', '؟') : say('Your request', 'طلبكم'), [body], () => busy);
  }
  function shareNotes(t) {
    const records = C.records(viewer, t.id).filter(r => r.id), body = el('div', 'ms-window'), error = el('p', 'bk-error'), acts = el('div', 'ap-actions'), picks = new Set(); error.setAttribute('role', 'alert'); error.hidden = true; let busy = false, d;
    if (!records.length) { body.append(el('p', '', say('You have not written notes yet. Write one in the growth journal, then send it here.', 'لسا ما كتبتوا ملاحظات. اكتبوا وحدة بسجل النمو، وبعدين ابعتوها من هون.'))); acts.append(link('screen-flow-primary', say('Open the growth journal', 'افتحوا سجل النمو'), 'Milestones')); body.append(acts); }
    else {
      const rows = el('div', 'ms-notes'), send = button('screen-flow-primary', say('Send', 'ابعتوا'), async () => { if (busy) return; busy = true; send.disabled = true; error.hidden = true; try { await keep(() => C.share(viewer, t.id, [...picks])); busy = false; d.close(); draw('#messageText'); } catch (e) { busy = false; send.disabled = false; error.textContent = e.message; error.hidden = false; } }); send.disabled = true;
      for (const r of records) { const l = el('label', 'fu-check'), i = el('input'), w = el('span'), text = el('strong', '', r.text); text.dir = 'auto'; i.type = 'checkbox'; i.onchange = () => { i.checked ? picks.add(r.id) : picks.delete(r.id); send.disabled = !picks.size; }; w.append(text); if (r.createdAt) w.append(el('small', '', dayName(r.createdAt))); l.append(i, w); rows.append(l); }
      acts.append(send); body.append(el('p', '', say('Only the notes you choose are sent.', 'بينبعت بس اللي بتختاروه.')), rows, error, acts);
    }
    d = S.dialog(say('Send growth notes', 'ابعتوا ملاحظات النمو'), [body], () => busy);
  }

  // ---------- no conversation yet ----------
  function empty() {
    const box = el('section', 'cr-card ms-empty'), art = el('div', 'ms-art'), text = el('div', 'ms-start'), steps = el('ol', 'pf-steps'), acts = el('div', 'ap-actions'), child = window.RafiqFamily.selected();
    art.setAttribute('aria-hidden', 'true'); art.innerHTML = '<span class="ms-say is-one"><i></i><i></i></span><span class="ms-say is-two"><i></i><i></i><i></i></span><span class="ms-say is-one is-last">' + svg('heart', 24) + '</span>';
    // Someone the family already met is the easiest one to ask; without that, the list of specialists.
    const met = wanted || (S.stored('rafiqBookings') || []).filter(b => b?.childId === child && ['confirmed', 'completed', 'accepted', 'upcoming', 'scheduled'].includes(b.status)).sort((a, b) => String(b.date).localeCompare(String(a.date))).map(b => b.specialistId)[0], s = met && D.specialists().find(x => x.id === met && x.status === 'approved');
    const names = [say('Choose a specialist', 'اختاروا مختص'), say('Ask for follow-up', 'اطلبوا متابعة'), say('Write to each other once it is accepted', 'راسلوا بعض أول ما ينقبل الطلب')]; for (const n of s ? names.slice(1) : names) { const li = el('li'); li.append(el('span', '', n)); steps.append(li); }
    text.append(el('h2', '', s ? say('Stay in touch between sessions', 'خلّيكم على تواصل بين الجلسات') : childName() ? say('No conversations about ' + childName() + ' yet', 'ما في محادثات عن ' + childName() + ' لسا') : say('No conversations yet', 'ما في محادثات لسا')), el('p', '', say('A specialist can follow your child between sessions and answer what comes up at home.', 'المختص بيقدر يتابع طفلكم بين الجلسات ويجاوبكم على اللي بيصير بالبيت.')));
    if (s) { const known = el('div', 'ms-known'), w = el('span'); w.append(el('strong', '', S.nameOf(s)), el('small', '', S.specialtyName(s))); known.append(S.face(s), w); text.append(known); }
    acts.append(s ? link('screen-flow-primary', say('Ask for follow-up', 'اطلبوا متابعة'), ask(s.id, params.get('child') || child)) : link('screen-flow-primary', say('Find a specialist', 'لاقوا مختص'), 'Specialists')); if (s) acts.append(link('screen-flow-secondary', say('Find someone else', 'لاقوا حدا ثاني'), 'Specialists'));
    text.append(steps, acts); const more = others(); if (more) text.append(more); box.append(text, art); return box;
  }

  // ---------- the page ----------
  function open(thread) { chosen = thread; showChat = true; wanted = null; problem = ''; draw(small.matches ? '.ms-back' : '.ms-row[aria-pressed=true]'); }
  function draw(focus) {
    document.title = say('Messages | RAFIQ', 'الرسائل | رفيق'); const all = threads(), every = [...all.current, ...all.past], t = every.find(x => x.id === chosen), h = el('h1', '', say('Messages', 'الرسائل')), head = el('div', 'ap-head'), view = [head]; head.append(h);
    const visible = t && (!small.matches || showChat); if (visible && D.unread(t, viewer)) D.markRead(viewer, t.id);
    root.classList.toggle('is-chat', !!t && showChat); root.classList.toggle('is-empty', !every.length || !!wanted);
    if (every.length) head.append(link('screen-flow-secondary', say('Find a specialist', 'لاقوا مختص'), 'Specialists'));
    if (problem && !t) { const p = el('p', 'ap-said', problem); p.setAttribute('role', 'alert'); view.push(p); }
    if (!every.length || wanted) view.push(empty()); else { const frame = el('div', 'cr-card ms-frame'); frame.append(list(all)); if (t) frame.append(chat(t)); view.push(frame); }
    seen = shape(); root.replaceChildren(...view); const box = root.querySelector('.ms-log'); if (box) box.scrollTop = box.scrollHeight;
    window.dispatchEvent(new CustomEvent('rafiq:conversation', { detail: { viewer, threadId: visible ? t.id : null } })); if (focus) root.querySelector(focus)?.focus();
  }

  // Something new arrived: keep what is being written and the place in the conversation.
  let seen = '';
  const shape = () => JSON.stringify(D.list(viewer).map(t => { const c = D.connection(t); return [t.id, t.messages.length, D.unread(t, viewer), c?.status, c?.scopes, C.reviews(viewer, t.id).length]; }));
  function refresh() {
    const now = shape(); if (now === seen) return; const area = root.querySelector('#messageText'), at = area && document.activeElement === area ? [area.selectionStart, area.selectionEnd] : null, box = root.querySelector('.ms-log'), top = box ? box.scrollTop : 0, away = box && box.scrollHeight - box.clientHeight - top > 60;
    const on = document.activeElement?.closest?.('.ms-row')?.dataset.thread; if (area && chosen) drafts.set(chosen, area.value); if (!chosen) { const first = threads().current[0]; if (first && !wanted) chosen = first.id; } draw();
    const next = root.querySelector('.ms-log'), text = root.querySelector('#messageText'); if (away && next) next.scrollTop = top; if (at && text) { text.focus({ preventScroll: true }); text.setSelectionRange(...at); } else if (on) root.querySelector('.ms-row[data-thread="' + CSS.escape(on) + '"]')?.focus({ preventScroll: true });
  }

  root.dataset.noTranslate = '';
  try {
    viewer = D.identity('parent'); const asked = params.get('thread'), specialist = params.get('specialist'), about = params.get('booking') && (S.stored('rafiqBookings') || []).find(b => b?.id === params.get('booking')), child = params.get('child') || childId;
    // A link from a notification, an appointment or a specialist may be about another child: change to that child first.
    const linked = asked ? everyone().find(t => t.id === asked) : about || (specialist && params.get('child') ? { childId: child } : null);
    if (linked && linked.childId !== childId && window.RafiqFamily.canAccessId(linked.childId)) return goTo(linked);
    const all = threads(), every = [...all.current, ...all.past];
    if (asked) { chosen = every.find(t => t.id === asked)?.id || null; showChat = !!chosen; if (!chosen) problem = say('This conversation is not in your account.', 'هالمحادثة مش بحسابكم.'); }
    else if (specialist) { chosen = every.find(t => t.specialistId === specialist && t.childId === child)?.id || null; showChat = !!chosen; if (!chosen && D.specialists().some(s => s.id === specialist)) wanted = specialist; }
    else if (about) { chosen = every.find(t => t.specialistId === about.specialistId && t.childId === about.childId)?.id || null; showChat = !!chosen; }
    if (!chosen && !wanted) { chosen = (all.current[0] || all.past[0])?.id || null; if (every.length === 1 && !problem) showChat = true; }
    draw(); K.onLang(() => draw()); RafiqData.watchMessages(refresh, () => sending || !!document.querySelector('dialog[open]')); small.addEventListener('change', () => draw());
  } catch { root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
