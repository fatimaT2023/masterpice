/* Before and after a visit: the family's questions and what they agreed on. Works for appointments on Rafiq (?booking=) and visits outside it. */
(() => {
  'use strict';
  const X = window.RafiqSpace, { el } = window.RafiqServicesKit, S = window.RafiqSpecialists, { say, link, button } = S, J = window.RafiqSupportJourney, params = new URLSearchParams(location.search);
  let chosen = params.get('outside') === '1' ? 'new' : params.get('booking'), dirty = false;
  const day = v => { const d = new Date(v + 'T12:00:00'); return Number.isNaN(d.getTime()) ? '' : d.toLocaleDateString(S.locale(), { day: 'numeric', month: 'long' }); };
  function pick(model, key) {
    const list = [...model.bookings.map(b => [b.id, b.specialistName, b.date]), ...model.state.visits.filter(v => !v.bookingId || !model.bookings.some(b => b.id === v.bookingId)).map(v => [v.id, v.specialist, v.date])]; if (!list.length) return null;
    const select = el('select'); for (const [id, who, date] of [...list, ['new']]) { const o = el('option', '', id === 'new' ? say('A new visit outside Rafiq', 'زيارة جديدة برّا رفيق') : [who || say('Visit', 'زيارة'), day(date)].filter(Boolean).join(say(', ', '، '))); o.value = id; select.append(o); } select.value = key;
    select.onchange = () => {
      const to = select.value, go = () => { dirty = false; chosen = to; X.paint(); }; if (!dirty) { go(); return; } select.value = key;
      const acts = el('div', 'ap-actions'), d = S.dialog(say('Leave without saving?', 'تطلعوا بدون حفظ؟'), [el('p', '', say('What you wrote on this visit is not saved yet.', 'اللي كتبتوه بهالزيارة لسا ما انحفظ.')), acts]);
      acts.append(button('screen-flow-primary', say('Stay here', 'خلّونا هون'), () => d.close()), button('screen-flow-secondary', say('Leave it', 'اتركوه'), () => { d.close(); go(); }));
    };
    return select;
  }
  X.start('spaceVisit', ['Before and after a visit', 'قبل الزيارة وبعدها'], child => {
    const model = J.build(child), ids = [...model.bookings.map(b => b.id), ...model.state.visits.map(v => v.id)]; let key = chosen || model.upcoming?.id || model.visit?.bookingId || model.visit?.id || 'new'; if (!ids.includes(key)) key = 'new'; const owner = model.state.visits.find(v => v.id === key && v.bookingId); if (owner && model.bookings.some(b => b.id === owner.bookingId)) key = owner.bookingId; chosen = key;
    const b = model.bookings.find(x => x.id === key), old = model.state.visits.find(v => v.id === key || v.bookingId === key) || {}, form = el('form', 'sx-visit'), line = X.line();
    const before = el('section', 'cr-card sx-form'), after = el('section', 'cr-card sx-form'), who = X.text(old.specialist || b?.specialistName || ''), date = el('input'); date.type = 'date'; date.value = old.date || b?.date || '';
    const questions = X.area(old.questions || '', 4), notes = X.area(old.notes || '', 2), bring = X.check(say('Take ' + X.nm() + '’s card with us', 'ناخد بطاقة ' + X.nm() + ' معنا'), old.bringAbout), learned = X.area(old.learned || '', 4), later = X.area(old.nextQuestion || model.pendingQuestion?.note || '', 2), done = X.check(say('We went to this visit', 'رحنا على هالزيارة'), old.done), asked = model.pendingQuestion ? X.check(say('We talked about our saved question', 'حكينا بسؤالنا المحفوظ'), false) : null;
    const top = el('div', 'st-form'); top.append(X.field(say('Specialist', 'المختص'), who), X.field(say('Date', 'التاريخ'), date)); const links = el('div', 'wl-ways'), mine = window.RafiqSupportStart?.questionText(child, q => S.ar() ? q.ar : q.en);
    if (mine) links.append(button('sp-link', say('Add my saved questions', 'ضيفوا أسئلتنا المحفوظة'), () => { const now = questions.value.split('\n'); questions.value = [questions.value.trim(), ...mine.split('\n').filter(q => !now.includes(q))].filter(Boolean).join('\n'); dirty = true; questions.focus(); })); else links.append(link('sp-link', say('See ready questions', 'شوفوا أسئلة جاهزة'), X.at('StartGuide#questions'))); links.append(link('sp-link', say('Open the card', 'افتحوا البطاقة'), X.at('AboutMe?view=1')));
    before.append(el('h2', '', say('Before', 'قبل')), top, X.field(say('What do you want to ask?', 'شو بدكم تسألوا؟'), questions), links, X.field(say('What should the specialist know?', 'شو لازم يعرف المختص؟'), notes), bring);
    after.append(el('h2', '', say('After', 'بعد')), X.field(say('What did you agree on?', 'على شو اتفقتوا؟'), learned), X.field(say('What do you want to ask next time?', 'شو بدكم تسألوا المرة الجاية؟'), later), done); if (asked) after.append(asked); after.append(link('sp-link', say('Save an idea to practise at home', 'احفظوا فكرة تطبّقوها بالبيت'), X.at('SupportPractice')));
    const go = el('button', 'screen-flow-primary', say('Save', 'احفظوا')), foot = el('div', 'st-foot sx-savebar'); go.type = 'submit';
    foot.append(go, button('sp-link', say('Print', 'اطبعوا'), () => { const page = el('div'); page.append(el('h1', '', say('Visit', 'الزيارة'))); for (const [label, input] of [[say('Specialist', 'المختص'), who], [say('Date', 'التاريخ'), date], [say('Our questions', 'أسئلتنا'), questions], [say('Good to know', 'لازم تعرفوا'), notes], [say('What we agreed on', 'على شو اتفقنا'), learned], [say('Next time', 'المرة الجاية'), later]]) if (input.value.trim()) page.append(el('h2', '', label), el('p', '', input.value)); X.print(page); }), line);
    form.append(before, after, foot); form.oninput = () => { dirty = true; };
    form.onsubmit = async e => { e.preventDefault(); if (![who, date, questions, notes, learned, later].some(i => i.value.trim())) { line.textContent = say('Write something first.', 'اكتبوا إشي أول.'); return; } go.disabled = true;
      try { await X.keep(c => J.visit(c, { id: old.id, bookingId: b?.id || null, specialist: who.value, date: date.value, questions: questions.value, notes: notes.value, bringAbout: bring.input.checked, learned: learned.value, nextQuestion: later.value, done: done.input.checked, reviewedLogId: asked?.input.checked ? model.pendingQuestion.id : null })); dirty = false; chosen = b?.id || J.state(X.child).visits.at(-1).id; X.tell(say('Saved. Only your family sees it.', 'انحفظت. بس عيلتكم بتشوفها.')); X.paint(); X.root.querySelector('.ap-said')?.focus(); } catch (error) { go.disabled = false; line.textContent = X.friendly(error); } };
    const select = pick(model, key), parts = [X.head(say('Before and after a visit', 'قبل الزيارة وبعدها'), say('Your own notes. Nothing is sent to the specialist.', 'ملاحظاتكم الخاصة. ما بينبعث إشي للمختص.'))]; if (select) { const f = X.field(say('Which visit?', 'أي زيارة؟'), select); f.classList.add('sx-pick'); parts[0].append(f); } parts.push(form); return parts;
  });
  window.addEventListener('beforeunload', e => { if (dirty) { e.preventDefault(); e.returnValue = ''; } });
})();
