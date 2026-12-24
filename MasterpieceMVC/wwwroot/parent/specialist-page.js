/* specialist-profile.html?specialist=: who the specialist is on one side, the nearest free times and the two next steps on the other.
   Anything the specialist has not filled in is left out instead of showing an empty heading. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const K = window.RafiqServicesKit, S = window.RafiqSpecialists, start = window.RafiqSupportStart, { el, svg } = K, { say, link, button } = S, root = document.getElementById('specialistPage'), params = new URLSearchParams(location.search);
  let child = null, s = null;
  const own = (tag, cls, text) => { const n = el(tag, cls, text); n.setAttribute('data-user-content', ''); n.dir = 'auto'; return n; };
  const card = (title, ...content) => { const c = el('section', 'cr-card pf-card'); c.append(el('h2', '', title), ...content); return c; };

  function intro(pub) {
    const box = el('section', 'cr-card pf-main'), top = el('div', 'sp-top'), who = el('div', 'sp-who'), rating = S.stars(s), facts = el('ul', 'sp-facts');
    const h = el('h1', '', S.nameOf(s)); h.setAttribute('data-user-content', ''); who.append(h, el('p', 'sp-job', S.specialtyName(s))); top.append(S.face(s), who); if (rating) top.append(rating); box.append(top);
    const fact = (icon, text) => { if (!text) return; const li = el('li'); li.innerHTML = svg(icon, 18); li.append(el('span', '', text)); facts.append(li); };
    fact('check', S.years(s)); fact('home', S.typesText(s)); fact('talk', S.languagesText(s)); fact('child', pub.ageGroups); box.append(facts);
    if (s.bio) box.append(own('p', 'pf-bio', s.bio));
    const words = (title, text) => { const d = el('div', 'pf-words'); d.append(el('h2', '', title), typeof text === 'string' ? own('p', '', text) : text); box.append(d); };
    if (pub.approach) words(say('How they work with children', 'طريقة الشغل مع الأطفال'), pub.approach); if (pub.firstSession) words(say('What happens in the first session', 'شو بصير بأول جلسة'), pub.firstSession);
    if (!pub.approach && !pub.firstSession) { const steps = el('ol', 'pf-steps'); for (const x of [say('Choose a time and send a request. You can add a note.', 'اختاروا وقت وابعتوا طلب. وبتقدروا تكتبوا ملاحظة.'), say('You get a reply: accepted, or another time.', 'بيوصلكم الرد: موافقة، أو وقت ثاني.'), say('You pay with CliQ, then meet.', 'بتدفعوا بكليك، وبعدها بتلتقوا.')]) steps.append(el('li', '', x)); words(say('How booking works', 'كيف بصير الحجز'), steps); }
    const list = el('dl', 'pf-list'), pair = (k, v, mine) => { if (!v) return; const d = el('div'), dd = mine ? own('dd', '', v) : el('dd', '', v); d.append(el('dt', '', k), dd); list.append(d); };
    pair(say('Qualification', 'المؤهل'), s.qualification, true); pair(say('Licence number', 'رقم الرخصة'), s.licenseNumber, true);
    pair(say('Accepted on Rafiq', 'انقبل على رفيق'), s.approvedAt && Number.isFinite(Date.parse(s.approvedAt)) ? new Date(s.approvedAt).toLocaleDateString(S.locale(), { day: 'numeric', month: 'long', year: 'numeric' }) : ''); if (list.childElementCount) box.append(list);
    return box;
  }
  function side(pub) {
    const box = el('aside', 'cr-card pf-side'), days = S.days(s.id, 3), line = el('dl', 'sp-line'), pair = (k, v) => { const d = el('div'); const dd = el('dd'); dd.append(el('bdi', '', v)); d.append(el('dt', '', k), dd); line.append(d); };
    box.append(el('h2', '', say('Book a session', 'احجزوا جلسة')));
    if (days.length) {
      const list = el('div', 'pf-times'); box.append(el('p', '', say('Nearest free times. Choose one, or see them all.', 'أقرب المواعيد الفاضية. اختاروا واحد، أو شوفوا الكل.')));
      for (const day of days) { const time = day.times[0], b = button('pf-time', '', () => S.book(s, day, time)); b.append(el('span', '', S.dayText(day)), el('strong', '', S.timeText(time.slot))); list.append(b); }
      box.append(list);
    } else box.append(el('p', '', say('No free times right now. New ones appear here when they open.', 'ما في مواعيد فاضية هلأ. بس ينفتح موعد جديد بتلاقوه هون.')));
    pair(say('Session', 'الجلسة'), S.priceText(s)); if (pub.duration) pair(say('Length', 'المدة'), pub.duration); box.append(line);
    const actions = el('div', 'pf-actions'); if (days.length) actions.append(button('screen-flow-primary', say('See all free times', 'كل المواعيد الفاضية'), () => S.book(s))); else actions.append(link('screen-flow-primary', say('Other specialists', 'مختصين ثانيين'), 'specialists.html'));
    actions.append(link('screen-flow-secondary', say('Request follow-up', 'اطلبوا متابعة'), 'follow-up-request.html?specialist=' + encodeURIComponent(s.id))); box.append(actions, el('p', 'pf-small', say('Follow-up lets you exchange messages between sessions.', 'المتابعة بتخليكم تتراسلوا بين الجلسات.')));
    return box;
  }
  function details(pub) {
    const grid = el('div', 'pf-grid'), words = (title, text) => { if (text) grid.append(card(title, own('p', '', text))); };
    words(say('Where', 'المكان'), pub.clinic); words(say('Changing or cancelling', 'تغيير الموعد أو إلغاؤه'), pub.cancellation);
    if (pub.video) {
      const open = link('sp-link', say('Open the video in a new tab', 'افتحوا الفيديو بصفحة جديدة'), pub.video), c = card(say('Introduction video', 'فيديو تعريفي')); open.target = '_blank'; open.rel = 'noopener noreferrer';
      if (/\.(mp4|webm)(?:[?#]|$)/i.test(pub.video)) { const v = el('video', 'pf-video'); v.controls = true; v.preload = 'metadata'; v.src = pub.video; c.append(v); } c.append(open); grid.append(c);
    }
    if (pub.certificates.length) {
      const list = el('ul', 'pf-certs'); for (const x of pub.certificates) { const li = el('li'), a = own('a', 'sp-link', x.title); a.href = x.url; a.target = '_blank'; a.rel = 'noopener noreferrer'; if (x.url.startsWith('data:')) a.download = x.title; li.append(a); list.append(li); }
      grid.append(card(say('Certificates', 'الشهادات'), list, el('p', 'pf-small', say('Shared by the specialist.', 'منشورة من المختص.'))));
    }
    return grid.childElementCount ? grid : null;
  }
  function draw() {
    const tabs = root.querySelector(':scope>.parent-records-tabs'), out = tabs ? [tabs] : [];
    if (!s) {
      document.title = say('Specialist | RAFIQ', 'المختص | رفيق'); const box = el('section', 'cr-card pf-missing');
      box.append(el('h1', '', say('This specialist is not available now', 'هالمختص مش متاح هلأ')), el('p', '', say('You can choose someone else from the list.', 'بتقدروا تختاروا حدا ثاني من القائمة.')), link('screen-flow-primary', say('Find a specialist', 'لاقوا مختص'), 'specialists.html')); root.replaceChildren(...out, box); return;
    }
    document.title = S.nameOf(s) + say(' | RAFIQ', ' | رفيق'); const pub = window.RafiqSpecialistPublic.normalize(s.publicProfile), top = el('div', 'pf-top'), more = details(pub); top.append(intro(pub), side(pub)); out.push(top); if (more) out.push(more);
    if (child && start.enabled(child)) { const p = el('p', 'sp-help', say('Not sure what to ask? ', 'مش عارفين شو تسألوا؟ ')); p.append(link('sp-link', say('Questions to ask the specialist', 'أسئلة تسألوها للمختص'), 'start-guide.html?child=' + encodeURIComponent(child.id) + '#questions')); out.push(p); }
    root.replaceChildren(...out);
  }

  root.dataset.noTranslate = '';
  try {
    const children = window.RafiqSetup.readChildren(), wanted = params.get('child') || window.RafiqFamily.selected(); child = children.find(c => c.id === wanted) || children[0] || null; if (child && params.get('child')) window.RafiqFamily.select(child.id);
    s = window.RafiqSpecialistPublic.find(params.get('specialist')); draw(); K.onLang(draw);
  } catch { root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
