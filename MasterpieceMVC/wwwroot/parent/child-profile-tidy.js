/* "My child" page: one calm screen. The header says who the child is, the story is a small grid of
   cards that open their own edit step, and measurements and specialists sit beside it.
   Data and existing controls are reused; what the tabs already offer is not repeated. */
(() => {
  'use strict';
  const ar = () => (document.documentElement.lang || 'ar') !== 'en';
  const say = (en, arabic) => ar() ? arabic : en;
  const el = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text !== undefined) n.textContent = text; return n; };
  const icons = {
    health: '<path d="M12 20s-7.5-4.6-7.5-10.2A4.3 4.3 0 0 1 12 7.2a4.3 4.3 0 0 1 7.5 2.6C19.5 15.4 12 20 12 20Z"/>',
    feeding: '<path d="M20 14.5A8.5 8.5 0 0 1 9.5 4 8.5 8.5 0 1 0 20 14.5Z"/>',
    play: '<path d="M4 13h7v7H4zM13 13h7v7h-7zM8.5 4h7v7h-7z"/>',
    goals: '<path d="M21 12a8 8 0 0 1-11.8 7L4 20l1.2-4.6A8 8 0 1 1 21 12Z"/><path d="M9 12h.01M13 12h.01M17 12h.01"/>'
  };

  function childNow() {
    try {
      const id = new URLSearchParams(location.search).get('child') || window.RafiqFamily?.selected?.();
      return window.RafiqSetup?.readChildren?.().find(c => c.id === id) || null;
    } catch { return null; }
  }

  // Birth date, girl/boy and on time/early in one line.
  function facts(child) {
    const girl = child.gender === 'female', born = child.dateOfBirth || child.dob || child.birthDate, out = [];
    if (window.RafiqSetup.ageFromBirth(born)) out.push(say('Born ', 'مواليد ') + new Date(born + 'T12:00:00').toLocaleDateString(ar() ? 'ar-JO-u-nu-latn' : 'en-GB', { day: 'numeric', month: 'long', year: 'numeric' }));
    if (['male', 'female'].includes(child.gender)) out.push(girl ? say('Girl', 'بنت') : say('Boy', 'ولد'));
    if (child.bornBeforeDueDate === 'yes') out.push(say('Born early', girl ? 'انولدت قبل موعدها' : 'انولد قبل موعده'));
    if (child.bornBeforeDueDate === 'no') out.push(say('Born on time', girl ? 'انولدت بموعدها' : 'انولد بموعده'));
    return out;
  }

  function tidy() {
    const main = document.querySelector('main'), hero = document.querySelector('.child-profile-hero'), child = childNow();
    const mainCol = document.querySelector('.child-profile-main'), side = document.querySelector('.child-profile-side');
    if (!main || !hero || !child || !mainCol || !side) return;
    document.body.classList.add('profile-tidy');
    const info = hero.querySelector('.profile-hero-info');
    const hide = node => { if (node && !node.hidden) node.hidden = true; };

    const tabs = main.querySelector(':scope > .parent-records-tabs');
    if (tabs && main.firstElementChild !== tabs) main.prepend(tabs);

    // Header: age in years and months, then the facts in one line.
    const context = window.RafiqSetup.childContext(child), age = document.getElementById('profileAge');
    if (context.chronological && age) {
      age.dataset.noTranslate = '';
      age.textContent = window.RafiqChildAge(context.chronological, ar()) + (context.basis === 'corrected' && context.development ? ' · ' + say('corrected: ', 'المصحّح: ') + window.RafiqChildAge(context.development, ar()) : '');
    }
    let line = info.querySelector('.profile-facts');
    if (!line) { line = el('ul', 'profile-facts'); line.dataset.noTranslate = ''; age.after(line); }
    line.replaceChildren(...facts(child).map(text => el('li', '', text)));

    // Support choice: one small line inside the header.
    const support = document.getElementById('supportModeCard');
    if (support) {
      if (support.parentElement !== info) { support.classList.add('is-compact'); info.append(support); }
      const sp = child.supportProfile || {}, head = support.querySelector('h2'), change = support.querySelector('button');
      const situation = /^diagnosed/.test(sp.situation) ? say('Has a diagnosis', 'عنده تشخيص') : sp.situation === 'worried' ? say('We have a concern', 'عندنا قلق') : sp.situation === 'none' ? say('All good for now', 'ماشي تمام') : say('Not chosen yet', 'لسا ما اخترتوا');
      const focus = { autism: ['Autism', 'التوحد'], speech_language: ['Speech and language', 'النطق واللغة'], social: ['Social communication', 'التواصل الاجتماعي'], other: ['Other', 'غير ذلك'] }[sp.focus];
      if (head) { head.dataset.noTranslate = ''; head.textContent = say('Support: ', 'الدعم: ') + (child.gender === 'female' && /^diagnosed/.test(sp.situation) ? say('Has a diagnosis', 'عندها تشخيص') : situation) + (focus ? ' · ' + focus[ar() ? 1 : 0] : ''); }
      if (change) { change.dataset.noTranslate = ''; change.textContent = sp.situation ? say('Change', 'تغيير') : say('Choose', 'اختاروا'); }
    }

    // The same picture as Home when there is no photo.
    const avatar = document.getElementById('profileAvatar'), drawn = !child.photo && !child.avatar && ['male', 'female'].includes(child.gender);
    avatar.classList.toggle('has-illustration', drawn); avatar.classList.toggle('is-boy', drawn && child.gender === 'male'); avatar.classList.toggle('is-girl', drawn && child.gender === 'female');
    if (drawn) avatar.setAttribute('aria-label', say('Illustration for ', 'رسم توضيحي لـ ') + (child.name || ''));

    const edit = document.querySelector('#editChildProfile span'), carers = document.querySelector('#openCaregiversModal span');
    for (const [node, text] of [[edit, say('Edit', 'تعديل')], [carers, say('Family', 'العيلة')]]) if (node) { node.dataset.noTranslate = ''; node.textContent = text; }

    // Already in the header, the tabs, the Health page or the main links.
    hide(hero.querySelector('.parent-cycle-help'));
    hide(document.getElementById('childDetails')?.closest('section'));
    hide(document.getElementById('profileVaccineCount')?.closest('section'));
    hide(document.querySelector('.child-profile-links')?.closest('section'));
    hide(document.getElementById('questionFeatureSummary'));
    [...main.querySelectorAll(':scope > a.screen-flow-link')].filter(a => /parent-dashboard\.html/.test(a.getAttribute('href') || '')).forEach(hide);

    story(child, mainCol.querySelector('.rafiq-child-story'));
    measurements(child, document.getElementById('profileMeasurementsHeading')?.closest('section'), side);

    const box = document.getElementById('profileContent');
    hide(box.querySelector(':scope > p.screen-flow-small'));
  }

  function story(child, card) {
    if (!card || !window.RafiqChildStoryView) return;
    const rows = window.RafiqChildStoryView.build(child), drawnRows = [...card.querySelectorAll('.rafiq-story-row')];
    if (drawnRows.length !== rows.length) return;
    const done = rows.filter(r => r.id !== 'age' && r.recorded).length, total = rows.length - 1;
    drawnRows.forEach((row, i) => {
      const { id, recorded } = rows[i];
      if (id === 'age') { row.hidden = true; return; }   // the header says it
      row.classList.toggle('is-empty', !recorded);
      if (!row.querySelector('.story-icon')) { const icon = el('span', 'story-icon'); icon.setAttribute('aria-hidden', 'true'); icon.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round">' + icons[id] + '</svg>'; row.prepend(icon); row.querySelector(':scope > a')?.append(el('span', 'story-hit')); }
    });
    let head = card.querySelector('.story-head');
    if (!head) { head = el('div', 'story-head'); head.dataset.noTranslate = ''; card.prepend(head); head.append(card.querySelector('h2'), el('span', 'story-count'), el('p', 'story-hint')); }
    const title = head.querySelector('h2'); title.dataset.noTranslate = ''; title.textContent = say('About ', 'حكاية ') + (child.name || '');
    head.querySelector('.story-count').textContent = done === total ? say('Complete ✓', 'مكتملة ✓') : say(done + ' of ' + total, done + ' من ' + total);
    const hint = head.querySelector('.story-hint'); hint.hidden = done === total;
    hint.textContent = say('The more you add, the closer our ideas fit your child.', 'كل ما ضفتوا أكتر، أفكارنا بتناسب طفلكم أكتر.');
  }

  function measurements(child, card, side) {
    if (!card) return;
    if (card.parentElement !== side) side.prepend(card);
    card.classList.add('profile-measures');
    const count = card.querySelector('details'); if (count) count.hidden = true;   // the full list lives in "Health and vaccines"
    try {   // the date alone, in the page's language
      const records = window.RafiqHealthRecords.read('growth', child.id).filter(x => !x._deletedAt).sort((a, b) => String(b.date).localeCompare(String(a.date)));
      for (const [field, id] of [['weight', 'profileWeightDate'], ['height', 'profileHeightDate']]) {
        const latest = records.find(x => Number(x[field]) > 0), node = document.getElementById(id);
        if (!latest || !node) continue;
        node.dataset.noTranslate = ''; node.textContent = new Date(latest.date + 'T12:00:00').toLocaleDateString(ar() ? 'ar-JO-u-nu-latn' : 'en-GB', { day: 'numeric', month: 'short', year: 'numeric' });
      }
    } catch { /* keep the dates already shown */ }
    const none = card.querySelector('.profile-measurement-empty'), link = card.querySelector('.profile-section-heading a');
    if (link) { link.dataset.noTranslate = ''; link.textContent = none ? say('Add', 'إضافة') : say('Update', 'تحديث'); }
    if (none) { none.dataset.noTranslate = ''; none.textContent = say('Add the first weight and height to follow the growth here.', 'ضيفوا أول وزن وطول لتتابعوا النمو من هون.'); }
  }

  const run = () => { try { tidy(); } catch { /* keep the original layout */ } };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', run); else run();
  window.addEventListener('load', () => { run(); setTimeout(run, 400); });
  document.addEventListener('rafiq-child-change', () => setTimeout(run));
  new MutationObserver(() => setTimeout(run, 150)).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  // The support card is drawn again after a change; bring it back into the header.
  new MutationObserver(() => { const card = document.getElementById('supportModeCard'); if (card && !card.parentElement.classList.contains('profile-hero-info')) run(); })
    .observe(document.documentElement, { childList: true, subtree: true });
})();
