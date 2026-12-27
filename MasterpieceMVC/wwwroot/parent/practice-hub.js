/* SupportPractice: everything the specialists asked the family to try at home, from all the child's reports.
   Families with a diagnosis can also keep instructions from a specialist outside Rafiq (support-journey-model.js). */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const K = window.RafiqServicesKit, S = window.RafiqSpecialists, H = window.RafiqHomePractice, M = window.RafiqSupportJourney, { el } = K, { say, link, button } = S;
  const root = document.getElementById('practiceHub'), params = new URLSearchParams(location.search), RESULTS = { tried: ['We tried it', 'جرّبناها'], notToday: ['Not today', 'مش اليوم'], question: ['We have a question', 'عنا سؤال'] }; let child, chosen = null, said = '';
  const name = () => child.name || say('your child', 'طفلكم'), bdi = text => { const b = el('bdi', '', text); b.dataset.userContent = ''; return b; };
  const change = async work => { document.getElementById('rafiqSaveError')?.remove(); child = work(); if (await RafiqData.saved() === false) { document.getElementById('rafiqSaveError')?.remove(); child = window.RafiqSetup.readChildren().find(c => c.id === child.id); throw Error(say('This was not saved. Reload the page and try again.', 'ما انحفظ. حدّثوا الصفحة وجرّبوا مرة ثانية.')); } };
  const friendly = error => /Stale/.test(error.message) ? say('This changed in another window. Reload the page.', 'هالصفحة تغيّرت بشاشة ثانية. حدّثوها.') : S.ar() && /^[\x00-\x7f]*$/.test(error.message) ? 'ما انحفظ. جرّبوا مرة ثانية.' : error.message;

  function fromReport(list) {
    const report = list.find(r => r.bookingId === chosen) || list[0], box = el('section', 'cr-card rp-home'), status = H.line(), h = el('h2'), ideas = H.ideas(child, report), done = ideas.filter(x => x.status === 'tried').length; h.append(say('From ', 'من '), bdi(S.nameOf(S.of(report)))); box.append(h, el('p', '', H.dateText(report) + (ideas.length ? say(', tried ' + done + ' of ' + ideas.length, '، جرّبتوا ' + done + ' من ' + ideas.length) : '')));
    if (list.length > 1) { const pick = el('div', 'rp-pick'); pick.setAttribute('role', 'group'); pick.setAttribute('aria-label', say('Reports', 'التقارير')); for (const r of list) { const b = button('hp-chip', H.dateText(r), () => { chosen = r.bookingId; draw(); root.querySelector('.rp-pick [aria-pressed=true]').focus(); }); b.setAttribute('aria-pressed', String(r === report)); pick.append(b); } box.append(pick); }
    const foot = el('div', 'ap-more'); foot.append(link('sp-link', say('Read the whole report', 'اقرأوا التقرير كامل'), 'SpecialistReport?booking=' + encodeURIComponent(report.bookingId))); box.append(H.list(child, report, status), H.note(child, report, status), status, foot); return box;
  }
  // ---------- instructions from outside Rafiq ----------
  function add() {
    let busy = false; const text = el('textarea'), from = el('input'), status = H.line(), acts = el('div', 'ap-actions'), field = (label, input) => { const d = el('div', 'dialog-field'), l = el('label', '', label); input.id = 'pr' + label.length; l.htmlFor = input.id; d.append(l, input); return d; }; text.rows = 3; text.maxLength = 1000; from.maxLength = 120; text.dir = from.dir = 'auto';
    const go = button('screen-flow-primary', say('Save', 'احفظوا'), async () => { if (!text.value.trim()) { status.textContent = say('Write what the specialist asked you to do.', 'اكتبوا شو طلب منكم المختص.'); text.focus(); return; } busy = go.disabled = true; try { await change(() => M.addPractice(child, { text: text.value, specialist: from.value, confirmed: true })); busy = false; said = say('Saved.', 'انحفظت.'); d.close(); draw(); root.querySelector('.ap-said')?.focus(); } catch (error) { busy = go.disabled = false; status.textContent = friendly(error); } }); acts.append(go);
    const d = S.dialog(say('Add what a specialist asked for', 'ضيفوا شو طلب المختص'), [field(say('What did they ask you to do at home?', 'شو طلب منكم تعملوا بالبيت؟'), text), field(say('Who is the specialist? (optional)', 'مين المختص؟ (اختياري)'), from), el('p', '', say('Write only what your specialist told you.', 'اكتبوا بس اللي حكاه مختصكم.')), acts, status], () => busy);
  }
  function own() {
    const box = el('section', 'cr-card rp-home'), state = M.state(child); box.append(el('h2', '', say('Your own list', 'قائمتكم')), el('p', '', say('For things a specialist outside Rafiq asked you to try.', 'للأشياء اللي طلبها منكم مختص من برّا رفيق.')));
    const ol = el('ol', 'hp-list'); for (const item of [...state.practices].reverse()) {
      const li = el('li'), text = el('p', 'hp-text', item.text), row = el('div', 'hp-chips'), logs = state.logs.filter(l => l.practiceId === item.id), last = logs.at(-1), status = H.line(); text.dir = 'auto'; text.dataset.userContent = ''; li.append(text);
      if (item.source?.specialist) { const p = el('p'); p.append(document.createTextNode(say('Added by your family, from: ', 'أضافتها العيلة، عن ')), bdi(item.source.specialist)); li.append(p); } if (last) { const p = el('p', '', say('Last time: ', 'آخر مرة: ') + say(...RESULTS[last.result]) + say(', ', '، ') + new Date(last.createdAt).toLocaleDateString(S.locale(), { day: 'numeric', month: 'long' })); if (last.note) p.append(document.createTextNode(say(', ', '، ')), bdi(last.note)); li.append(p); }
      const run = async work => { try { await change(work); draw(); } catch (error) { status.textContent = friendly(error); } };
      if (item.paused) row.append(button('hp-chip', say('Start again', 'ارجعوا بلّشوا فيها'), () => run(() => M.save(child, { practices: M.state(child).practices.map(v => v.id === item.id ? { ...v, paused: false } : v) }))));
      else { for (const [result, label] of Object.entries(RESULTS)) row.append(button('hp-chip', say(...label), () => log(item, result))); row.append(button('sp-link', say('Pause it', 'وقّفوها هلأ'), () => run(() => M.save(child, { practices: M.state(child).practices.map(v => v.id === item.id ? { ...v, paused: true } : v) })))); } li.append(row, status); ol.append(li);
    }
    if (ol.children.length) box.append(ol); const acts = el('div', 'ap-actions'); acts.append(button(ol.children.length ? 'screen-flow-secondary' : 'screen-flow-primary', say('Add something', 'ضيفوا إشي'), add)); box.append(acts); return box;
  }
  function log(item, result) {
    let busy = false; const area = el('textarea'), status = H.line(), acts = el('div', 'ap-actions'); area.rows = 3; area.maxLength = 2000; area.dir = 'auto'; area.setAttribute('aria-label', say('Note', 'ملاحظة')); area.placeholder = result === 'question' ? say('Write your question', 'اكتبوا سؤالكم') : say('A few words, if you like', 'كم كلمة، إذا حابين');
    const go = button('screen-flow-primary', say('Save', 'احفظوا'), async () => { busy = go.disabled = true; try { await change(() => M.log(child, { practiceId: item.id, result, note: area.value })); busy = false; said = say('Saved.', 'انحفظت.'); d.close(); draw(); root.querySelector('.ap-said')?.focus(); } catch (error) { busy = go.disabled = false; status.textContent = friendly(error); } }); acts.append(go); const d = S.dialog(say(...RESULTS[result]), [area, acts, status], () => busy);
  }
  function empty() {
    const box = el('section', 'cr-card pf-missing'), a = el('div', 'bk-actions'); a.append(link('screen-flow-primary', say('Try today’s activity', 'جرّبوا نشاط اليوم'), 'DailyActivity'), link('screen-flow-secondary', say('Find a specialist', 'لاقوا مختص'), 'Specialists'));
    box.append(el('h2', '', say('Nothing to practise yet', 'لسا ما في إشي نطبّقه')), el('p', '', say('After a session, the ideas from the specialist’s report come here, so you can try them and note how it went.', 'بعد الجلسة، أفكار تقرير المختص بتيجي هون، عشان تجرّبوها وتسجّلوا كيف مشيت.')), a); return box;
  }
  function draw() {
    document.title = say('Practice at home | RAFIQ', 'نطبّق بالبيت | رفيق'); const tabs = root.querySelector(':scope>.parent-records-tabs'), list = H.reports(child).filter(r => H.ideas(child, r).length), active = M?.active(child), head = el('div', 'ap-head'), h = el('h1'); h.append(say('Practise at home with ', 'نطبّق بالبيت مع '), bdi(name())); head.append(h); const view = [head]; if (said) { const p = el('p', 'ap-said', said); p.setAttribute('role', 'status'); p.tabIndex = -1; view.push(p); said = ''; }
    const grid = el('div', 'pr-top'); if (list.length) grid.append(fromReport(list)); if (active) grid.append(own()); if (!list.length) grid.prepend(empty()); if (grid.children.length === 1) grid.classList.add('is-single'); view.push(grid); root.replaceChildren(...(tabs ? [tabs] : []), ...view);
  }
  root.dataset.noTranslate = '';
  try { const kids = window.RafiqSetup.readChildren(), who = params.get('child') || window.RafiqFamily.selected(); child = kids.find(c => c.id === who) || kids[0]; if (!child) { location.replace('Onboarding'); return; } if (window.RafiqFamily.selected() !== child.id) window.RafiqFamily.select(child.id); draw(); K.onLang(draw); }
  catch { root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
