/* "Play and observe": today's activity first, more ideas for the child's age, the saved ones and what was played.
   Every idea opens in a window with its steps; playing itself is on daily-activity.html.
   Age, readiness and plan rules come from activity-hub-model.js and are not changed here. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const api = window.RafiqActivityHub, match = window.RafiqActivityMatching, K = window.RafiqServicesKit, { el } = K, root = document.getElementById('activityHub');
  const ar = () => document.documentElement.lang !== 'en', say = (en, arabic) => ar() ? arabic : en;
  const text = s => ar() ? (window.RafiqHomeArabic?.[s] || s) : s;
  const icons = { communication: 'talk', social: 'people', fine_motor: 'blocks', thinking: 'puzzle', creativity: 'star', self_help: 'spoon' };
  const params = new URLSearchParams(location.search), PER_PAGE = 6;
  const filters = { query: '', age: 'child', goal: '' };
  let child, state, tab = ['saved', 'history'].includes(params.get('tab')) ? params.get('tab') : 'ideas', shown = PER_PAGE;

  const button = (cls, label, click) => { const b = el('button', cls, label); b.type = 'button'; b.onclick = click; return b; };
  const link = (label, href, cls = 'screen-flow-secondary') => { const a = el('a', cls, label); a.href = href; return a; };
  const day = value => new Date(String(value).length === 10 ? value + 'T12:00:00' : value).toLocaleDateString(ar() ? 'ar-JO-u-nu-latn' : 'en-GB', { day: 'numeric', month: 'long' });
  const note = message => { const box = document.getElementById('hubStatus'); box.textContent = message; box.hidden = !message; };
  function ages(item) {
    const from = item.minMonths, to = item.maxMonthsExclusive, years = n => n % 12 === 0 && n >= 24;
    if (years(from) && years(to)) return ar() ? `${from / 12}–${to / 12} سنين` : `${from / 12}–${to / 12} years`;
    return ar() ? `${from}–${to} شهر` : `${from}–${to} months`;
  }

  // ---- header: today's activity, and screen games beside it ----
  function hero() {
    const box = el('header', 'cr-card pl-hero'), today = state.today, item = today.item, age = state.context.chronological;
    box.append(el('h1', '', say('Play with ', 'نلعب مع ') + (child.name || say('your child', 'طفلكم'))));
    const main = el('section', 'pl-today'), copy = el('div'), actions = el('div', 'pl-actions'), row = item && state.items.find(r => r.item.id === item.id);
    if (item) {
      copy.append(el('p', 'pl-kicker', row?.savedToday ? say('You played today ✓', 'لعبتوا اليوم ✓') : say('Today’s activity', 'نشاط اليوم')), el('h2', '', text(item.title)), el('p', '', text(item.insight)));
      if (!row?.savedToday) actions.append(link(say('Start playing', 'يلا نلعب'), 'daily-activity.html', 'screen-flow-primary'));
      else actions.append(link(say('Open it again', 'افتحوه كمان مرة'), 'daily-activity.html', 'screen-flow-secondary'));
      if (row) actions.append(button('pl-link', say('See the steps', 'شوفوا الخطوات'), () => openIdea(row)));
    } else if (today.reason === 'needs-due-date') {
      copy.append(el('h2', '', say('One detail is missing', 'ناقصنا معلومة وحدة')), el('p', '', say('Add the expected due date, so activities fit the corrected age.', 'أضيفوا موعد الولادة المتوقع، لتكون الأنشطة على قد العمر المصحّح.')));
      actions.append(link(say('Open child details', 'افتحوا بيانات الطفل'), 'child-profile.html', 'screen-flow-primary'));
    } else {
      copy.append(el('h2', '', say('No activity fits today', 'ما في نشاط مناسب اليوم')), el('p', '', state.context.supported ? say('Look through the ideas below, or update what your child can do now.', 'شوفوا الأفكار تحت، أو حدّثوا شو بيقدر طفلكم يعمل هلّق.') : say('Activities cover birth until the seventh birthday.', 'الأنشطة من الولادة لعيد الميلاد السابع.')));
    }
    copy.append(actions); main.append(K.icon(icons[item?.targetSkill] || 'heart', 'pl-art', 62), copy);
    const screen = el('section', 'pl-screen'), ready = (age?.totalMonths ?? 0) >= 24;
    screen.append(K.icon('puzzle', 'pl-icon', 22), el('h2', '', say('Play on screen', 'نلعب على الشاشة')), el('p', '', ready ? say('Short games for two, with no timer and no score.', 'ألعاب قصيرة تلعبوها سوا، بدون وقت ولا علامات.') : say('Screen games start from 2 years. Real play is best for now.', 'ألعاب الشاشة بتبلّش من سنتين. هلّق اللعب الحقيقي أحسن.')));
    if (ready) screen.append(link(say('Choose a game', 'اختاروا لعبة'), 'play-on-screen.html'));
    const grid = el('div', 'pl-hero-grid'); grid.append(main, screen); box.append(grid);
    return box;
  }

  // ---- ideas ----
  function heart(row, withLabel) {
    const b = button(withLabel ? 'pl-link pl-save' : 'pl-heart', undefined, () => {
      try { api.toggle(child, row.item.id); state = api.view(child); note(''); render(); if (withLabel) openIdea(state.items.find(r => r.item.id === row.item.id)); else document.querySelector(`[data-activity="${row.item.id}"] .pl-heart`)?.focus(); }
      catch { note(say('This could not be saved. Please try again.', 'ما زبط الحفظ. جرّبوا كمان مرة.')); }
    });
    const label = row.saved ? say('Remove from saved', 'شيلوه من المحفوظات') : say('Save for later', 'احفظوه لبعدين');
    b.innerHTML = K.svg('heart', 20); b.setAttribute('aria-pressed', String(row.saved));
    if (withLabel) b.append(el('span', '', label)); else b.setAttribute('aria-label', label + ': ' + text(row.item.title));
    return b;
  }
  function card(row) {
    const { item } = row, box = el('article', 'pl-card'), open = button('pl-open', undefined, () => openIdea(row)), copy = el('span', 'pl-copy');
    box.dataset.activity = item.id;
    copy.append(el('strong', '', text(item.title)), el('small', '', text(match.skills[item.targetSkill])));
    const played = state.history.some(r => r.activityId === item.id), tag = !row.inAge ? ages(item) : !row.suitable ? say('Not suggested now', 'مش مقترح هلّق') : !row.readable ? 'Plus' : played ? say('Played ✓', 'لعبتوه ✓') : '';
    if (tag) copy.append(el('span', 'pl-tag' + (tag === 'Plus' ? ' is-plus' : ''), tag));
    open.append(K.icon(icons[item.targetSkill] || 'heart', 'pl-icon', 22), copy); box.append(open, heart(row));
    return box;
  }
  function ideas(host) {
    const tools = el('form', 'pl-filters'), search = el('input'), age = el('select'), goal = el('select'); tools.setAttribute('role', 'search'); tools.onsubmit = e => e.preventDefault();
    search.type = 'search'; search.value = filters.query; search.maxLength = 100; search.placeholder = say('Search activities', 'دوّروا على نشاط'); search.setAttribute('aria-label', search.placeholder);
    const option = (select, value, label) => { const o = el('option', '', label); o.value = value; select.append(o); };
    age.setAttribute('aria-label', say('Age', 'العمر')); option(age, 'child', say('For my child', 'لطفلي')); option(age, 'all', say('All ages', 'كل الأعمار')); age.value = filters.age;
    goal.setAttribute('aria-label', say('Skill', 'المهارة')); option(goal, '', say('All skills', 'كل المهارات')); for (const [key, label] of Object.entries(match.skills)) option(goal, key, text(label)); goal.value = filters.goal;
    const list = el('div', 'pl-grid'), foot = el('div', 'pl-foot');
    function draw() {
      const rows = api.filter(state.items, { ...filters, tab: 'browse' }).filter(r => filters.query || filters.age === 'all' || (r.suitable && r.item.id !== state.today.item?.id));
      list.replaceChildren(...rows.slice(0, shown).map(card));
      if (!rows.length) list.append(el('p', 'pl-none', say('Nothing matches. Try all ages or another skill.', 'ما في نتائج. جرّبوا كل الأعمار أو مهارة ثانية.')));
      foot.replaceChildren();
      if (rows.length > shown) foot.append(button('screen-flow-secondary', say('Show more', 'اعرضوا كمان'), () => { shown += PER_PAGE; draw(); }));
      if (!state.active && rows.some(r => r.suitable && !r.readable)) { const p = el('p', '', say('Today’s activity is always free. The rest open with Plus. ', 'نشاط اليوم دايمًا مجاني، والباقي بيفتح مع Plus. ')); p.append(link(say('See Plus', 'شوفوا Plus'), 'subscription.html', 'pl-inline')); foot.append(p); }
    }
    search.oninput = () => { filters.query = search.value; shown = PER_PAGE; draw(); };
    age.onchange = () => { filters.age = age.value; shown = PER_PAGE; draw(); }; goal.onchange = () => { filters.goal = goal.value; shown = PER_PAGE; draw(); };
    const fit = button('pl-link pl-fit-open', say('What suits ', 'شو بيناسب ') + (child.name || say('your child', 'طفلكم')) + say('?', '؟'), openFit);
    tools.append(search, age, goal, fit); host.append(tools, list, foot); draw();
  }
  function saved(host) {
    const rows = state.items.filter(r => r.saved), list = el('div', 'pl-grid');
    list.append(...rows.map(card)); if (!rows.length) list.append(el('p', 'pl-none', say('Tap the heart on an idea you like, and it waits for you here.', 'اكبسوا القلب على أي فكرة عجبتكم، وبتلاقوها هون.')));
    host.append(list);
  }
  function history(host) {
    const list = el('ul', 'pl-history'), rows = state.history;
    for (const r of rows.slice(0, shown)) {
      const li = el('li'), copy = el('div'), screen = r.type === 'screen-play', row = state.items.find(i => i.item.id === r.activityId);
      const result = screen ? (r.outcome === 'later' ? say('Stopped early', 'وقّفنا بكير') : say('Played on screen', 'لعبنا على الشاشة')) : ({ tried: say('We tried it', 'جرّبناه'), later: say('Left for later', 'تركناه لبعدين'), 'not-for-us': say('Not for us', 'مش مناسب إلنا') })[r.outcome] || say('Noted', 'ملاحظة');
      copy.append(el('strong', '', text(r.activityTitle || row?.item.title || say('Activity', 'نشاط'))), el('small', '', day(r.day || r.createdAt) + ' · ' + result));
      const seen = (Array.isArray(r.noticed) ? r.noticed : []).map(k => window.RafiqPlayKit?.noticedLabel(k)).filter(Boolean);
      if (seen.length) copy.append(el('small', 'pl-seen', seen.join(' · ')));
      if (r.note) { const p = el('p', '', r.note); p.setAttribute('data-user-content', ''); copy.append(p); }
      li.append(K.icon(screen ? 'puzzle' : icons[row?.item.targetSkill] || 'heart', 'pl-icon', 22), copy);
      if (screen) li.append(link(say('Play again', 'العبوا كمان مرة'), 'play-on-screen.html?game=' + encodeURIComponent(String(r.activityId).replace(/^screen-/, '')), 'pl-link')); else if (row) li.append(button('pl-link', say('Steps', 'الخطوات'), () => openIdea(row)));
      list.append(li);
    }
    host.append(rows.length ? list : el('p', 'pl-none', say('After you play and save how it went, it appears here.', 'بعد ما تلعبوا وتحفظوا كيف كانت، بتطلع هون.')));
    if (rows.length > shown) { const foot = el('div', 'pl-foot'); foot.append(button('screen-flow-secondary', say('Show more', 'اعرضوا كمان'), () => { shown += PER_PAGE; render(); })); host.append(foot); }
  }

  // ---- one idea ----
  const dialog = el('dialog', 'cr-dialog pl-dialog'); dialog.dataset.noTranslate = ''; dialog.setAttribute('aria-labelledby', 'ideaTitle'); document.body.append(dialog);
  dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });
  function openIdea(row) {
    const { item } = row, head = el('div', 'cr-dialog-head'), top = el('div'), title = el('h2', '', text(item.title)), close = button('cr-close', '×', () => dialog.close());
    title.id = 'ideaTitle'; title.tabIndex = -1; close.setAttribute('aria-label', say('Close', 'إغلاق'));
    top.append(title, el('p', '', text(match.skills[item.targetSkill]) + ' · ' + text(item.duration))); head.append(top, close);
    const body = [head, el('p', 'pl-insight', text(item.insight))], actions = el('div', 'pl-actions');
    if (!row.inAge || !row.suitable) body.push(el('p', 'pl-box', !row.inAge ? say('This idea is for ages ', 'هالفكرة لعمر ') + ages(item) + '.' : say('Not suggested now, from your child’s readiness or because you chose “Not for us”.', 'مش مقترح هلّق، حسب جاهزية طفلكم أو لأنكم اخترتوا «مش مناسب إلنا».')));
    else if (!row.readable) { body.push(el('p', 'pl-box', say('This one opens with Plus. Today’s activity is free.', 'هالنشاط بيفتح مع Plus. نشاط اليوم مجاني.'))); actions.append(link(say('See Plus', 'شوفوا Plus'), 'subscription.html', 'screen-flow-primary')); }
    else {
      const steps = el('ol'); steps.append(...item.steps.map(s => el('li', '', text(s))));
      body.push(steps, el('p', 'pl-box', text(item.care)));
      actions.append(link(say('Start playing', 'يلا نلعب'), 'daily-activity.html' + (row.isToday ? '' : '?activity=' + encodeURIComponent(item.id)), 'screen-flow-primary'));
    }
    actions.append(heart(row, true)); body.push(actions);
    if (row.readable && /^https:\/\//.test(item.sourceUrl)) { const source = link(say('Where this idea comes from', 'من وين هالفكرة'), item.sourceUrl, 'pl-source'); source.target = '_blank'; source.rel = 'noopener noreferrer'; body.push(source); }
    dialog.replaceChildren(...body); if (!dialog.open) dialog.showModal(); title.focus();
  }

  function openFit() { window.RafiqActivityFit.open(child, () => { note(say('Saved. The ideas now follow your choices.', 'انحفظت. الأفكار صارت حسب اختياراتكم.')); start(); }); }

  function render() {
    state = api.view(child);
    document.title = say('Play and observe | RAFIQ', 'نلعب ونلاحظ | رفيق');
    const status = document.getElementById('hubStatus') || el('p', 'pl-status'); status.id = 'hubStatus'; status.setAttribute('role', 'status'); status.hidden = !status.textContent;
    const box = el('section', 'cr-card pl-list'), tabs = el('div', 'pl-tabs'); tabs.setAttribute('role', 'group'); tabs.setAttribute('aria-label', say('Activities', 'الأنشطة'));
    const counts = { saved: state.items.filter(r => r.saved).length, history: state.history.length };
    for (const [id, label] of [['ideas', say('More ideas', 'أفكار ثانية')], ['saved', say('Saved', 'المحفوظات')], ['history', say('What we played', 'شو لعبنا')]]) {
      const b = button('', label, () => { tab = id; shown = PER_PAGE; render(); document.querySelector('.pl-tabs [aria-pressed=true]').focus({ preventScroll: true }); });
      if (counts[id]) b.append(el('span', '', String(counts[id]))); b.setAttribute('aria-pressed', String(tab === id)); tabs.append(b);
    }
    box.append(tabs); ({ ideas, saved, history })[tab](box);
    const parts = [hero(), status, box];
    // Tools for a family that chose autism support.
    if (window.RafiqSupportJourney?.active(child)) { const more = el('p', 'pl-tools', say('Also for you: ', 'وكمان إلكم: ')); more.append(link(say('Visual routines', 'روتين بالصور'), 'support-tools.html?tool=boards', 'pl-inline'), ' · ', link(say('Get to know my child', 'تعرّفوا على طفلي'), 'about-me.html', 'pl-inline')); parts.push(more); }
    const stations = root.querySelector(':scope>.parent-records-tabs'); root.dataset.noTranslate = '';
    root.replaceChildren(...(stations ? [stations] : []), ...parts);
  }
  function start() {
    try { render(); } catch { root.append(el('p', 'cr-card', say('The activities could not be opened. Your records are safe; please reload the page.', 'ما قدرنا نفتح الأنشطة. سجلاتكم محفوظة، حدّثوا الصفحة.'))); }
  }
  const children = window.RafiqSetup.readChildren();
  child = children.find(c => c.id === window.RafiqFamily.selected()) || children[0];
  if (!child) { location.replace('onboarding.html'); return; }
  start();
  const requested = state?.items.find(r => r.item.id === params.get('activity')); if (requested) openIdea(requested);
  if (params.has('fit')) openFit();
  new MutationObserver(() => { dialog.close(); start(); }).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
});
