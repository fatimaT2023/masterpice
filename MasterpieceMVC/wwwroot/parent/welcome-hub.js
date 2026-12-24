/* The welcome page: opened after a child's profile is saved, and again from "How to use Rafiq".
   One screen: the child, a first activity for their age, and where to go next. ?child= chooses the child.
   Leaving by any of its links also marks the setup as finished (support-guide.js). */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const K = window.RafiqServicesKit, S = window.RafiqSpecialists, G = window.RafiqSupportGuide, F = window.RafiqFamily, { el, svg } = K, { say, link, button } = S;
  const root = document.getElementById('welcomeHub'), children = window.RafiqSetup.readChildren(), wanted = new URLSearchParams(location.search).get('child') || F.selected();
  const child = children.find(c => c.id === wanted) || children[0]; if (!child) { location.replace('Onboarding'); return; }
  let said = '', bad = false, busy = false;
  const bdi = () => { const b = el('bdi', '', child.name); return b; }, icon = (name, size = 22) => { const i = el('span', 'ac-icon'); i.innerHTML = svg(name, size); return i; };
  const focus = () => G.build(window.RafiqSetup.readChildren().find(c => c.id === child.id) || child).focusSkills;

  async function leave(goal, href) {
    if (busy) return; busy = true;
    try { const next = G.finish(child.id, goal, focus()); document.getElementById('rafiqSaveError')?.remove(); if (await RafiqData.saved() === false || document.getElementById('rafiqSaveError')) throw Error('save'); location.assign(href || next); }
    catch { document.getElementById('rafiqSaveError')?.remove(); busy = false; said = say('This was not saved. Check your connection and try again.', 'ما انحفظ. تأكدوا من الإنترنت وجرّبوا مرة ثانية.'); bad = true; draw(); }
  }
  const go = (a, goal = 'explore') => { a.addEventListener('click', e => { if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return; e.preventDefault(); leave(goal, a.getAttribute('href')); }); return a; };

  function chooseFocus() {
    const now = focus(), list = el('div', 'wl-areas'), save = button('screen-flow-primary', say('Save', 'احفظوا'), async () => {
      save.disabled = true; const key = 'rafiqActivityProfile_' + child.id, old = RafiqData.getItem(key), picked = [...list.querySelectorAll('input:checked')].map(i => i.value);
      try { document.getElementById('rafiqSaveError')?.remove(); G.saveFocus(child, picked); if (await RafiqData.saved() === false || document.getElementById('rafiqSaveError')) throw Error('save'); said = say('Saved. Your activities will follow this.', 'انحفظ. والأنشطة رح تمشي على هالاختيار.'); bad = false; }
      catch { document.getElementById('rafiqSaveError')?.remove(); if (old === null) RafiqData.removeItem(key); else RafiqData.setItem(key, old); said = say('This was not saved. Try again.', 'ما انحفظ. جرّبوا مرة ثانية.'); bad = true; }
      d.close(); draw();
    });
    for (const [key, area] of Object.entries(G.areas)) { const l = el('label', 'wl-area'), i = el('input'); i.type = 'checkbox'; i.value = key; i.checked = now.includes(key); l.append(i, el('span', '', K.dict(area.title))); list.append(l); }
    const actions = el('div', 'ap-actions'); actions.append(save, button('screen-flow-secondary', say('Go back', 'ارجعوا'), () => d.close()));
    const d = S.dialog(say('What would you like to work on?', 'على شو حابين تركزوا؟'), [el('p', '', say('Choose as many as you like. You can change this any time.', 'اختاروا قد ما بدكم، وبتقدروا تغيّروا بأي وقت.')), list, actions]);
  }

  function hello() {
    const box = el('section', 'cr-card wl-hello'), text = el('div'), h = el('h1'), age = window.RafiqSetup.childContext(child).chronological, girl = child.gender === 'female';
    if (['male', 'female'].includes(child.gender)) { const img = el('img', 'wl-baby'); img.alt = ''; img.src = girl ? 'assets/onboarding/baby-girl.png' : '../home/assets/hero/sit-front-cutout.png'; box.append(img); }
    h.append(say('Welcome to Rafiq', 'أهلاً فيكم برفيق')); const line = el('p'); line.append(...(S.ar() ? ['صفحة ', bdi(), ' جاهزة.'] : [bdi(), '’s page is ready.'])); text.append(h, line);
    if (age && window.RafiqChildAge) text.append(el('span', 'ap-pill is-calm', window.RafiqChildAge(age, S.ar()))); box.append(text); return box;
  }
  function first() {
    const pick = G.preview(child), item = pick.item && !pick.noLongerSuggested ? pick.item : null, box = el('section', 'cr-card wl-first'), actions = el('div', 'st-foot');
    box.append(el('small', 'wl-tag', item ? say('Your first activity', 'أول نشاط إلكم') : say('A good way to start', 'بداية حلوة')), el('h2', '', item ? K.dict(item.title) : say('Write a first note', 'اكتبوا أول ملاحظة')));
    box.append(el('p', '', item ? K.dict(item.steps?.[0] || item.insight || '') : say('Something small you noticed today is enough.', 'إشي بسيط لاحظتوه اليوم بيكفي.')));
    actions.append(button('screen-flow-primary', item ? say('Start playing', 'ابدوا اللعب') : say('Write a note', 'اكتبوا ملاحظة'), () => leave(item ? 'activities' : 'development')), button('sp-link', say('Choose what to work on', 'اختاروا على شو تركزوا'), chooseFocus)); box.append(actions); return box;
  }
  function draw() {
    document.title = say('Welcome to Rafiq | RAFIQ', 'أهلاً فيكم برفيق | رفيق'); F.select(child.id);
    const top = el('div', 'wl-top'), more = el('section', 'cr-card'), tiles = el('div', 'wl-tiles'), pictures = { growth: 'ruler', health: 'syringe', memories: 'star', ask: 'talk', specialist: 'steth' }; top.append(hello(), first());
    for (const s of window.RafiqServices.services.filter(x => pictures[x.id])) { const a = go(link('gd-tile', '', s.href)); a.append(icon(pictures[s.id]), el('span', '', K.dict(s.title))); tiles.append(a); }
    const guide = go(link('gd-tile', '', 'Guide')); guide.append(icon('info'), el('span', '', say('How to use Rafiq', 'كيف تستخدموا رفيق'))); tiles.append(guide);
    more.append(el('h2', 'ac-title', say('What else is here', 'شو كمان في هون')), tiles);
    const foot = el('div', 'wl-foot'), ways = el('div', 'wl-ways'); ways.append(go(link('sp-link', say('Something worries me', 'في إشي مقلقني'), 'Screening'), 'concern'), link('sp-link', say('Add support tools', 'ضيفوا أدوات دعم'), 'SupportDiscovery?child=' + encodeURIComponent(child.id) + '&return=home'));
    foot.append(go(link('screen-flow-secondary', say('Go to the home page', 'روحوا للرئيسية'), 'ParentDashboard')), ways); const parts = [top, more, foot];
    if (said) { const p = el('p', bad ? 'bk-error' : 'ap-said', said); p.setAttribute('role', 'status'); parts.unshift(p); }
    root.replaceChildren(...parts);
  }
  root.dataset.noTranslate = '';
  try {
    draw(); K.onLang(() => { said = ''; draw(); });
    const me = RafiqData.identity('rafiqParentUserId') || 'local'; try { sessionStorage.removeItem('rafiqFirstWelcomeChildId_' + me); RafiqData.setItem('rafiqWelcomeSeen_' + me + '_' + child.id, 'true'); } catch { /* Only stops this page from opening by itself again. */ }
  } catch { root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
