/* Growth journal: the header, the CDC skills a parent can tick, and the area of a new note.
   Ticks are what the family noticed. They are saved per child as "cdc<months>:<area>:<number>" = "yes" | "not_yet",
   the same keys as the Milestones table; they are not a test or a diagnosis.
   Requires parent-services-kit.js and milestones-cdc.js. */
(() => {
  'use strict';
  const K = window.RafiqServicesKit, { el } = K, guide = window.RafiqMilestoneGuide, ar = () => K.lang() === 'ar', say = (en, arabic) => ar() ? arabic : en;
  const t = v => String(K.t(v)).replace(/[٠-٩]/g, d => '٠١٢٣٤٥٦٧٨٩'.indexOf(d));
  const get = id => document.getElementById(id);
  let state = null, area = null;
  const storeKey = () => 'rafiqMilestoneChecks_' + state.child.id;
  function checks() {
    try { const v = JSON.parse(RafiqData.getItem(storeKey()) || '{}'); return v && typeof v === 'object' && !Array.isArray(v) ? v : {}; } catch { return {}; }
  }
  function ageName(month) {
    if (month >= 24 && month % 12 === 0) { const y = month / 12; return say(y + ' years', y === 2 ? 'سنتين' : y + ' سنين'); }
    return say(month + ' months', month === 2 ? 'شهرين' : month === 12 ? 'سنة' : month < 11 ? month + ' أشهر' : month + ' شهر');
  }

  function header(current, items) {
    const { child, context } = state, name = child.name || say('Your child', 'طفلكم'), ring = get('growthRing'), box = get('growthSummary');
    get('growthTitle').textContent = say(name + '’s growth journal', 'سجل نمو ' + name);
    document.title = get('growthTitle').textContent + ' | ' + say('RAFIQ', 'رفيق');
    const ticks = checks(), seen = items.filter(k => ticks[k] === 'yes').length, waiting = items.filter(k => ticks[k] === 'not_yet').length;
    ring.hidden = !current;
    box.replaceChildren();
    if (!current) {
      box.append(el('span', '', !context.supported ? say('The skills list covers birth until the seventh birthday. Your notes stay here.', 'قائمة المهارات من الولادة لعيد الميلاد السابع. ملاحظاتكم بتضل هون.')
        : context.needsDueDate ? say('Add the expected due date in the child’s details, to choose skills by corrected age.', 'أضيفوا موعد الولادة المتوقع ببيانات الطفل، لنختار المهارات حسب العمر المصحّح.')
        : say('The skills list starts at 2 months. For now, enjoy your baby’s signals and write what you notice.', 'قائمة المهارات بتبلّش من عمر شهرين. هلّق استمتعوا بإشارات طفلكم واكتبوا اللي بتلاحظوه.')));
      return;
    }
    ring.style.setProperty('--part', Math.round(seen / items.length * 100) + '%'); ring.replaceChildren(el('b', '', seen + '/' + items.length));
    ring.setAttribute('role', 'img'); ring.setAttribute('aria-label', say(seen + ' of ' + items.length + ' skills noticed', 'لاحظتوا ' + seen + ' من ' + items.length + ' مهارات'));
    box.append(el('strong', '', seen ? say('You noticed ' + seen + ' of ' + items.length + ' skills', 'لاحظتوا ' + seen + ' من ' + items.length + ' مهارات') : say('Which of these have you seen at home?', 'شو من هالمهارات شفتوه بالبيت؟')));
    const line = el('span', '', waiting >= 2 ? say('Some skills are not showing yet. Every child has their own pace, and a doctor or specialist can help. ', 'في كم مهارة لسا ما بيّنت. كل طفل إله وتيرته، والطبيب أو المختص بيقدر يساعدكم. ')
      : say('Not a test. Tick what you notice, and add a note when something stays with you.', 'مش اختبار. علّموا اللي بتلاحظوه، واكتبوا ملاحظة لما يعلق ببالكم إشي.'));
    if (waiting >= 2) { const a = el('a', '', say('Tell us what you notice', 'احكولنا شو لاحظتوا')); a.href = 'Screening'; line.append(a); }
    box.append(line);
    if (context.basis === 'corrected') box.append(el('span', '', say('Skills follow the corrected age.', 'المهارات حسب العمر المصحّح.')));
  }

  function skills() {
    const current = guide.forContext(state.context), box = get('growthSkills'), keys = [];
    box.hidden = !current;
    if (current) {
      const head = el('header', 'gj-head'), grid = el('div', 'gj-areas'), ticks = checks(), foot = el('footer', 'gj-source');
      head.append(el('h2', '', say('What most children do by ' + ageName(current.month), 'شو بيعملوا أغلب الأطفال بعمر ' + ageName(current.month))));
      for (const [id, domain] of Object.entries(guide.domains)) {
        const card = el('article', 'gj-area'), top = el('header'), list = el('ul'), add = el('button', 'gj-note', say('Write a note', 'اكتبوا ملاحظة'));
        add.type = 'button'; add.onclick = () => pick(id, true); add.setAttribute('aria-label', add.textContent + ': ' + t(domain));
        top.append(K.icon(domain.icon, 'gj-icon', 20), el('h3', '', t(domain)), add);
        (current.items[id] || []).forEach((item, i) => {
          const key = item.key || 'cdc' + current.month + ':' + id + ':' + i, li = el('li', ticks[key] === 'yes' ? 'is-yes' : ticks[key] === 'not_yet' ? 'is-not-yet' : ''), choices = el('span', 'gj-tick');
          keys.push(key); choices.setAttribute('role', 'group'); choices.setAttribute('aria-label', t(item));
          for (const [value, label] of [['yes', say('Seen it', 'شفتها')], ['not_yet', say('Not yet', 'لسا')]]) {
            const b = el('button', '', label); b.type = 'button'; b.dataset.tick = key + '=' + value; b.setAttribute('aria-pressed', String(ticks[key] === value));
            b.onclick = () => tick(key, value); choices.append(b);
          }
          const words = el('span', '', t(item)); if (item.own) words.append(' ', el('small', 'gj-own', say('Added by Rafiq', 'إضافة رفيق')));
          li.append(words, choices); list.append(li);
        });
        card.append(top, list); grid.append(card);
      }
      const link = el('a', '', say('Read the full list (English)', 'القائمة الكاملة (بالإنجليزي)')); link.href = current.resource.source.url; link.target = '_blank'; link.rel = 'noopener noreferrer';
      foot.append(say('Examples from the CDC list, in simple words. ', 'أمثلة من قائمة CDC بصياغة مبسّطة. '), link);
      box.replaceChildren(head, grid, foot);
    }
    header(current, keys);
  }
  function tick(key, value) {
    const now = checks(); if (now[key] === value) delete now[key]; else now[key] = value;
    RafiqData.setItem(storeKey(), JSON.stringify(now)); skills();
    document.querySelector('[data-tick="' + key + '=' + value + '"]')?.focus({ preventScroll: true });
  }

  // The area of a new note (optional).
  const areas = () => [...Object.entries(guide.domains), ['', { en: 'Something else', ar: 'إشي ثاني', icon: 'heart' }]];
  function picker() {
    const box = get('growthAreaPick');
    box.replaceChildren(el('legend', '', say('What is it about? (optional)', 'عن شو؟ (اختياري)')));
    for (const [id, domain] of areas()) {
      const b = el('button', 'gj-chip'); b.type = 'button'; b.dataset.area = id; b.setAttribute('aria-pressed', String(area === id));
      b.innerHTML = K.svg(domain.icon, 16); b.append(document.createTextNode(shortName(id, domain))); b.onclick = () => pick(area === id ? null : id); box.append(b);
    }
  }
  const shortName = (id, domain) => ({ social: say('Feelings', 'المشاعر'), language: say('Talking', 'الحكي'), cognitive: say('Thinking', 'التفكير'), movement: say('Movement', 'الحركة') })[id] || t(domain);
  function pick(id, focus = false) {
    area = id; picker();
    if (focus) { const box = get('growthNote'); box.scrollIntoView({ behavior: 'smooth', block: 'center' }); box.focus({ preventScroll: true }); }
  }
  const areaName = note => guide.domains[note?.area] ? shortName(note.area, guide.domains[note.area]) : '';
  function refresh() { if (state) { skills(); picker(); } }
  function mount(child, context) { state = { child, context }; refresh(); K.onLang(() => { refresh(); state.rerender?.(); }); }
  window.RafiqGrowthView = { mount, areaName, area: () => area || null, reset: () => pick(null), onRerender: fn => { if (state) state.rerender = fn; } };
})();
