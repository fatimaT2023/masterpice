/* "Choose what fits": what the child enjoys and can join in now. It guides which activities are suggested;
   the rules are in activity-matching.js and daily-moments.js. Opened from activities.html. */
(() => {
  'use strict';
  const text = s => document.documentElement.lang === 'en' ? s : (window.RafiqHomeArabic?.[s] || s), say = (en, arabic) => document.documentElement.lang === 'en' ? en : arabic;
  function open(child, onSaved) {
    const { el } = window.RafiqServicesKit, match = window.RafiqActivityMatching, daily = window.RafiqDailyMoments, now = match.profile(child), likes = new Set(daily.preferences(child).comfortable), focus = new Set(now.focusSkills), abilities = { ...now.abilities }, girl = child.gender === 'female';
    const dialog = el('dialog', 'cr-dialog pl-fit'), form = el('form'), head = el('div', 'cr-dialog-head'), top = el('div'), title = el('h2', '', say('What suits ', 'شو بيناسب ') + (child.name || say('your child', 'طفلكم')) + say('?', '؟')), close = el('button', 'cr-close', '×'), status = el('p', 'pl-fit-status'), save = el('button', 'screen-flow-primary', say('Save', 'حفظ'));
    dialog.dataset.noTranslate = ''; title.id = 'fitTitle'; dialog.setAttribute('aria-labelledby', 'fitTitle'); close.type = 'button'; close.setAttribute('aria-label', say('Close', 'إغلاق')); close.onclick = () => dialog.close(); save.type = 'submit'; status.setAttribute('role', 'status');
    top.append(title, el('p', '', say('It helps us suggest better activities. It is not a test.', 'بيساعدنا نقترح أنشطة أنسب. مش اختبار.'))); head.append(top, close); form.append(head);
    const group = label => { const f = el('fieldset'); f.append(el('legend', '', label)); form.append(f); return f; };
    const chips = (label, options, set) => { const f = group(label); for (const [key, name] of Object.entries(options)) { const b = el('button', 'pl-fit-chip', text(name)); b.type = 'button'; b.setAttribute('aria-pressed', String(set.has(key))); b.onclick = () => { set.has(key) ? set.delete(key) : set.add(key); b.setAttribute('aria-pressed', String(set.has(key))); }; f.append(b); } };
    chips(say('Enjoys', girl ? 'بتحب' : 'بيحب'), daily.comfortLabels, likes);
    chips(say('We would like to practise', 'حابين نتدرّب على'), match.skills, focus);
    let level;
    // Activities that need a skill, or more independence, start at one year.
    if ((window.RafiqSetup.childContext(child).development?.totalMonths ?? 0) >= 12) {
      const f = group(say('Joins in now', girl ? 'بتقدر تشارك هلّق بـ' : 'بيقدر يشارك هلّق بـ'));
      for (const [key, name] of Object.entries(match.abilities)) {
        const row = el('div', 'pl-fit-row'), pick = el('span', 'pl-fit-pick'); pick.setAttribute('role', 'group'); pick.setAttribute('aria-label', text(name));
        for (const [value, label] of [['comfortable', say('Yes', 'آه')], ['with_support', say('With help', 'بمساعدة')], ['not_yet', say('Not yet', 'لسا')]]) { const b = el('button', '', label); b.type = 'button'; b.setAttribute('aria-pressed', String(abilities[key] === value)); b.onclick = () => { abilities[key] = abilities[key] === value ? 'unknown' : value; for (const o of pick.children) o.setAttribute('aria-pressed', String(o === b && abilities[key] === value)); }; pick.append(b); }
        row.append(el('span', '', text(name)), pick); f.append(row);
      }
      const box = el('div', 'pl-fit-row'), label = el('label', '', say('Who leads the play?', 'مين بيقود اللعب؟')); level = el('select'); level.id = 'fitLevel'; label.htmlFor = 'fitLevel';
      for (const [value, name] of Object.entries(match.levels)) level.append(new Option(text(name), value)); level.value = String(now.maxDifficulty); box.append(label, level); f.append(box);
    }
    form.append(save, status);
    form.onsubmit = event => {
      event.preventDefault();
      try {
        match.saveProfile(child, { abilities, focusSkills: [...focus], maxDifficulty: level ? Number(level.value) : now.maxDifficulty });
        RafiqData.setItem('rafiqPlayPreferences_' + child.id, JSON.stringify({ comfortable: [...likes], updatedAt: new Date().toISOString() }));
        dialog.close(); onSaved();
      } catch { status.textContent = say('This was not saved. Please try again.', 'ما انحفظت. جرّبوا كمان مرة.'); }
    };
    dialog.append(form); dialog.addEventListener('close', () => dialog.remove()); dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });
    document.body.append(dialog); dialog.showModal(); title.tabIndex = -1; title.focus();
  }
  window.RafiqActivityFit = { open };
})();
