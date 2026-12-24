/* First steps after a diagnosis: small steps by period, which specialist can help, and the questions to ask.
   One part is open at a time (#questions, #specialists). The texts are in support-start-content.js. */
(() => {
  'use strict';
  const X = window.RafiqSpace, { el, svg } = window.RafiqServicesKit, S = window.RafiqSpecialists, { say, button } = S, M = window.RafiqSupportStart, C = window.RafiqSupportStartContent, J = window.RafiqSupportJourney;
  const PARTS = [['steps', 'Small steps', 'خطوات صغيرة'], ['specialists', 'Who can help?', 'مين بيساعد؟'], ['questions', 'Questions to ask', 'أسئلة تسألوها']];
  const t = (block, key) => { const v = block[S.ar() ? 'ar' : 'en']; return (key ? v[key] : v).replaceAll('{name}', X.nm()); };
  // The help text often repeats the title first; the page shows it once.
  const help = step => { const title = t(step, 'title'), text = t(step, 'help'), rest = text.startsWith(title) ? text.slice(title.length).replace(/^[.:،,]\s*/, '') : text; return rest.charAt(0).toUpperCase() + rest.slice(1); };
  const fromHash = () => PARTS.find(([k]) => '#' + k === location.hash)?.[0]; let part = fromHash() || 'steps', open = null, line;
  const go = key => { part = key; history.replaceState(null, '', location.pathname + location.search + (key === 'steps' ? '' : '#' + key)); X.paint(); };
  // Saves in the background; the page is drawn again with what was really kept.
  async function save(patch, focus) { try { await X.keep(c => M.save(c, patch)); } catch (error) { X.tell(X.friendly(error), true); } X.paint(); if (focus) document.getElementById(focus)?.focus({ preventScroll: true }); }
  async function toSpecialists(href) { try { await X.keep(c => J.save(M.save(c, { directoryVisitedAt: new Date().toISOString() }), { planReviewedAt: new Date().toISOString() })); } catch { /* The list opens anyway. */ } location.assign(href); }

  function steps(child) {
    const model = M.build(child), period = model.periods.find(p => p.id === model.state.period) || model.periods[0], box = el('section', 'cr-card'), bar = el('div', 'sx-bar'), pick = el('div', 'sx-periods'), list = el('ol', 'sx-steps');
    pick.setAttribute('role', 'group'); pick.setAttribute('aria-label', say('Period', 'الفترة')); for (const p of model.periods) { const b = X.chip(t(p.label), p === period, () => save({ period: p.id }, 'period-' + p.id)); b.id = 'period-' + p.id; pick.append(b); }
    bar.append(pick, el('strong', '', say(period.done + ' of ' + period.total + ' done', 'خلصتوا ' + period.done + ' من ' + period.total)));
    for (const step of period.steps) {
      const li = el('li', step.done ? 'is-done' : ''), tick = button('sx-tick', '', () => save({ manual: { ...M.state(X.child).manual, [step.id]: !step.done } }, 'tick-' + step.id)), words = el('div'); tick.id = 'tick-' + step.id; tick.innerHTML = step.done ? svg('check', 18) : ''; tick.setAttribute('aria-pressed', String(step.done)); tick.setAttribute('aria-label', t(step, 'title')); if (step.autoDone) { tick.disabled = true; tick.title = say('Done from your records', 'خلصت حسب سجلاتكم'); }
      words.append(el('strong', '', t(step, 'title')), el('p', '', help(step)));
      if (step.route && step.automatic !== 'resources') { const inside = PARTS.find(([k]) => '#' + k === step.route); if (inside) words.append(button('sp-link', t(step, 'action'), () => go(inside[0]))); else { const a = S.link('sp-link', t(step, 'action'), step.route.startsWith('Specialists') ? step.route : X.at(step.route)); if (step.route.startsWith('Specialists')) a.onclick = e => { if (e.ctrlKey || e.metaKey) return; e.preventDefault(); toSpecialists(step.route); }; words.append(a); } }
      li.append(tick, words); list.append(li);
    }
    const foot = el('div', 'st-foot'); foot.append(button('sp-link', say('Print these steps', 'اطبعوا هالخطوات'), () => { const page = el('div'), ul = el('ul'); page.append(el('h1', '', t(period.label))); for (const s of period.steps) { const li = el('li', '', (s.done ? '☑ ' : '☐ ') + t(s, 'title')); li.append(el('p', '', help(s))); ul.append(li); } page.append(ul); X.print(page); })); box.append(bar, list, foot);
    return [box, el('p', 'sx-care', t(C.ui.caution))];
  }
  function specialists(child) {
    const chosen = M.state(child).chooser, box = el('section', 'cr-card'), chips = el('div', 'sx-chips'), list = chosen.length ? M.choose(chosen) : C.specialists, grid = el('div', 'sx-who'); chips.setAttribute('role', 'group'); chips.setAttribute('aria-label', t(C.ui.chooser));
    for (const c of C.chooser) { const b = X.chip(t(c), chosen.includes(c.choice), () => { if (!chosen.includes(c.choice) && chosen.length >= 3) { line.textContent = say('Choose up to three.', 'اختاروا لحد ثلاثة.'); return; } save({ chooser: chosen.includes(c.choice) ? chosen.filter(x => x !== c.choice) : [...chosen, c.choice] }, 'need-' + c.choice); }); b.id = 'need-' + c.choice; chips.append(b); }
    const ICON = { developmental: 'steth', speech: 'talk', occupational: 'puzzle', behavior: 'smile', psychology: 'heart', education: 'book' };
    for (const s of list) { const card = el('article', 'sx-person'), words = el('div'), href = M.directoryUrl(s), a = S.link('sp-link', say('See who is available', 'شوفوا مين متاح'), href); a.onclick = e => { if (e.ctrlKey || e.metaKey) return; e.preventDefault(); toSpecialists(href); }; words.append(el('strong', '', t(s, 'title')), el('p', '', t(s, 'description')), a); card.append(X.icon(ICON[s.id]), words); grid.append(card); }
    line = X.line(); box.append(el('h2', 'ac-title', say('What would help most now?', 'شو أكتر إشي بيساعدكم هلأ؟')), chips, line, el('h2', 'ac-title', chosen.length ? say('A good place to start', 'بداية مناسبة') : say('Who does what', 'مين بيعمل شو')), grid);
    return [box, el('p', 'sx-care', say('An idea to talk about with your doctor, not a prescription.', 'فكرة تحكوا فيها مع الدكتور، مش وصفة.'))];
  }
  function questions(child) {
    const state = M.state(child), mine = M.questions(child), two = el('div', 'sx-two'), ready = el('section', 'cr-card'), own = el('section', 'cr-card sx-form'), words = q => q.custom ? q.text : t(q); line = X.line(); open = open || C.questionGroups[0].id;
    ready.append(el('h2', 'ac-title', say('Ready questions', 'أسئلة جاهزة'))); const which = el('div', 'sx-chips'); for (const g of C.questionGroups) { const b = X.chip(g.id === 'doctor' ? say('For the doctor', 'للدكتور') : say('For a new specialist', 'لمختص جديد'), g.id === open, () => { open = g.id; X.paint(); document.getElementById('group-' + g.id)?.focus({ preventScroll: true }); }); b.id = 'group-' + g.id; which.append(b); } ready.append(which);
    const list = el('div', 'sx-checks'); for (const q of C.questionGroups.find(g => g.id === open).questions) { const c = X.check(t(q), state.selectedQuestions.includes(q.id), on => save({ selectedQuestions: on ? [...state.selectedQuestions, q.id] : state.selectedQuestions.filter(x => x !== q.id) }, 'q-' + q.id)); c.input.id = 'q-' + q.id; list.append(c); } ready.append(list);
    own.append(el('h2', '', say('My list', 'قائمتي'))); if (!mine.length) own.append(el('p', '', say('Tick a question, or write your own.', 'علّموا على سؤال، أو اكتبوا سؤالكم.')));
    const ol = el('ol', 'sx-mine'); for (const q of mine) { const li = el('li'), s = el('span', '', words(q)), x = button('cr-close', '×', () => save(q.custom ? { customQuestions: state.customQuestions.filter(v => v.id !== q.id) } : { selectedQuestions: state.selectedQuestions.filter(v => v !== q.id) })); s.dir = 'auto'; x.setAttribute('aria-label', say('Remove: ', 'شيلوا: ') + words(q)); li.append(s, x); ol.append(li); } if (mine.length) own.append(ol);
    const form = el('form', 'sx-add'), input = X.text('', 500), add = el('button', 'screen-flow-secondary', say('Add', 'ضيفوا')); input.id = 'ownQuestion'; input.dir = 'auto'; input.placeholder = say('Write your question', 'اكتبوا سؤالكم'); input.setAttribute('aria-label', input.placeholder); add.type = 'submit'; form.append(input, add); form.onsubmit = e => { e.preventDefault(); const text = input.value.trim(); if (text) save({ customQuestions: [...state.customQuestions, { id: 'own-' + crypto.randomUUID(), text }] }, 'ownQuestion'); }; own.append(form);
    if (mine.length) { const foot = el('div', 'wl-ways'); foot.append(button('sp-link', say('Copy', 'انسخوا'), () => X.copy(mine.map(words).join('\n').replace(/[\u2068\u2069]/g, ''), line)), button('sp-link', say('Print', 'اطبعوا'), () => { const page = el('div'), list = el('ol'); page.append(el('h1', '', say('Our questions', 'أسئلتنا'))); mine.forEach(q => list.append(el('li', '', words(q)))); page.append(list); X.print(page); }), S.link('sp-link', say('Put them in a visit', 'حطّوهم بزيارة'), X.at('SupportVisit'))); own.append(foot); } own.append(line);
    two.append(ready, own); return [two];
  }
  X.start('spaceStart', ['First steps', 'أول الخطوات'], child => [X.head(say('First steps with ' + X.nm(), 'أول الخطوات مع ' + X.nm()), say('You do not have to do everything today.', 'ما لازم تعملوا كل إشي اليوم.')), X.tabs(PARTS.map(([k, en, ar]) => [k, say(en, ar)]), part, go, say('Parts of this page', 'أقسام الصفحة')), ...{ steps, specialists, questions }[part](child)]);
  window.addEventListener('hashchange', () => { part = fromHash() || 'steps'; X.paint(); });
})();
