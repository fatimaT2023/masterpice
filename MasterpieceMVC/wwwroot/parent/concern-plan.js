/* The week after a concern: the plan is kept inside the concern record (rafiqConcernJourney_<child>.plan).
   Used by screening.html (concern-hub.js) and by the home page, which shows the plan as one card: tick today's
   try, and after a week answer "how is it now?". */
(() => {
  'use strict';
  const WEEK = 7 * 86400000, key = id => 'rafiqConcernJourney_' + id;
  const lang = () => document.documentElement.lang === 'ar' ? 'ar' : 'en', say = (en, ar) => lang() === 'ar' ? ar : en;
  const day = (d = new Date()) => d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
  function read(childId) {
    try { const s = JSON.parse(RafiqData.getItem(key(childId)) || 'null'); return s?.childId === childId && s.status === 'complete' && Array.isArray(s.plan?.steps) ? s : null; } catch { return null; }
  }
  const save = state => RafiqData.setItem(key(state.childId), JSON.stringify({ ...state, updatedAt: new Date().toISOString() }));
  const due = plan => !plan.closedAt && Date.now() >= Date.parse(plan.reviewAt);
  const routine = plan => plan.steps.find(s => s.action === 'routine' && s.added);
  function tick(state) { const days = state.plan.days || (state.plan.days = []), now = day(); if (!days.includes(now)) days.push(now); save(state); }
  // Better: the concern is closed and the good news goes to the growth journal.
  function better(child, state) {
    const k = 'rafiqAgeObservations_' + child.id, notes = JSON.parse(RafiqData.getItem(k) || '[]'); if (!Array.isArray(notes)) throw Error('Invalid notes');
    const months = window.RafiqSetup.childContext(child).chronological, entry = { id: state.id + '_better', childId: child.id, type: 'observation', sourcePage: 'screening.html', text: say('A week after our concern, things are better. We wrote then: ', 'بعد أسبوع من القلق، الوضع تحسّن. وقتها كتبنا: ') + (state.answers?.example || ''), createdAt: new Date().toISOString(), chronologicalAgeMonths: months.totalMonths, ageDays: months.days };
    if (!notes.some(n => n?.id === entry.id)) { Object.assign(entry, window.RafiqFamily.stamp(entry, null)); notes.push(entry); RafiqData.setItem(k, JSON.stringify(notes)); }
    state.plan.closedAt = new Date().toISOString(); state.plan.outcome = 'better'; save(state);
  }
  const answers = () => [['better', say('It is better', 'تحسّن')], ['same', say('The same', 'نفس الإشي')], ['worse', say('It is worse', 'صار أسوأ')]];
  function card(child) {
    const state = read(child.id); if (!state || state.plan.closedAt) return null;
    const plan = state.plan, box = document.createElement('section'), make = (tag, text, cls) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text) e.textContent = text; return e; };
    const name = child.name || say('your child', 'طفلكم'), copy = make('div', '', 'hm-plan-copy'), acts = make('div', '', 'hm-plan-actions'), status = make('p', '', 'hm-plan-status');
    box.className = 'hm-section hm-plan'; box.id = 'concernPlan'; box.dataset.noTranslate = ''; box.setAttribute('aria-label', say('Plan for ' + name, 'خطة ' + name)); status.setAttribute('role', 'status');
    const button = (text, cls, click) => { const b = make('button', text, cls); b.type = 'button'; b.onclick = click; acts.append(b); return b; }, open = (text, href, cls) => { const a = make('a', text, cls); a.href = href; acts.append(a); };
    const failed = () => { status.textContent = say('This was not saved. Please try again.', 'ما انحفظت. جرّبوا كمان مرة.'); };
    if (due(plan)) {
      const example = String(state.answers?.example || ''), short = example.length > 90 ? example.slice(0, 90) + '…' : example;
      copy.append(make('p', say('Rafiq is asking', 'رفيق بيسألكم'), 'hm-kicker'), make('h2', say('How is it now?', 'كيف صار الوضع؟')), make('p', say('You told us: “' + short + '”', 'حكيتولنا: «' + short + '»')));
      for (const [id, text] of answers()) button(text, id === 'better' ? 'hm-button' : 'hm-plan-other', async () => {
        if (id !== 'better') { location.assign('screening.html?child=' + encodeURIComponent(child.id) + '&followup=' + id); return; }
        try { better(child, state); copy.replaceChildren(make('h2', say('Lovely news!', 'خبر بيفرّح!')), make('p', say('We closed it and kept it in the growth journal.', 'سكّرنا الموضوع وحفظناه بسجل النمو.'))); acts.replaceChildren(); } catch { failed(); }
      });
    } else {
      const step = routine(plan), days = plan.days || [];
      copy.append(make('p', say('Plan for ' + name, 'خطة ' + name), 'hm-kicker'), make('h2', step ? step.title : say('Your plan is ready', 'خطتكم جاهزة')), make('p', step ? step.text : say('Pick the first step when it suits you.', 'اختاروا أول خطوة وقت ما بيناسبكم.')));
      if (step) {
        const label = () => days.includes(day()) ? say('Done today ✓', 'عملناها اليوم ✓') : say('We did it today', 'عملناها اليوم'), count = () => { status.textContent = days.length ? say(days.length + (days.length === 1 ? ' day so far' : ' days so far'), days.length === 1 ? 'يوم واحد لهلّق' : days.length === 2 ? 'يومين لهلّق' : days.length + ' أيام لهلّق') : ''; };
        const b = button(label(), 'hm-button', () => { try { tick(state); if (!days.length) days.push(...state.plan.days); b.textContent = label(); b.disabled = true; count(); } catch { failed(); } }); b.disabled = days.includes(day()); count();
      }
      open(step ? say('See the plan', 'شوفوا الخطة') : say('Open the plan', 'افتحوا الخطة'), 'screening.html', step ? 'hm-link' : 'hm-button');
    }
    acts.append(status); box.append(copy, acts); return box;
  }
  window.RafiqConcernPlan = { WEEK, read, save, due, tick, better, answers, card, day };
})();
