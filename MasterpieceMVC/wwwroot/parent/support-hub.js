/* support-areas.html: two ways to start (a worry, a diagnosis), then the 11 areas. Choosing an area, a search
   or the diagnosis door shows its topics in the same place; one topic opens in a window (also from ?topic=). Browsing saves nothing. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const data = window.RafiqSupportCatalog, services = window.RafiqParentExperience.services, K = window.RafiqServicesKit, { el, svg, t } = K, root = document.getElementById('supportHub'), params = new URLSearchParams(location.search);
  const say = (en, arabic) => K.lang() === 'ar' ? arabic : en;
  const button = (cls, label, click) => { const b = el('button', cls, label); b.type = 'button'; b.onclick = click; return b; };
  const link = (cls, label, href) => { const a = el('a', cls, label); a.href = href; return a; };
  // What a parent gets from each shared service, in one line. Specialists and the concern questions are the window's buttons.
  const lines = {
    passport: ['Interests, preferences and ways of communicating.', 'شو بيحب طفلكم، وشو بيريحه، وكيف بيتواصل.'], routines: ['A simple “first, then” board with pictures.', 'لوحة صور بسيطة: «أولًا، بعدين».'],
    sensory: ['Write down what feels comfortable.', 'اكتبوا الأشياء اللي بتريح طفلكم.'], play: ['An activity for your child’s age.', 'نشاط على قد عمر طفلكم.'], growth: ['Save what you notice, with its date.', 'احفظوا ملاحظاتكم مع تاريخها.'],
    health: ['Measurements, vaccines and health notes.', 'القياسات والمطاعيم والملاحظات الصحية.'], sleep: ['Write what happens at bedtime and at night.', 'اكتبوا شو بيصير وقت النوم وبالليل.'], feeding: ['Write what happens at mealtimes.', 'اكتبوا شو بيصير وقت الأكل.'], appointments: ['Your sessions and their reports.', 'جلساتكم وتقاريرها.']
  };
  const icons = { passport: 'child', routines: 'calendar', sensory: 'smile', play: 'blocks', growth: 'note', health: 'heart', sleep: 'moon', feeding: 'spoon', appointments: 'calendar' };
  let child, chosen = [], view = null, query = '', missing = false, shown = null;

  const areaOf = topic => data.categories.find(c => c.id === topic.category);
  const childName = () => child?.name || say('your child', 'طفلكم');
  const autism = () => window.RafiqSupportJourney.active(child);
  const discovery = () => 'support-discovery.html' + (child ? '?child=' + encodeURIComponent(child.id) + '&return=profile' : '');
  function topics() {
    if (query.trim()) return data.search({ query });
    if (view === 'child') return data.topics.filter(x => chosen.includes(x.id));
    if (view === 'diagnosis') return data.search({ type: 'diagnosis' });
    return view ? data.search({ category: view }) : [];
  }
  function address() {
    const next = new URLSearchParams(); if (view === 'diagnosis') next.set('type', view); else if (view && view !== 'child') next.set('category', view);
    history.replaceState(null, '', location.pathname + (next.size ? '?' + next : ''));
  }
  function pick(value) {
    const from = view; view = value; query = ''; missing = false; root.querySelector('.su-search input').value = ''; address(); list();
    const card = root.querySelector('.su-topics'), top = card.getBoundingClientRect().top; if (value && (top < 0 || top > innerHeight * .6)) card.scrollIntoView({ block: 'start', behavior: matchMedia('(prefers-reduced-motion:reduce)').matches ? 'auto' : 'smooth' });
    (value ? root.querySelector('.su-result h2') : root.querySelector('.su-area[data-area="' + from + '"]') || root.querySelector('.su-area'))?.focus({ preventScroll: true });
  }

  function door(cls, icon, title, text, go, href) {
    const box = href ? link('su-door ' + cls, undefined, href) : button('su-door ' + cls, undefined, () => pick('diagnosis'));
    const icn = el('span', 'su-door-icon'), copy = el('span', 'su-door-copy'); icn.innerHTML = svg(icon, 34);
    copy.append(el('strong', '', title), el('span', '', text), el('b', '', go)); box.append(icn, copy); return box;
  }
  function draw() {
    document.title = say('Support | RAFIQ', 'الدعم | رفيق');
    const hero = el('section', 'cr-card su-hero'), doors = el('div', 'su-doors');
    hero.append(el('h1', '', say('How can we help ' + childName() + '?', 'كيف بنقدر نساعد ' + childName() + '؟')));
    doors.append(door('is-worry', 'talk', say('Something worries us', 'في إشي مقلقنا'), say('Tell Rafiq in your words, and get clear steps.', 'احكوا لرفيق بكلماتكم، وبيقترح عليكم خطوات واضحة.'), say('Start', 'ابدأوا'), 'screening.html'),
      autism() ? door('is-diagnosis', 'heart', say('Our daily tools', 'أدواتنا اليومية'), say('Your autism support journey: visits, home practice and follow-up.', 'مسار دعم التوحد: الزيارات، والتدريب بالبيت، والمتابعة.'), say('Open', 'افتحوا'), 'support-journey.html')
        : door('is-diagnosis', 'steth', say('We have a diagnosis', 'عنا تشخيص'), say('Autism, ADHD, Down syndrome and more.', 'توحد، فرط حركة، متلازمة داون وغيرها.'), say('See the topics', 'شوفوا المواضيع')));
    hero.append(doors);

    const card = el('section', 'cr-card su-topics'), head = el('div', 'su-head'), search = el('label', 'su-search'), input = el('input'), areas = el('div', 'su-areas'), result = el('div', 'su-result');
    input.type = 'search'; input.maxLength = 120; input.value = query; input.placeholder = say('Search: sleep, speech, eating…', 'ابحثوا: نوم، نطق، أكل…'); input.setAttribute('aria-label', say('Search topics', 'ابحثوا بالمواضيع')); input.oninput = () => { query = input.value; missing = false; list(); };
    search.innerHTML = '<svg viewBox="0 0 24 24" width="19" height="19" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-4-4"/></svg>'; search.append(input);
    head.append(el('h2', '', say('Or choose a topic', 'أو اختاروا موضوع')), search);
    areas.setAttribute('role', 'group'); areas.setAttribute('aria-label', say('Support areas', 'مجالات الدعم'));
    const area = (id, icon, label) => { const b = button('su-area', undefined, () => pick(id)), i = el('span', 'su-area-icon'); i.innerHTML = svg(icon, 21); b.dataset.area = id; b.append(i, el('span', '', label)); areas.append(b); };
    if (chosen.length) area('child', 'star', say('For ' + childName(), 'لـ' + childName()));
    for (const c of data.categories) area(c.id, c.icon, t(c.title));
    card.append(head, areas, result);
    const tabs = root.querySelector(':scope>.parent-records-tabs'); root.replaceChildren(...(tabs ? [tabs] : []), hero, card); list();
  }
  function list() {
    const box = root.querySelector('.su-result'), searching = query.trim(), items = topics(), area = data.categories.find(c => c.id === view); box.replaceChildren();
    root.querySelector('.su-areas').hidden = !!(searching || view);
    const status = el('p', 'su-status'); status.setAttribute('role', 'status'); box.append(status);
    if (missing) { status.textContent = say('We could not find that topic. Choose an area to see what is available.', 'ما لقينا هالموضوع. اختاروا مجال لتشوفوا الموجود.'); return; }
    if (!searching && !view) return;
    const all = button('su-link su-back', say('All areas', 'كل المجالات'), () => pick(null)); const bar = el('div', 'su-bar'); bar.append(all); box.prepend(bar);
    if (!items.length) { status.textContent = say('Nothing matches. Try another word or choose an area.', 'ما في إشي مطابق. جرّبوا كلمة ثانية أو اختاروا مجال.'); return; }
    const title = el('h2', '', searching ? say('Search results', 'نتائج البحث') : view === 'child' ? say('Chosen for ' + childName(), 'اخترتوها لـ' + childName()) : view === 'diagnosis' ? say('Diagnoses', 'التشخيصات') : t(area.title)); title.tabIndex = -1; status.remove(); bar.prepend(title);
    const grid = el('div', 'su-grid');
    for (const topic of items) {
      const b = button('su-topic', undefined, () => open(topic)), i = el('span', 'su-area-icon'), copy = el('span', 'su-topic-copy'); i.innerHTML = svg(areaOf(topic).icon, 21); copy.append(el('strong', '', t(topic.title)), el('small', '', t(topic.about)));
      if (view !== 'child' && chosen.includes(topic.id)) copy.append(el('em', '', say('Chosen for ' + childName(), 'اخترتوه لـ' + childName()))); b.dataset.topic = topic.id; b.append(i, copy); grid.append(b);
    }
    box.append(grid);
    if (view === 'child' || view === 'diagnosis') box.append(link('su-link', say('Update ' + childName() + '’s support choices', 'عدّلوا اختيارات الدعم لـ' + childName()), discovery()));
  }
  function open(topic) {
    shown = topic;
    const area = areaOf(topic), dialog = el('dialog', 'cr-dialog su-dialog'), head = el('div', 'cr-dialog-head'), copy = el('div'), title = el('h2', '', t(topic.title)), close = button('cr-close', '×', () => dialog.close()), rows = el('div', 'su-rows'), actions = el('div', 'su-actions');
    title.id = 'supportTopicTitle'; title.tabIndex = -1; dialog.setAttribute('aria-labelledby', title.id); dialog.dataset.noTranslate = ''; close.setAttribute('aria-label', say('Close', 'إغلاق'));
    copy.append(title, el('p', 'su-about', t(topic.about))); head.append(copy, close); dialog.append(head);
    const row = (icon, name, line, href) => { const a = link('su-row', undefined, href), i = el('span', 'su-area-icon'), text = el('span', 'su-topic-copy'); i.innerHTML = svg(icon, 21); text.append(el('strong', '', name), el('small', '', line)); a.append(i, text); rows.append(a); };
    // The three autism tools open once the family records the diagnosis, so until then they are one row.
    const tools = topic.services.filter(id => lines[id]), locked = autism() ? [] : tools.filter(id => ['passport', 'routines', 'sensory'].includes(id));
    for (const id of tools) if (!locked.includes(id)) row(icons[id], t(services[id][0]), say(...lines[id]), services[id][2]);
    if (locked.length) row('lock', say('Child card, picture routines and preferences', 'بطاقة الطفل، وروتين بالصور، والتفضيلات'), say('They open after you record the diagnosis in the support questions. Go to the questions.', 'بيفتحوا بعد ما تسجّلوا التشخيص بأسئلة الدعم. روحوا للأسئلة.'), discovery());
    if (rows.children.length) dialog.append(el('h3', '', say('What you can do now', 'شو بتقدروا تعملوا هلّق')), rows);
    const diagnosis = topic.type === 'diagnosis', ask = link('', say('Tell Rafiq about it', 'احكوا لرفيق عنها'), 'screening.html?area=' + encodeURIComponent(area.id)), find = link('', say('Find a specialist', 'لاقوا مختص'), 'specialists.html?specialty=' + encodeURIComponent(topic.specialty));
    const order = diagnosis ? [find, ask] : [ask, find]; order[0].className = 'screen-flow-primary'; order[1].className = 'screen-flow-secondary'; actions.append(...order);
    dialog.append(actions, el('p', 'su-note', say('This is a guide to what can help. It is not a diagnosis.', 'هاد دليل للأشياء اللي بتساعد، مش تشخيص.')));
    dialog.addEventListener('close', () => { dialog.remove(); if (shown === topic) shown = null; }); dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });
    document.body.append(dialog); dialog.showModal(); title.focus();
  }

  root.dataset.noTranslate = '';
  try {
    const children = window.RafiqSetup.readChildren(), wanted = params.get('child') || window.RafiqFamily.selected(); child = children.find(c => c.id === wanted) || children[0]; if (child) window.RafiqFamily.select(child.id);
    try { const D = window.RafiqSupportDiscovery, d = child && (child.supportDiscovery || D.fromChild(child)); chosen = d ? [...D.allTopics(d)] : []; } catch { chosen = []; }
    const topic = data.topics.find(x => x.id === params.get('topic')), category = data.categories.find(c => c.id === params.get('category'));
    missing = params.has('topic') && !topic; view = topic ? topic.category : category ? category.id : params.get('type') === 'diagnosis' ? 'diagnosis' : chosen.length ? 'child' : null;
    draw(); if (topic) open(topic); K.onLang(() => { const again = shown; document.querySelector('.su-dialog')?.remove(); draw(); if (again) open(again); });
  } catch { root.append(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
