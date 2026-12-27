/* Everyday tools: the First-then board, hard moments, happy moments, and a note for the parents themselves. ?tool= opens one. */
(() => {
  'use strict';
  const { el } = window.RafiqServicesKit, S = window.RafiqSpecialists, { say, button } = S, ICONS = window.RafiqSupportJourneyIcons;
  const NAMES = { meal: ['Eating', 'الأكل'], wash: ['Washing hands', 'غسل الإيدين'], dress: ['Getting dressed', 'اللبس'], play: ['Play', 'اللعب'], sleep: ['Sleep', 'النوم'], outside: ['Going out', 'الطلعة'], music: ['Songs', 'الأغاني'] };
  // The board as a picture (also used by the support space page).
  window.RafiqBoard = entry => {
    const wrap = el('div', 'sx-board'), pair = el('div', 'sx-pair');
    for (const id of ['first', 'then']) { const key = entry[id + 'Icon'], box = el('div', 'sx-half'), word = el('strong', '', entry[id] || (key ? say(...NAMES[key]) : '…')); word.dir = 'auto'; box.append(el('small', '', id === 'first' ? say('First', 'أول') : say('Then', 'بعدين'))); if (ICONS[key]) { const i = el('span', 'sx-pic', ICONS[key].symbol); i.setAttribute('aria-hidden', 'true'); box.append(i); } box.append(word); pair.append(box); } wrap.append(pair);
    const day = String(entry.day || '').split('\n').filter(x => x.trim()); if (day.length) { const ol = el('ol', 'sx-day'); for (const x of day) { const li = el('li', '', x); li.dir = 'auto'; ol.append(li); } wrap.append(ol); } return wrap;
  };
  const X = window.RafiqSpace, J = window.RafiqSupportJourney; if (document.body.dataset.space !== 'tools') return;
  const TABS = [['boards', 'First, then', 'أول، بعدين'], ['moments', 'Hard moments', 'لحظات صعبة'], ['wins', 'Happy moments', 'لحظات حلوة'], ['care', 'For you', 'إلكم أنتم']];
  const FIELDS = { moments: [['before', 'What happened before?', 'شو صار قبلها؟'], ['during', 'What happened then?', 'شو صار وقتها؟'], ['helped', 'What helped?', 'شو ساعد؟']], wins: [['text', 'What do you want to remember?', 'شو حابين تتذكروا؟']], care: [['text', 'What would help you this week?', 'شو بيريّحكم هالأسبوع؟']] };
  const INTRO = { boards: ['Two pictures show your child what comes now and what comes next.', 'صورتين بتورجي طفلكم شو هلأ وشو بعده.'], moments: ['One moment, in your words. It helps when you talk to a specialist.', 'موقف واحد بكلماتكم. بيفيدكم لما تحكوا مع المختص.'], wins: ['Small things count too.', 'الأشياء الصغيرة كمان بتنحسب.'], care: ['A private place for your own words.', 'مكان خاص لكلماتكم أنتم.'] };
  let tool = new URLSearchParams(location.search).get('tool'); if (!TABS.some(([k]) => k === tool)) tool = 'boards';
  let draft = {}, all = false;

  async function save(value, line, b) {
    if (!Object.values(value).some(v => String(v).trim())) { line.textContent = say('Write or choose something first.', 'اكتبوا أو اختاروا إشي أول.'); return; }
    if (tool === 'boards' && value.day.split('\n').filter(x => x.trim()).length > 6) { line.textContent = say('Use up to six steps.', 'خلّوها لحد ست خطوات.'); return; }
    b.disabled = true; try { await X.keep(c => J.add(c, tool, value)); draft = {}; X.tell(say('Saved.', 'انحفظت.')); X.paint(); X.root.querySelector('.ap-said')?.focus(); } catch (error) { b.disabled = false; line.textContent = X.friendly(error); }
  }
  function boardForm() {
    const form = el('form', 'cr-card sx-form'), pair = el('div', 'sx-make'), line = X.line(), value = Object.assign({ firstIcon: '', first: '', thenIcon: '', then: '', day: '' }, draft); draft = value;
    for (const id of ['first', 'then']) {
      const box = el('div', 'sx-half is-form'), picks = el('div', 'sx-icons'), title = id === 'first' ? say('First', 'أول') : say('Then', 'بعدين'), input = X.text(value[id], 60); picks.setAttribute('role', 'group'); picks.setAttribute('aria-label', say('Picture', 'الصورة')); input.placeholder = say('Or write a word', 'أو اكتبوا كلمة'); input.setAttribute('aria-label', title); input.dir = 'auto'; input.oninput = () => { value[id] = input.value; };
      for (const [key, i] of Object.entries(ICONS)) { const b = button('sx-icon', i.symbol, () => { value[id + 'Icon'] = value[id + 'Icon'] === key ? '' : key; [...picks.children].forEach(x => x.setAttribute('aria-pressed', String(x === b && !!value[id + 'Icon']))); }); b.title = say(...NAMES[key]); b.setAttribute('aria-label', b.title); b.setAttribute('aria-pressed', String(value[id + 'Icon'] === key)); picks.append(b); }
      box.append(el('small', '', title), picks, input); pair.append(box);
    }
    const more = el('details', 'sx-more'), day = X.area(value.day, 4, 600); more.open = !!value.day; day.oninput = () => { value.day = day.value; }; more.append(el('summary', '', say('Add the whole day', 'ضيفوا اليوم كامل')), X.field(say('One step on each line, up to six', 'خطوة بكل سطر، لحد ست خطوات'), day));
    const go = el('button', 'screen-flow-primary', say('Save the board', 'احفظوا اللوحة')); go.type = 'submit'; form.onsubmit = e => { e.preventDefault(); save({ ...value }, line, go); }; const foot = el('div', 'st-foot'); foot.append(go, line);
    form.append(el('h2', '', say('Make a board', 'اعملوا لوحة')), el('p', '', say(...INTRO.boards)), pair, more, foot); return form;
  }
  function noteForm() {
    const form = el('form', 'cr-card sx-form'), line = X.line(), inputs = {}; form.append(el('h2', '', say(...TABS.find(([k]) => k === tool).slice(1))), el('p', '', say(...INTRO[tool])));
    for (const [id, en, ar] of FIELDS[tool]) { inputs[id] = X.area(draft[id] || '', FIELDS[tool].length > 1 ? 2 : 5); inputs[id].oninput = () => { draft[id] = inputs[id].value; }; form.append(X.field(say(en, ar), inputs[id])); }
    const go = el('button', 'screen-flow-primary', say('Save', 'احفظوا')); go.type = 'submit'; form.onsubmit = e => { e.preventDefault(); save(Object.fromEntries(Object.entries(inputs).map(([k, v]) => [k, v.value])), line, go); }; const foot = el('div', 'st-foot'); foot.append(go, line); form.append(foot); return form;
  }
  function remove(entry) {
    let busy = false; const line = X.line(), acts = el('div', 'ap-actions'), yes = button('screen-flow-primary', say('Delete', 'احذفوا'), async () => { busy = yes.disabled = true; try { await X.keep(c => J.save(c, { [tool]: J.state(c)[tool].filter(x => x.id !== entry.id) })); busy = false; X.tell(say('Deleted.', 'انحذفت.')); d.close(); X.paint(); } catch (error) { busy = yes.disabled = false; line.textContent = X.friendly(error); } });
    acts.append(yes, button('screen-flow-secondary', say('Keep it', 'خلّوها'), () => d.close())); const d = S.dialog(say('Delete this?', 'نحذف هاي؟'), [el('p', '', say('It cannot be brought back.', 'ما بتقدروا ترجّعوها.')), acts, line], () => busy);
  }
  function saved(child) {
    const box = el('section', 'cr-card sx-saved'), list = [...J.state(child)[tool]].reverse(); box.append(el('h2', '', say('Saved', 'المحفوظ')));
    if (!list.length) { box.append(el('p', '', say('What you save shows here. Only your family sees it.', 'اللي بتحفظوه بيظهر هون. بس عيلتكم بتشوفه.'))); return box; }
    for (const entry of list.slice(0, all ? undefined : 3)) {
      const row = el('article', 'sx-entry'), foot = el('div', 'sx-entryfoot'), show = tool === 'boards' ? window.RafiqBoard(entry) : el('div', 'sx-words');
      if (tool !== 'boards') for (const [id, en, ar] of FIELDS[tool]) if (entry[id]) { const p = el('p', 'sx-text', entry[id]); p.dir = 'auto'; if (FIELDS[tool].length > 1) show.append(el('small', '', say(en, ar))); show.append(p); }
      foot.append(el('small', '', new Date(entry.createdAt).toLocaleDateString(S.locale(), { day: 'numeric', month: 'long' }) + (entry.updatedByName ? say(', ', '، ') + entry.updatedByName : '')), button('sp-link', say('Print', 'اطبعوا'), () => X.print(show, tool === 'boards' ? 'is-board' : '')), button('sp-link ap-cancel', say('Delete', 'احذفوا'), () => remove(entry))); row.append(show, foot); box.append(row);
    }
    if (list.length > 3) box.append(button('sp-link', all ? say('Show less', 'اعرضوا أقل') : say('Show all ' + list.length, 'اعرضوا الكل (' + list.length + ')'), () => { all = !all; X.paint(); })); return box;
  }
  X.start('spaceTools', ['Everyday tools', 'أدوات اليوم'], child => {
    const top = el('div', 'sx-two'); top.append(tool === 'boards' ? boardForm() : noteForm(), saved(child));
    return [X.head(say('Everyday tools', 'أدوات اليوم')), X.tabs(TABS.map(([k, en, ar]) => [k, say(en, ar)]), tool, key => { tool = key; draft = {}; all = false; history.replaceState(null, '', X.at('SupportTools?tool=' + key)); X.paint(); }, say('Tools', 'الأدوات')), top];
  });
})();
