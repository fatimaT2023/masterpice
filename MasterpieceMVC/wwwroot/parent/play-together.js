/* DailyActivity: opens straight into playing. One instruction per screen, then how it went, then saved.
   Without ?activity= it plays today's activity. Which activity may open (age, readiness, plan) is decided by
   RafiqDailyMoments.open; one record per activity per day is saved in the child's observations.
   When the family noticed or wrote something, Rafiq answers right after saving (shared/rafiq-reply.js). */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const daily = window.RafiqDailyMoments, match = window.RafiqActivityMatching, setup = window.RafiqSetup, P = window.RafiqPlayKit, K = window.RafiqServicesKit, { el, svg } = K, root = document.getElementById('playTogether');
  const say = (en, arabic) => K.lang() === 'ar' ? arabic : en, text = s => K.dict(s);
  const outcomes = { tried: ['We tried it', 'جرّبناه', 'check'], later: ['Maybe later', 'بوقت ثاني', 'clock'], 'not-for-us': ['Not for us', 'مش مناسب إلنا', 'skip'] };
  let child, chosen, item, screen = 'step', index = 0, outcome = null, noticed = new Set(), note = '', savedId = '';
  const advice = new Map();   // Rafiq's answer to what was just saved, by language: 'waiting', 'failed' or the answer

  const notesKey = () => 'rafiqAgeObservations_' + child.id, placeKey = () => 'rafiqActivityPause_' + child.id;
  function readNotes() { const rows = JSON.parse(RafiqData.getItem(notesKey()) || '[]'); if (!Array.isArray(rows)) throw Error('Invalid notes'); return rows; }
  const button = (cls, label, click) => { const b = el('button', cls, label); b.type = 'button'; b.onclick = click; return b; };
  const link = (cls, label, href) => { const a = el('a', cls, label); a.href = href; return a; };

  // One instruction per sentence, in the page's language; the picture is chosen from the English wording.
  const split = s => String(s || '').split(/(?<=[.!?؟])\s+/).map(x => x.trim()).filter(Boolean);
  function picture(s) {
    for (const [words, icon] of [[/book|read|page|story/, 'book'], [/sing|song|rhyme|tune|music/, 'music'], [/block|stack|cup|ball|toy|sort|match|puzzle|sock/, 'blocks'], [/look|picture|point|gaze|watch|see/, 'look'], [/jump|walk|move|dance|clap|crawl|roll|throw/, 'move'], [/say|talk|sound|word|voice|name|ask|speak|echo/, 'talk']]) if (words.test(s.toLowerCase())) return icon;
    return 'heart';
  }
  function steps() {
    const icons = item.steps.flatMap(s => split(s).map(picture));
    return item.steps.flatMap(s => split(text(s))).map((t, i) => ({ text: t, icon: icons[Math.min(i, icons.length - 1)] || 'heart' }));
  }
  // The place is kept for today, so leaving the page and coming back continues from the same step.
  function place(value) {
    try {
      if (value === null) RafiqData.removeItem(placeKey());
      else if (value !== undefined) RafiqData.setItem(placeKey(), JSON.stringify({ activityId: item.id, day: chosen.day, index: value }));
      else { const v = JSON.parse(RafiqData.getItem(placeKey()) || 'null'); return v?.activityId === item.id && v.day === chosen.day && Number.isInteger(v.index) ? Math.max(0, v.index) : 0; }
    } catch { /* Continuing from the same place is only a convenience. */ }
    return 0;
  }
  function show(body, actions, focus) {
    const card = el('section', 'cr-card pt-card'), top = el('div', 'pt-top'), back = link('pt-back', say('All activities', 'كل الأنشطة'), 'Activities'), foot = el('div', 'pt-foot');
    top.append(back, P.soundToggle()); foot.append(...actions); card.dataset.screen = screen; card.append(top, ...body); if (actions.length) card.append(foot);
    const tabs = root.querySelector(':scope>.parent-records-tabs'); root.replaceChildren(...(tabs ? [tabs] : []), card);
    if (focus) { const h = card.querySelector('[data-focus]'); if (h) { h.tabIndex = -1; h.focus({ preventScroll: true }); } }
  }
  function art(icon, cls = '') { const box = el('div', 'pt-art ' + cls); box.setAttribute('aria-hidden', 'true'); box.innerHTML = svg(icon, 84); return box; }
  function go(next, focus = true) { screen = next; draw(focus); scrollTo({ top: 0 }); }

  function drawStep(focus) {
    const list = steps(), last = index >= list.length - 1; if (last) index = list.length - 1;
    const step = list[index], dots = el('ol', 'pt-dots'), title = el('h1', 'pt-title', text(item.title)), line = el('p', 'pt-step', step.text);
    dots.setAttribute('role', 'img'); dots.setAttribute('aria-label', say(`Step ${index + 1} of ${list.length}`, `الخطوة ${index + 1} من ${list.length}`));
    list.forEach((_, i) => dots.append(el('li', i === index ? 'is-now' : i < index ? 'is-done' : '')));
    line.dataset.focus = '';
    const actions = [];
    if (index) actions.push(button('screen-flow-secondary', say('Back', 'رجوع'), () => { index--; go('step'); }));
    actions.push(button('screen-flow-primary', last ? say('We’re done', 'خلصنا') : say('Next', 'التالي'), () => { if (last) { outcome = outcome || 'tried'; go('finish'); } else { index++; P.sound.play(); go('step'); } }));
    const body = [title, art(step.icon), line]; if (list.length > 1) body.push(dots);
    show(body, actions, focus);
    const under = el('p', 'pt-care', text(item.care)), stop = button('pt-link', say('Stop here', 'بنوقف هون'), () => go('finish')); root.querySelector('.pt-card').append(stop); if (!index) root.querySelector('.pt-card').append(under);
    place(index);
  }
  function drawFinish(focus) {
    const title = el('h1', 'pt-title', say('How was it?', 'كيف كانت؟')), choices = el('div', 'pt-outcomes'), error = el('p', 'pt-error');
    title.id = 'howWasIt'; title.dataset.focus = ''; error.setAttribute('role', 'alert'); choices.setAttribute('role', 'group'); choices.setAttribute('aria-labelledby', 'howWasIt');
    for (const [key, [en, arabic, icon]] of Object.entries(outcomes)) {
      const b = button('pt-outcome', undefined, () => { outcome = key; error.textContent = ''; for (const o of choices.children) o.setAttribute('aria-pressed', String(o === b)); });
      b.innerHTML = svg(icon, 22); b.append(el('span', '', say(en, arabic))); b.dataset.outcome = key; b.setAttribute('aria-pressed', String(outcome === key)); choices.append(b);
    }
    const seen = el('fieldset', 'pt-noticed'); seen.append(el('legend', '', say('What did you notice? (optional)', 'شو لاحظتوا؟ (اختياري)')));
    for (const [key, icon] of P.noticed) { const b = button('pt-chip', undefined, () => { noticed.has(key) ? noticed.delete(key) : noticed.add(key); b.setAttribute('aria-pressed', String(noticed.has(key))); }); b.innerHTML = svg(icon, 17); b.append(el('span', '', P.noticedLabel(key))); b.dataset.noticed = key; b.setAttribute('aria-pressed', String(noticed.has(key))); seen.append(b); }
    const area = el('textarea', 'pt-note'); area.id = 'playNote'; area.rows = 2; area.maxLength = 1000; area.value = note; area.placeholder = say('Something to remember… (optional)', 'إشي حابين تتذكروه… (اختياري)'); area.setAttribute('aria-label', area.placeholder); area.oninput = () => { note = area.value; };
    const reads = el('p', 'pt-care', say('After you save, Rafiq reads this and suggests what to do next. It is an AI service, and it never gets your account details.', 'بعد الحفظ، رفيق بيقرأ هالملاحظة وبيقترح شو تعملوا. هو خدمة ذكاء اصطناعي، وما بتوصله بيانات حسابكم.'));
    show([title, choices, seen, area, reads, error], [button('screen-flow-secondary', say('Back to playing', 'ارجعوا للعب'), () => go('step')), button('screen-flow-primary', say('Save', 'حفظ'), () => {
      if (!outcome) { error.textContent = say('Choose how it went first.', 'اختاروا كيف كانت بالأول.'); return; }
      const problem = save(); if (problem) error.textContent = problem; else { P.sound.play('done'); advice.clear(); go('done'); if (hasWords()) askRafiq(); }
    })], focus);
  }
  const hasWords = () => !!note.trim() || (outcome === 'tried' && noticed.size > 0);
  async function askRafiq() {
    const lang = K.lang(), id = savedId, put = value => { if (id !== savedId) return; advice.set(lang, value); if (screen === 'done') draw(); };
    put('waiting'); try { put(await window.RafiqNoteReply.ask(id)); } catch { put('failed'); }
  }
  function drawDone(focus) {
    const words = { tried: [say('Lovely time together', 'وقت حلو سوا'), say('It is saved in what you played. A new activity comes tomorrow.', 'انحفظت مع «شو لعبنا». وبكرا في نشاط جديد.')], later: [say('Saved for later', 'انحفظ لبعدين'), say('No need to finish today. Come back when it suits you.', 'مش لازم تكملوه اليوم. ارجعوله وقت ما يناسبكم.')], 'not-for-us': [say('Thanks for telling us', 'شكرًا إنكم حكيتولنا'), say('We won’t suggest this one again.', 'ما رح نقترحه مرة ثانية.')] }[outcome];
    const title = el('h1', 'pt-title', words[0]); title.dataset.focus = '';
    const reply = window.RafiqNoteReply.card(advice.get(K.lang()), child.id, askRafiq), more = !reply && savedId && hasWords() ? button('pt-link', say('What does Rafiq suggest?', 'شو بينصحنا رفيق؟'), askRafiq) : null;
    show([art('check', 'is-done'), title, el('p', 'pt-lead', words[1]), reply || more].filter(Boolean), [link('screen-flow-secondary', say('What we played', 'شو لعبنا'), 'Activities?tab=history'), link('screen-flow-primary', say('Back to activities', 'ارجعوا للأنشطة'), 'Activities')], focus);
  }
  function drawProblem(title, message, label, href) {
    screen = 'problem'; show([art('heart'), el('h1', 'pt-title', title), el('p', 'pt-lead', message)], [link('screen-flow-primary', label, href)]);
  }
  // Returns a message when the record was not saved.
  function save() {
    try {
      const latest = setup.readChildren().find(c => c.id === child.id); if (!latest) throw Error('Missing child');
      const context = setup.childContext(latest, new Date(chosen.day + 'T12:00:00')), months = context.development?.totalMonths;
      if (!context.supported || !context.development || context.needsDueDate || months < item.minMonths || months >= item.maxMonthsExclusive) return say('Your child’s age details changed. Reload the page before saving.', 'بيانات عمر طفلكم تغيّرت. حدّثوا الصفحة قبل الحفظ.');
      const rows = readNotes(), old = rows.find(n => n?.type === 'daily-moment' && n.childId === child.id && n.day === chosen.day && n.activityId === item.id);
      if (chosen.isExtra && !old && !window.RafiqMembership.state().active) return say('Your Plus plan has ended, so this one was not saved. Everything you saved before is still here.', 'خطة Plus انتهت، فما انحفظ هالنشاط. كل اللي حفظتوه قبل لسا موجود.');
      const id = old?.id || 'daily_' + child.id + '_' + chosen.day + (chosen.isExtra ? '_' + item.id : ''), words = note.trim(), now = new Date().toISOString();
      const record = window.RafiqFamily.stamp({ id, isExtra: old?.isExtra ?? !!chosen.isExtra, childId: child.id, type: 'daily-moment', sourcePage: 'DailyActivity', day: chosen.day, activityId: item.id, activityTitle: item.title, targetSkill: item.targetSkill, difficulty: item.difficulty, prerequisites: item.prerequisites, activitySource: item.sourceUrl, outcome, note: words, noticed: [...noticed], text: item.title + ' — ' + outcomes[outcome][0] + (words ? '\n' + words : ''), createdAt: old?.createdAt || now, updatedAt: now, chronologicalAgeMonths: context.chronological.totalMonths, ageDays: context.chronological.days, ageBandId: context.band?.id || null, ageBasis: context.basis }, old);
      const at = rows.findIndex(n => n?.id === id); if (at >= 0) rows[at] = record; else rows.push(record);
      RafiqData.setItem(notesKey(), JSON.stringify(rows)); window.RafiqFamily.notify(child.id, 'Activity response saved', 'Milestones');
      savedId = id; place(null); window.dispatchEvent(new Event('rafiq:moment-saved')); return '';
    } catch { return say('This was not saved. Your choices are still here; please try again.', 'ما انحفظت. اختياراتكم لسا هون، جرّبوا كمان مرة.'); }
  }
  function draw(focus = false) {
    document.title = (item ? text(item.title) : say('Play together', 'نلعب سوا')) + ' | ' + say('RAFIQ', 'رفيق');
    const toList = [say('See other activities', 'شوفوا أنشطة ثانية'), 'Activities'];
    if (!chosen) return drawProblem(say('We could not open the activity', 'ما قدرنا نفتح النشاط'), say('Your records are safe. Please reload the page.', 'سجلاتكم محفوظة. حدّثوا الصفحة.'), ...toList);
    if (chosen.requestDenied) return drawProblem(say('This activity is not open now', 'هالنشاط مش مفتوح هلّق'), say('It may be for another age, or part of Plus.', 'ممكن يكون لعمر ثاني، أو من أنشطة Plus.'), ...toList);
    if (chosen.reason === 'needs-due-date') return drawProblem(say('One detail is missing', 'ناقصنا معلومة وحدة'), say('Add the expected due date, so activities fit the corrected age.', 'أضيفوا موعد الولادة المتوقع، لتكون الأنشطة على قد العمر المصحّح.'), say('Open child details', 'افتحوا بيانات الطفل'), 'ChildProfile');
    if (!item || (chosen.noLongerSuggested && !chosen.saved)) return drawProblem(say('No activity fits today', 'ما في نشاط مناسب اليوم'), say('Look through the other ideas, or simply enjoy time together.', 'شوفوا الأفكار الثانية، أو استمتعوا بوقتكم سوا.'), ...toList);
    ({ step: drawStep, finish: drawFinish, done: drawDone })[screen](focus);
  }

  root.dataset.noTranslate = '';
  try {
    const children = setup.readChildren(); child = children.find(c => c.id === window.RafiqFamily.selected()) || children[0];
    if (!child) { location.replace('Onboarding'); return; }
    chosen = daily.open(child, readNotes(), new URLSearchParams(location.search).get('activity')); item = chosen.requestDenied ? null : chosen.item;
    if (item) { index = place(); if (chosen.saved) { outcome = chosen.saved.outcome; noticed = new Set(chosen.saved.noticed || []); note = chosen.saved.note || ''; } }
  } catch { chosen = null; }
  draw(); K.onLang(() => draw());
});
