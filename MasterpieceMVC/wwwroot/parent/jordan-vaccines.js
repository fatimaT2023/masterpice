/* Jordan national immunization schedule (Ministry of Health, national programme) for the
   parent Health page: due dates from the child's birthday, status per visit, and a quick
   way for the parent to record or edit a dose. Doses are saved as normal vaccine records
   (RafiqHealthRecords) with a scheduleKey, so counts elsewhere stay in sync.
   Sources: MoH national programme; PCV13 added for children born from 1 Jan 2025
   (2, 4 months, booster at 12 months); varicella added 2026 (one dose at 12 months,
   children born from 1 Jan 2025). Parents should always confirm with the vaccination card. */
(() => {
  'use strict';
  const p = (en, ar) => ({ en, ar });
  const NEW_2025 = '2025-01-01';
  // months: age in months when due (school doses use years via months)
  let visits = [
    { id: 'birth', months: 0, label: p('First month', 'الشهر الأول'), doses: [
      { key: 'bcg', name: p('BCG (tuberculosis)', 'السل (BCG)') } ] },
    { id: 'm2', months: 2, label: p('2 months', 'عمر شهرين'), doses: [
      { key: 'hexa1', name: p('Hexavalent – dose 1', 'السداسي – الجرعة ١'), note: p('Diphtheria, tetanus, whooping cough, polio (IPV), Hib, hepatitis B', 'الخناق، الكزاز، السعال الديكي، شلل الأطفال (حقن)، المستدمية، التهاب الكبد ب') },
      { key: 'rota1', name: p('Rotavirus – dose 1', 'الروتا – الجرعة ١') },
      { key: 'pcv1', name: p('Pneumococcal (PCV13) – dose 1', 'المكورات الرئوية – الجرعة ١'), from: NEW_2025 } ] },
    { id: 'm3', months: 3, label: p('3 months', 'عمر ٣ أشهر'), doses: [
      { key: 'hexa2', name: p('Hexavalent – dose 2', 'السداسي – الجرعة ٢') },
      { key: 'opv1', name: p('Oral polio – dose 1', 'شلل الأطفال الفموي – الجرعة ١') },
      { key: 'rota2', name: p('Rotavirus – dose 2', 'الروتا – الجرعة ٢') } ] },
    { id: 'm4', months: 4, label: p('4 months', 'عمر ٤ أشهر'), doses: [
      { key: 'hexa3', name: p('Hexavalent – dose 3', 'السداسي – الجرعة ٣') },
      { key: 'opv2', name: p('Oral polio – dose 2', 'شلل الأطفال الفموي – الجرعة ٢') },
      { key: 'rota3', name: p('Rotavirus – dose 3', 'الروتا – الجرعة ٣') },
      { key: 'pcv2', name: p('Pneumococcal (PCV13) – dose 2', 'المكورات الرئوية – الجرعة ٢'), from: NEW_2025 } ] },
    { id: 'm9', months: 9, label: p('9 months', 'عمر ٩ أشهر'), doses: [
      { key: 'measles', name: p('Measles', 'الحصبة') },
      { key: 'opv3', name: p('Oral polio – dose 3', 'شلل الأطفال الفموي – الجرعة ٣') } ] },
    { id: 'm12', months: 12, label: p('12 months', 'عمر سنة'), doses: [
      { key: 'mmr1', name: p('MMR – dose 1', 'الثلاثي الفيروسي (حصبة، نكاف، حصبة ألمانية) – الجرعة ١') },
      { key: 'hepa1', name: p('Hepatitis A – dose 1', 'التهاب الكبد أ – الجرعة ١') },
      { key: 'pcv3', name: p('Pneumococcal (PCV13) – booster', 'المكورات الرئوية – الجرعة المعززة'), from: NEW_2025 },
      { key: 'varicella', name: p('Chickenpox (varicella)', 'جدري الماء'), from: NEW_2025 } ] },
    { id: 'm18', months: 18, label: p('18 months', 'عمر سنة ونص'), doses: [
      { key: 'mmr2', name: p('MMR – dose 2', 'الثلاثي الفيروسي – الجرعة ٢') },
      { key: 'dtp_b', name: p('DTP booster', 'الثلاثي البكتيري – جرعة معززة') },
      { key: 'opv_b', name: p('Oral polio booster', 'شلل الأطفال الفموي – جرعة معززة') },
      { key: 'hepa2', name: p('Hepatitis A – dose 2', 'التهاب الكبد أ – الجرعة ٢') } ] },
    { id: 'school1', months: 72, school: true, label: p('First grade (about 6 years)', 'الصف الأول (حوالي ٦ سنين)'), doses: [
      { key: 'school_td', name: p('Tetanus–diphtheria school booster', 'الكزاز والخناق – جرعة مدرسية') },
      { key: 'school_opv', name: p('Oral polio school booster', 'شلل الأطفال الفموي – جرعة مدرسية') } ] },
    { id: 'school10', months: 180, school: true, label: p('Tenth grade (about 15 years)', 'الصف العاشر (حوالي ١٥ سنة)'), doses: [
      { key: 'td10', name: p('Tetanus–diphtheria (Td)', 'الكزاز والخناق (Td)') } ] }
  ];

  // The administrator can add, change or turn off doses (Content page): the list of the database takes the place of the one above.
  let list = [];
  try { list = JSON.parse(RafiqData.getItem('rafiqVaccines') || '[]'); } catch { /* the list above stays */ }
  const ageLabel = m => m >= 12 && m % 12 === 0 ? p(m === 12 ? '1 year' : m / 12 + ' years', m === 12 ? 'سنة' : m === 24 ? 'سنتين' : m / 12 + (m <= 120 ? ' سنين' : ' سنة'))
    : p(m + (m === 1 ? ' month' : ' months'), m === 1 ? 'شهر' : m === 2 ? 'شهرين' : m + (m <= 10 ? ' أشهر' : ' شهر'));
  if (list.length) visits = [...new Set(list.map(d => d.months))].sort((a, b) => a - b).map(months => ({
    ...(visits.find(v => v.months === months) || { id: 'age' + months, months, label: ageLabel(months) }),
    doses: list.filter(d => d.months === months).map(d => ({ key: d.key, name: p(d.en, d.ar), note: d.noteEn ? p(d.noteEn, d.noteAr) : undefined, from: d.from, off: d.off }))
  }));

  const ar = () => document.documentElement.lang !== 'en';
  // The same digits as the rest of the page in both languages.
  const t = v => String(v && typeof v === 'object' ? v[ar() ? 'ar' : 'en'] : v).replace(/[٠-٩]/g, d => '٠١٢٣٤٥٦٧٨٩'.indexOf(d));
  const say = (en, arabic) => ar() ? arabic : en;
  const make = (tag, cls, text) => { const el = document.createElement(tag); if (cls) el.className = cls; if (text !== undefined) el.textContent = text; return el; };
  const button = (cls, text, click) => { const el = make('button', cls, text); el.type = 'button'; el.onclick = click; return el; };
  const iso = d => [d.getFullYear(), String(d.getMonth() + 1).padStart(2, '0'), String(d.getDate()).padStart(2, '0')].join('-');
  const addMonths = (dob, m) => { const [y, mo, d] = dob.split('-').map(Number); const last = new Date(y, mo - 1 + m + 1, 0).getDate(); return new Date(y, mo - 1 + m, Math.min(d, last)); };
  const fmt = d => new Date(d + (d.length === 10 ? 'T12:00:00' : '')).toLocaleDateString(ar() ? 'ar-JO-u-nu-latn' : 'en-GB', { day: 'numeric', month: 'long', year: 'numeric' });

  function child() {
    try { const id = window.RafiqFamily?.selected?.() || new URLSearchParams(location.search).get('child'); return window.RafiqSetup.readChildren().find(c => c.id === id) || null; } catch { return null; }
  }
  function plan(c, today = new Date()) {
    let records = [];
    try { records = window.RafiqHealthRecords.read('vaccine', c.id).filter(r => !r._deletedAt); } catch { records = []; }
    const byKey = new Map(records.filter(r => r.scheduleKey).map(r => [r.scheduleKey, r]));
    const ageMonths = (() => { const a = window.RafiqSetup?.ageFromBirth?.(c.dateOfBirth, today); return a ? a.totalMonths : 0; })();
    return visits.map(v => {
      const doses = v.doses.filter(d => byKey.has(d.key) || !d.off && (!d.from || c.dateOfBirth >= d.from)).map(d => ({ ...d, record: byKey.get(d.key) || null }));
      const due = addMonths(c.dateOfBirth, v.months);
      const doneCount = doses.filter(d => d.record).length;
      const days = Math.round((due - today) / 86400000);
      let status = doneCount === doses.length ? 'done' : days > 21 ? 'upcoming' : days >= -30 ? 'due' : 'late';
      if (v.school && ageMonths < v.months - 6 && doneCount === 0) status = 'upcoming';
      return { ...v, doses, due, days, status, doneCount };
    }).filter(v => v.doses.length);
  }

  const short = {
    birth: p('Birth', 'الولادة'), m2: p('2 mo', 'شهرين'), m3: p('3 mo', '٣ أشهر'), m4: p('4 mo', '٤ أشهر'), m9: p('9 mo', '٩ أشهر'),
    m12: p('1 year', 'سنة'), m18: p('1½ years', 'سنة ونص'), school1: p('Grade 1', 'الصف ١'), school10: p('Grade 10', 'الصف ١٠')
  };
  const statusText = { done: p('Done', 'تمّ'), due: p('Due now', 'موعده هسا'), late: p('Not recorded', 'مش مسجّل'), upcoming: p('Later', 'لقدّام') };
  let chosen = null;   // the visit whose doses are open; empty means the first one that needs attention

  function render() {
    const host = document.getElementById('vaccineSchedule'), c = child();
    if (!host || !c || !window.RafiqHealthRecords) return;
    host.hidden = !c.dateOfBirth;
    if (!c.dateOfBirth) return;
    const visitsPlan = plan(c), all = visitsPlan.flatMap(v => v.doses), done = all.filter(d => d.record).length;
    const waiting = visitsPlan.filter(v => v.status === 'late' || v.status === 'due'), next = visitsPlan.find(v => v.status === 'due') || visitsPlan.find(v => v.status === 'upcoming');
    summary(done, all.length, visitsPlan.filter(v => v.status === 'late').length, next);

    const current = visitsPlan.find(v => v.id === chosen) || waiting[0] || next || visitsPlan[visitsPlan.length - 1];
    const head = make('header', 'vx-head');
    head.append(make('h2', '', say('Vaccines', 'المطاعيم')), make('p', '', say('Jordan Ministry of Health schedule', 'حسب جدول وزارة الصحة الأردنية')));
    const steps = make('div', 'vx-steps'); steps.setAttribute('role', 'group'); steps.setAttribute('aria-label', say('Vaccine visits', 'زيارات المطاعيم'));
    for (const v of visitsPlan) {
      const step = button('vx-step is-' + v.status, undefined, () => { chosen = v.id; render(); document.querySelector('.vx-step[aria-pressed=true]')?.focus({ preventScroll: true }); });
      step.setAttribute('aria-pressed', String(v === current)); step.setAttribute('aria-label', t(v.label) + ': ' + t(statusText[v.status]));
      step.append(make('span', 'vx-dot', v.status === 'done' ? '✓' : ''), make('span', '', t(short[v.id] || v.label)));
      steps.append(step);
    }
    host.replaceChildren(head, steps, visit(c, current), foot());
    const pressed = steps.querySelector('[aria-pressed=true]');
    steps.scrollLeft += pressed.getBoundingClientRect().left - steps.getBoundingClientRect().left - (steps.clientWidth - pressed.offsetWidth) / 2;
  }

  // The page header: how much is recorded, and the next visit.
  function summary(done, total, late, next) {
    const ring = document.getElementById('healthRing'), lines = document.getElementById('healthSummary');
    if (!ring || !lines) return;
    ring.hidden = false; ring.style.setProperty('--part', Math.round(done / total * 100) + '%');
    ring.replaceChildren(make('b', '', done + '/' + total)); ring.setAttribute('role', 'img'); ring.setAttribute('aria-label', say(done + ' of ' + total + ' vaccine doses recorded', done + ' من ' + total + ' جرعة مسجّلة'));
    lines.replaceChildren(make('strong', '', next ? say('Next vaccine: ', 'المطعوم الجاي: ') + t(next.label) + (next.school ? '' : ' · ' + fmt(iso(next.due))) : done === total ? say('All vaccines on the schedule are recorded.', 'كل مطاعيم الجدول مسجّلة.') : say('No more visits on the schedule.', 'ما في زيارات جاي بالجدول.')));
    if (late) lines.append(make('span', '', say((late === 1 ? '1 earlier visit is' : late + ' earlier visits are') + ' not recorded. Copy the dates from the vaccination card, or ask your health centre if one was missed.', (late === 1 ? 'في زيارة سابقة مش مسجّلة.' : late === 2 ? 'في زيارتين سابقات مش مسجّلات.' : 'في ' + late + ' زيارات سابقة مش مسجّلة.') + ' انقلوا التواريخ من بطاقة المطاعيم، واسألوا المركز الصحي إذا فات إشي.')));
  }

  function visit(c, v) {
    const box = make('div', 'vx-visit is-' + v.status), top = make('div', 'vx-visit-top'), when = make('div'), left = v.doses.filter(d => !d.record);
    when.append(make('h3', '', t(v.label)), make('p', '', v.school ? say('Given at school', 'بينعطى بالمدرسة') : fmt(iso(v.due))));
    top.append(when, make('span', 'vx-badge', t(statusText[v.status]) + (v.status !== 'done' && v.doneCount ? ' · ' + v.doneCount + '/' + v.doses.length : '')));
    const formSlot = make('div', 'vx-form-slot');
    if (left.length > 1 && v.status !== 'upcoming') top.append(button('screen-flow-primary vx-all', v.doneCount ? say('Record the rest', 'سجّلوا الباقي') : say('Record the whole visit', 'سجّلوا الزيارة كلها'), () => openForm(formSlot, c, left, v)));
    const list = make('ul', 'vx-doses');
    for (const d of v.doses) {
      const row = make('li', d.record ? 'is-done' : ''), name = make('div'), actions = make('div', 'vx-actions');
      name.append(make('strong', '', t(d.name)));
      if (d.record) name.append(make('small', '', fmt(d.record.date) + (d.record.provider ? ' · ' + d.record.provider : '')));
      else if (d.note) name.append(make('small', '', t(d.note)));
      if (d.record) actions.append(button('vx-link', say('Edit', 'تعديل'), () => openForm(formSlot, c, [d], v)), button('vx-link', say('Undo', 'إلغاء'), () => {
        try { window.RafiqHealthRecords.removed('vaccine', c.id, d.record.id, true); chosen = v.id; refresh(); } catch (e) { formSlot.replaceChildren(make('p', 'vx-error', e.message)); }
      }));
      else actions.append(button('vx-link', say('Record', 'سجّلوا'), () => openForm(formSlot, c, [d], v)));
      row.append(make('span', 'vx-tick', d.record ? '✓' : ''), name, actions); list.append(row);
    }
    box.append(top, formSlot, list);
    return box;
  }

  function foot() {
    const box = make('footer', 'vx-foot'), more = make('details');
    more.append(make('summary', '', say('A guide only. Confirm with the vaccination card or your health centre.', 'هاد دليل بس. تأكدوا من بطاقة المطاعيم أو المركز الصحي.')),
      make('p', '', say('Based on the Jordan Ministry of Health national programme. Pneumococcal was added in 2025 and chickenpox in 2026, for children born from 2025. Rafiq does not give medical advice.', 'حسب البرنامج الوطني للتطعيم بوزارة الصحة الأردنية. المكورات الرئوية انضافت سنة 2025 وجدري الماء سنة 2026، لمواليد 2025 وبعد. رفيق ما بيعطي نصيحة طبية.')));
    box.append(more, button('vx-link', say('Add a vaccine that is not on the schedule', 'أضيفوا مطعوم مش بالجدول'), () => window.RafiqHealthJournal?.open('vaccine')));
    return box;
  }

  // One date and place for one dose, or for every dose given at the same visit.
  function openForm(slot, c, doses, v) {
    const record = doses[0].record, form = make('form', 'vx-form'), today = iso(new Date()); form.noValidate = true;
    const field = (text, input) => { const label = make('label', '', text); label.append(input); return label; };
    const date = make('input'); date.type = 'date'; date.required = true; date.min = c.dateOfBirth; date.max = today;
    date.value = record?.date || (iso(v.due) <= today ? iso(v.due) : today);
    const place = make('input'); place.maxLength = 80; place.placeholder = say('e.g. health centre', 'مثلًا: المركز الصحي'); place.value = record?.provider || '';
    const save = make('button', 'screen-flow-primary', say('Save', 'حفظ')), error = make('p', 'vx-error'); save.type = 'submit'; error.setAttribute('role', 'alert');
    form.append(make('p', 'vx-form-title', doses.length > 1 ? say(doses.length + ' vaccines given together', doses.length === 2 ? 'مطعومين انعطوا سوا' : doses.length + ' مطاعيم انعطت سوا') : t(doses[0].name)),
      field(say('Date given', 'تاريخ المطعوم'), date), field(say('Where (optional)', 'وين (اختياري)'), place), save, button('vx-link', say('Cancel', 'إلغاء'), () => slot.replaceChildren()), error);
    form.onsubmit = e => {
      e.preventDefault();
      if (!date.value) { error.textContent = say('Choose the date.', 'اختاروا التاريخ.'); return; }
      try {
        doses.forEach((d, i) => window.RafiqHealthRecords.save('vaccine', c, { name: t(d.name), date: date.value, provider: place.value, note: t(v.label), scheduleKey: d.key }, { id: d.record?.id || null, quiet: i < doses.length - 1 }));
        // A finished visit moves on to the next one that needs a date.
        chosen = record || plan(c).find(x => x.id === v.id)?.status !== 'done' ? v.id : null;
        refresh();
      } catch (err) { error.textContent = err.fields?.date ? say('The date must be after the birth date and not in the future.', 'التاريخ لازم يكون بعد الولادة ومش بالمستقبل.') : (err.message || 'Error'); }
    };
    slot.replaceChildren(form); date.focus({ preventScroll: true }); form.scrollIntoView({ block: 'nearest' });
  }

  // The list of all records, the side cards and this schedule are drawn again together.
  function refresh() { if (window.RafiqHealthJournal) window.RafiqHealthJournal.reload(); else render(); }

  window.RafiqJordanVaccines = { visits, plan, render };
})();
