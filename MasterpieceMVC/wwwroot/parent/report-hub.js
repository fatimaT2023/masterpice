/* SpecialistReport?booking=: the specialist's report on one side, what the family tries at home on the other.
   Rafiq's AI can explain the report in plain words (AiToolsController); it never changes it. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const K = window.RafiqServicesKit, S = window.RafiqSpecialists, T = window.RafiqAiTools, H = window.RafiqHomePractice, { el, svg } = K, { say, link, button } = S;
  const root = document.getElementById('reportHub'), params = new URLSearchParams(location.search); let child, report;
  const areas = { development: ['Development', 'النمو'], speech: ['Speech and language', 'النطق واللغة'], behaviour: ['Behaviour and attention', 'السلوك والانتباه'], emotional: ['Feelings', 'المشاعر'], learning: ['Learning', 'التعلّم'], sensory: ['Senses', 'الحواس'], feeding: ['Feeding', 'الأكل'], sleep: ['Sleep', 'النوم'], medical: ['Physical health', 'الصحة الجسدية'], genetic: ['Genetic syndromes', 'المتلازمات الوراثية'], everyday: ['Everyday life', 'الحياة اليومية'] };
  const games = { shapes: ['Shape match', 'نطابق الأشكال'], sizes: ['Big and small', 'كبير وصغير'], feelings: ['Feelings faces', 'وجوه المشاعر'] };
  const said = text => { const p = el('p', 'rp-text', text); p.dir = 'auto'; p.dataset.userContent = ''; return p; };
  function bullets(items) { const ul = el('ul', 'rp-points'); ul.dir = 'auto'; for (const x of items) { const li = el('li', '', x); li.dataset.userContent = ''; ul.append(li); } return ul; }
  const part = (title, ...content) => { const s = el('section', 'rp-part'); s.append(el('h2', '', title), ...content); return s; };

  function explain() {
    const body = el('div', 'rp-explain'), status = H.line(), kept = report.aiExplain?.[K.lang()], shut = { on: false };
    const d = S.dialog(say('The report in plain words', 'التقرير بكلام بسيط'), [body, status], () => false); d.addEventListener('close', () => { shut.on = true; });
    const show = a => { body.replaceChildren(...String(a.meaning || '').split(/\n+/).filter(Boolean).map(said)); if (a.atHome?.length) body.append(el('h3', '', say('At home this week', 'بالبيت هالأسبوع')), bullets(a.atHome)); if (a.askSpecialist?.length) body.append(el('h3', '', say('You could ask the specialist', 'ممكن تسألوا المختص')), bullets(a.askSpecialist)); status.textContent = ''; body.append(el('p', 'rp-small', say('Rafiq’s AI wrote this to make it simpler. The specialist’s report is the one to rely on.', 'رفيق كتب هالشرح بالذكاء الاصطناعي عشان يبسّط الكلام. المرجع هو تقرير المختص.'))); };
    if (kept) return show(kept); let stop;
    const ask = async () => { body.replaceChildren(); stop = T.working(status, say('Rafiq is reading the report…', 'رفيق عم يقرأ التقرير…')); try { const language = K.lang(), answer = await T.post('/parent/ai/explain-report', { reportId: report.id }); stop(); report.aiExplain = { ...report.aiExplain, [language]: answer }; if (!shut.on) show(answer); } catch (error) { stop(); status.textContent = error.message; body.replaceChildren(button('screen-flow-primary', say('Try again', 'جرّبوا مرة ثانية'), ask)); } }; ask();
  }
  function paper(others) {
    const box = el('section', 'cr-card rp-paper'), s = S.of(report), top = el('div', 'sp-top'), who = el('div', 'sp-who'), h = el('h1'), by = el('p', 'sp-job'); h.append(say('Report for ', 'تقرير '), el('bdi', '', child.name || say('your child', 'طفلكم'))); h.tabIndex = -1; by.append(el('bdi', '', S.nameOf(s)), document.createTextNode(say(', ', '، ') + S.specialtyName(s) + say(', ', '، ') + H.dateText(report))); who.append(h, by); top.append(S.face(s), who); box.append(top);
    if (others.length > 1) { const pick = el('div', 'rp-pick'); for (const r of others) { const b = button('hp-chip', H.dateText(r), () => { open(r); draw(); root.querySelector('h1').focus(); }); b.setAttribute('aria-pressed', String(r === report)); pick.append(b); } pick.setAttribute('role', 'group'); pick.setAttribute('aria-label', say('Reports', 'التقارير')); box.append(pick); }
    const ai = button('rp-ai', '', explain), words = el('span'); words.append(el('strong', '', say('Explain it in plain words', 'اشرحولي بكلام بسيط')), el('small', '', say('Rafiq reads the report and makes it simple', 'رفيق بيقرأ التقرير وبيبسّطه'))); const star = el('span', 'rp-star'); star.innerHTML = svg('star', 22); ai.append(star, words); box.append(ai);
    if (report.summary) box.append(part(say('Summary', 'الملخص'), said(report.summary))); const seen = H.texts(report.observations); if (seen.length) box.append(part(say('What the specialist noticed', 'شو لاحظ المختص'), bullets(seen)));
    const next = [report.followUp, report.nextSteps].filter(x => typeof x === 'string' && x.trim()); if (next.length) box.append(part(say('What comes next', 'شو الجاي'), ...next.map(said))); if (report.specialistNote) box.append(part(say('A note for you', 'كلمة إلكم'), said(report.specialistNote)));
    const topics = (report.areasDiscussed || []).filter(a => areas[a]); if (topics.length) { const row = el('div', 'rp-tags'); topics.forEach(a => row.append(el('span', '', say(...areas[a])))); box.append(part(say('You talked about', 'حكيتوا عن'), row)); } return box;
  }
  function home() {
    const box = el('section', 'cr-card rp-home'), status = H.line(), ideas = H.ideas(child, report); box.append(el('h2', '', say('Try it at home', 'جرّبوها بالبيت')));
    if (ideas.length) box.append(el('p', '', say('Start with one idea this week. Tell us how it goes.', 'ابدأوا بفكرة وحدة هالأسبوع، وعلّموا كيف مشيت.')), H.list(child, report, status));
    const play = (report.homeActivities || []).filter(a => a.kind === 'screen' ? games[a.id] : window.RafiqDailyMoments?.library.some(i => i.id === a.id)); if (play.length) { const row = el('div', 'rp-play'); for (const a of play) row.append(link('hp-chip', a.kind === 'screen' ? say(...games[a.id]) : K.dict(a.title), a.kind === 'screen' ? 'PlayOnScreen?game=' + encodeURIComponent(a.id) : 'DailyActivity?activity=' + encodeURIComponent(a.id))); box.append(el('h3', '', say('Games the specialist suggests', 'ألعاب بيقترحها المختص')), row); }
    box.append(H.note(child, report, status), status); const foot = el('div', 'ap-more'); foot.append(link('sp-link', say('Book again', 'احجزوا كمان مرة'), 'Booking?specialist=' + encodeURIComponent(report.specialistId)), link('sp-link', say('Ask for ongoing follow-up', 'اطلبوا متابعة مستمرة'), 'FollowUpRequest?specialist=' + encodeURIComponent(report.specialistId) + '&child=' + encodeURIComponent(child.id)), button('sp-link', say('Remind me', 'ذكّروني'), remind), link('sp-link', say('Print the report', 'اطبعوا التقرير'), '/ReportPaper?booking=' + encodeURIComponent(report.bookingId))); box.append(foot); return box;
  }
  function remind() {
    const old = H.state(child, report).reminderDate || '', input = el('input'), status = H.line(), acts = el('div', 'ap-actions'), today = new Date().toLocaleDateString('en-CA'); input.type = 'date'; input.min = today; input.value = old; input.setAttribute('aria-label', say('Reminder date', 'تاريخ التذكير'));
    const keep = async value => { if (value && value < today) { status.textContent = say('Choose a day from today on.', 'اختاروا يوم من اليوم وطالع.'); return; } if (value && value !== old && !window.RafiqMembership.state().active) { d.close(); window.RafiqMembership.prompt(say('Personal follow-up reminders are part of Plus. Your notes and report stay free.', 'التذكيرات الشخصية من ضمن اشتراك بلس. ملاحظاتكم والتقرير بيضلوا مجانًا.')); return; } try { await H.save(child, report, { reminderDate: value }); d.close(); draw(); const p = root.querySelector('.rp-home .ap-line'); p.textContent = value ? say('Saved. You will see the reminder on your home page.', 'انحفظ. بتشوفوا التذكير بالصفحة الرئيسية.') : say('The reminder was removed.', 'انشال التذكير.'); } catch (error) { status.textContent = error.message; } };
    acts.append(button('screen-flow-primary', say('Save', 'احفظوا'), () => input.value ? keep(input.value) : (status.textContent = say('Choose a day first.', 'اختاروا اليوم أول.')))); if (old) acts.append(button('screen-flow-secondary', say('Remove it', 'شيلوه'), () => keep(''))); const d = S.dialog(say('Remind me to come back to this', 'ذكّروني أرجع لهالتقرير'), [input, acts, status]);
  }
  // Remember which report is open and mark it as read, for the home page.
  function open(r) {
    report = r; if (!r) return; try { sessionStorage.setItem('rafiqSelectedReportBooking', r.bookingId); } catch { /* The address carries it too. */ }
    try { const k = 'rafiqTodaySeenReports_' + child.id, seen = S.stored(k) || [], stamp = String(r.id || r.bookingId) + '|' + String(r.createdAt || r.reportDate || ''); if (!seen.includes(stamp)) RafiqData.setItem(k, JSON.stringify([...seen, stamp].slice(-100))); if (window.RafiqSupportJourney?.active(child)) child = window.RafiqSupportJourney.seen(child, r) || child; } catch { /* Reading does not depend on it. */ }
  }
  function draw() {
    document.title = say('Specialist report | RAFIQ', 'تقرير المختص | رفيق'); const tabs = root.querySelector(':scope>.parent-records-tabs'); let view;
    if (report) { view = el('div', 'rp-top'); view.append(paper(H.reports(child)), home()); }
    else { view = el('section', 'cr-card pf-missing'); const a = el('div', 'bk-actions'); a.append(link('screen-flow-primary', say('See the appointments', 'شوفوا المواعيد'), 'Bookings')); view.append(el('h1', '', say('No report yet', 'لسا ما في تقرير')), el('p', '', say('The report comes here after a session, when the specialist sends it.', 'التقرير بيوصل هون بعد الجلسة، لما المختص يبعته.')), a); }
    root.replaceChildren(...(tabs ? [tabs] : []), view);
  }
  root.dataset.noTranslate = '';
  try {
    const kids = window.RafiqSetup.readChildren(), all = S.stored('rafiqSpecialistReports') || [], wanted = params.get('booking'), asked = all.find(r => r?.bookingId === wanted), who = asked?.childId || params.get('child') || window.RafiqFamily.selected(); child = kids.find(c => c.id === who) || kids[0]; if (!child) { location.replace('Onboarding'); return; }
    if (window.RafiqFamily.selected() !== child.id) window.RafiqFamily.select(child.id); const list = H.reports(child); open(list.find(r => r.bookingId === wanted) || (!wanted && list.find(r => r.bookingId === sessionStorage.getItem('rafiqSelectedReportBooking'))) || (wanted ? null : list[0]) || null); draw(); K.onLang(draw);
  } catch { root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
