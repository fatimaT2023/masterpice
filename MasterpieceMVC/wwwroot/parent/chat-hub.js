/* "Ask Rafiq": the full conversation about one child. Questions go to /parent/data/ai-ask (the server checks the family's
   daily allowance and asks the AI model); urgent replies and the built-in answers are kept with /parent/data/ai-chat.
   ?q=<text> writes the question for the family when they come from another page. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const K = window.RafiqServicesKit, S = window.RafiqSpecialists, F = window.RafiqFamily, M = window.RafiqMembership, D = window.RafiqParentAIDemo, { el, svg } = K, { say, link, button } = S;
  const root = document.getElementById('chatHub'), kids = window.RafiqSetup.readChildren(), child = kids.find(c => c.id === F.selected()) || kids[0]; if (!child) { location.replace('Onboarding'); return; }
  root.dataset.noTranslate = ''; const key = F.privateChatKey(child.id), nm = '\u2068' + child.name + '\u2069', text2 = v => v[S.ar() ? 'ar' : 'en']; let history = [], broken = false, waiting = false, draft = '';
  try { const saved = JSON.parse(RafiqData.getItem(key) || '[]'); if (!Array.isArray(saved) || saved.some(m => !m || !['user', 'ai'].includes(m.sender) || typeof m.text !== 'string')) throw Error('chat'); history = saved; } catch { broken = true; }
  try { draft = (new URLSearchParams(location.search).get('q') || sessionStorage.getItem('rafiqAIPrefill') || '').slice(0, 500); sessionStorage.removeItem('rafiqAIPrefill'); } catch { /* Nothing to write for them. */ }
  const store = () => RafiqData.setItem(key, JSON.stringify(history));
  const post = (path, fields) => fetch('/parent/data/' + path, { method: 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({ __RequestVerificationToken: window.RafiqServerData.token, childId: child.id, ...fields }) });
  const keep = m => post('ai-chat', { json: JSON.stringify({ id: m.id, sender: m.sender, text: m.text }) }).catch(() => {});

  const URGENT = /not breathing|can.?t breathe|cannot breathe|(?:struggl\w+|trouble|difficulty|hard)(?: to| with| for (?:him|her) to)? breath|unconscious|won.?t wake up|not waking up|severe bleeding|seizure|choking|poison|overdose|collapsed|(ما|مش|مو) (عم )?(ب|ي)?(يتنفس|تتنفس|بتنفس|بتتنفس)|بيختنق|بتختنق|عم يختنق|عم تختنق|اختنق|فاقد الوعي|فاقدة الوعي|مغمى علي|نزيف قوي|تشنج|تسمم|ما (عم )?(ب|ي|ت)صحى/i;
  function urgent() {
    const acts = el('div', 'ap-actions'), call = link('screen-flow-primary', say('Call 911', 'اتصلوا بـ911'), 'tel:911'); acts.append(call, button('screen-flow-secondary', say('I understand', 'فهمت'), () => d.close()));
    const d = S.dialog(say('This may need urgent care', 'هاد ممكن يحتاج إسعاف'), [el('p', '', say('If your child is in danger, cannot breathe well or does not wake up, call 911 or go to the nearest emergency room now. Do not wait for an answer here.', 'إذا طفلكم بخطر، أو مش عم يتنفس منيح، أو ما بيصحى، اتصلوا بـ911 أو روحوا على أقرب طوارئ هلأ. لا تستنوا جواب هون.')), acts]);
  }
  function limit() {
    const plus = M.state().active, acts = el('div', 'ap-actions'); if (!plus) acts.append(link('screen-flow-primary', say('See Plus', 'شوفوا Plus'), 'Subscription')); acts.append(button('screen-flow-secondary', say('Close', 'سكّروا'), () => d.close()));
    const d = S.dialog(say('Today’s questions are finished', 'خلصت أسئلة اليوم'), [el('p', '', plus ? say('They come back tomorrow.', 'بترجع بكرا.') : say('They come back tomorrow. With Plus you have up to 30 a day.', 'بترجع بكرا. ومع Plus إلكم لحد 30 سؤال باليوم.')), acts]);
  }

  const months = () => { const c = window.RafiqSetup.childContext(child); return (c.development || c.chronological)?.totalMonths ?? 36; };
  function ideas() {
    const m = months(), list = m < 6 ? [['How can we play with a small baby?', 'كيف نلعب مع بيبي صغير؟'], ['How much sleep is usual at this age?', 'قديش النوم العادي بهالعمر؟'], ['What should we ask at the next visit?', 'شو نسأل بالزيارة الجاية؟']] : m < 24 ? [['How can we help with first words?', 'كيف نساعد بأول الكلمات؟'], ['What play suits this age?', 'شو اللعب المناسب لهالعمر؟'], ['How do we make bedtime calm?', 'كيف نخلّي وقت النوم هادي؟']] : [['How do we handle a tantrum?', 'كيف نتصرف مع نوبة الغضب؟'], ['How can we help with talking?', 'كيف نساعد بالحكي؟'], ['How do we make bedtime calm?', 'كيف نخلّي وقت النوم هادي؟']];
    return [...list.slice(0, 2), ['I want an appointment with a specialist', 'بدي موعد مع مختص'], ['Save a note', 'سجّل ملاحظة']].map(x => say(...x));
  }
  const log = el('div', 'ch-log'), left = el('p', 'ch-left'), status = el('p', 'ac-line'), form = el('form', 'ch-form'), input = el('textarea'), send = el('button', 'ch-send'), prompts = el('div', 'sx-chips ch-ideas');
  log.setAttribute('role', 'log'); log.setAttribute('aria-live', 'polite'); log.tabIndex = 0; status.setAttribute('role', 'status'); input.rows = 1; input.maxLength = 500; input.dir = 'auto'; input.id = 'messageInput'; input.value = draft; send.type = 'submit'; send.innerHTML = '<svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 19V5M5 12l7-7 7 7"/></svg>';
  const count = () => { left.textContent = say(M.remaining() + ' of ' + M.state().aiLimit + ' questions left today', 'باقي ' + M.remaining() + ' من ' + M.state().aiLimit + ' أسئلة اليوم'); };
  const grow = () => { input.style.height = 'auto'; input.style.height = Math.min(input.scrollHeight + 2, 130) + 'px'; };

  function saveToRecord(m, b) {
    let busy = false; const line = el('p', 'ap-line'), acts = el('div', 'ap-actions'), yes = button('screen-flow-primary', say('Save it', 'احفظوه'), async () => {
      busy = yes.disabled = true; try { document.getElementById('rafiqSaveError')?.remove(); F.shareAI(child.id, m.demoText ? { ...m, text: text2(m.demoText) } : m); if (await RafiqData.saved() === false || document.getElementById('rafiqSaveError')) throw Error('save'); busy = false; d.close(); b.replaceWith(el('span', 'ch-saved', say('Saved in the growth journal', 'انحفظ بسجل النمو'))); }
      catch { document.getElementById('rafiqSaveError')?.remove(); busy = yes.disabled = false; line.textContent = say('This was not saved. Try again.', 'ما انحفظ. جرّبوا مرة ثانية.'); }
    }); line.setAttribute('role', 'status'); acts.append(yes, button('screen-flow-secondary', say('Go back', 'ارجعوا'), () => d.close()));
    const d = S.dialog(say('Save this answer?', 'نحفظ هالجواب؟'), [el('p', '', say('It goes to ' + nm + '’s growth journal. Family members who follow ' + nm + ' can read it.', 'بينحفظ بسجل نمو ' + nm + '. وأفراد العيلة اللي بيتابعوا ' + nm + ' بيقدروا يقرأوه.')), acts, line], () => busy);
  }
  const savedBefore = m => { try { return F.array('rafiqAgeObservations_' + child.id).some(n => n.sourceMessageId === m.id && !n._deletedAt); } catch { return false; } };
  function bubble(m) {
    const row = el('div', 'ch-row is-' + (m.sender === 'ai' ? 'bot' : 'me')), box = el('div', 'ch-bubble', m.demoText ? text2(m.demoText) : m.text); box.dir = 'auto'; row.dataset.id = m.id || ''; row.append(box);
    if (m.sender === 'ai' && m.id && m.source !== 'action') { const foot = el('div', 'ch-foot'), service = D.services[m.demoServiceKey]; if (service) foot.append(link('sp-link', text2(service.label), service.href)); foot.append(savedBefore(m) ? el('span', 'ch-saved', say('Saved in the growth journal', 'انحفظ بسجل النمو')) : button('sp-link', say('Save the answer', 'احفظوا الجواب'), e => saveToRecord(m, e.currentTarget))); row.append(foot); }
    return row;
  }
  function show() {
    const list = history.filter(m => !(m.demoServiceKey === 'explore' && m.demoText?.en === D.greeting.en)); const hello = bubble({ sender: 'ai', text: say('Hello! Ask me about ' + nm + '’s growth, play, sleep or day. I do not diagnose. If something needs a closer look, I tell you who to see.', 'أهلاً! اسألوني عن نمو ' + nm + ' ولعبه ونومه ويومه. أنا ما بشخّص، وإذا الإشي بيحتاج نظرة أقرب بقلكم لمين تروحوا.').replace(' ولعبه ونومه ويومه', child.gender === 'female' ? ' ولعبها ونومها ويومها' : ' ولعبه ونومه ويومه') });
    log.replaceChildren(hello, ...list.map(bubble)); prompts.hidden = list.some(m => m.sender === 'user'); prompts.replaceChildren(...ideas().map(q => X(q))); requestAnimationFrame(() => { log.scrollTop = log.scrollHeight; });
  }
  const X = q => button('sx-chip', q, () => ask(q));
  function add(sender, text, extra = {}) { const m = { id: extra.id || crypto.randomUUID(), sender, text, time: new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) }; if (extra.plain) m.source = 'action'; if (extra.demoText) Object.assign(m, { demoText: extra.demoText, demoServiceKey: extra.key }); history.push(m); try { store(); } catch { /* The server keeps the conversation. */ } log.append(bubble(m)); prompts.hidden = true; log.scrollTop = log.scrollHeight; return m; }

  async function ask(question) {
    const text = question.trim(); if (!text || waiting) return; status.textContent = ''; if (broken) { status.textContent = say('The old conversation could not be read. Clear it to start again.', 'ما قدرنا نقرأ المحادثة القديمة. امسحوها عشان تبلّشوا من جديد.'); return; }
    if (URGENT.test(text)) { const mine = add('user', text), reply = add('ai', say('This may need urgent care. Call 911 or go to the nearest emergency room now.', 'هاد ممكن يحتاج إسعاف. اتصلوا بـ911 أو روحوا على أقرب طوارئ هلأ.')); input.value = ''; grow(); await keep(mine); keep(reply); urgent(); return; }
    const counted = M.consumeAI(); count();   // the server decides: something to do is free even when today's questions are finished
    const mine = add('user', text); input.value = ''; grow();
    waiting = send.disabled = true; const dots = el('div', 'ch-row is-bot'), typing = el('div', 'ch-bubble ch-dots'); typing.append(el('i'), el('i'), el('i')); typing.setAttribute('aria-label', say('Rafiq is writing', 'رفيق عم يكتب')); dots.append(typing); log.append(dots); log.scrollTop = log.scrollHeight; const replyId = crypto.randomUUID();
    try {
      const r = await post('ai-ask', { id: mine.id, replyId, question: text }); if (r.redirected) throw Object.assign(Error('signin'), { status: 401 }); if (!r.ok) throw Object.assign(Error('failed'), { status: r.status }); const a = await r.json(); dots.remove();
      if (a.answer) { if (['record', 'safety', 'action'].includes(a.source) && counted) { M.refundAI(); count(); } add('ai', a.answer, { id: replyId, plain: a.source === 'action' }); if (a.source === 'action') { const said = log.lastElementChild; log.append(window.RafiqActs.show(a, done => { history.push({ id: crypto.randomUUID(), sender: 'ai', text: done, source: 'action' }); try { store(); } catch { /* The server keeps the conversation. */ } })); log.scrollTop = said.offsetTop - log.offsetTop - 8; } if (a.emergency) urgent(); }
      else { const built = D.build(text); keep(add('ai', built.text[S.ar() ? 'ar' : 'en'], { id: replyId, demoText: built.text, key: built.key })); }
    } catch (error) {
      dots.remove(); history = history.filter(m => m.id !== mine.id); try { store(); } catch { /* Nothing was kept. */ } log.querySelector('[data-id="' + CSS.escape(mine.id) + '"]')?.remove(); input.value = text; grow();
      if (error.status === 429) limit(); else { if (counted) M.refundAI(); count(); status.textContent = error.status === 401 ? say('Please log in again, then ask.', 'سجّلوا الدخول مرة ثانية، وبعدها اسألوا.') : say('The question was not sent. Check your connection and try again.', 'ما انبعت السؤال. تأكدوا من الإنترنت وجرّبوا مرة ثانية.'); }
    } finally { waiting = send.disabled = false; input.focus(); }
  }
  form.onsubmit = e => { e.preventDefault(); ask(input.value); }; input.oninput = grow; input.onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) { e.preventDefault(); form.requestSubmit(); } };

  function clear() {
    let busy = false; const line = el('p', 'ap-line'), acts = el('div', 'ap-actions'), yes = button('screen-flow-primary', say('Clear it', 'امسحوها'), async () => { busy = yes.disabled = true; try { const r = await post('ai-chat-clear', {}); if (!r.ok || r.redirected) throw Error('clear'); RafiqData.removeItem(key); history = []; broken = busy = false; status.textContent = ''; d.close(); draw(); input.focus(); } catch { busy = yes.disabled = false; line.textContent = say('It was not cleared. Try again.', 'ما انمسحت. جرّبوا مرة ثانية.'); } });
    acts.append(yes, button('screen-flow-secondary', say('Keep it', 'خلّوها'), () => d.close())); const d = S.dialog(say('Clear the conversation?', 'نمسح المحادثة؟'), [el('p', '', say('Your messages with Rafiq about ' + nm + ' are deleted. Saved answers stay.', 'بتنمسح رسائلكم مع رفيق عن ' + nm + '. والأجوبة المحفوظة بتضل.')), acts, line], () => busy);
  }
  function draw() {
    document.title = say('Ask Rafiq | RAFIQ', 'اسألوا رفيق | رفيق'); const grid = el('div', 'ch-grid'), chat = el('section', 'cr-card ch-chat'), top = el('header', 'ch-top'), who = el('div'), badge = el('span', 'ac-icon ch-badge'), side = el('aside', 'cr-card ch-side'); badge.innerHTML = svg('talk', 24);
    who.append(el('h1', '', say('Ask Rafiq', 'اسألوا رفيق')), el('p', '', say('About ' + nm, 'عن ' + nm))); count(); top.append(badge, who, left); input.placeholder = say('Write your question', 'اكتبوا سؤالكم'); input.setAttribute('aria-label', input.placeholder); send.setAttribute('aria-label', say('Send', 'ابعتوا')); prompts.setAttribute('aria-label', say('Ideas', 'أفكار')); const bar = el('div', 'ch-bar'); bar.append(input, send); form.replaceChildren(bar);
    chat.append(top, log, prompts, status, form, el('p', 'ch-note', say('Rafiq can be wrong. It is help, not a diagnosis.', 'رفيق ممكن يغلط. هاي مساعدة، مش تشخيص.')));
    side.append(el('h2', '', say('Go straight to', 'روحوا مباشرة'))); for (const [icon, en, ar, href] of [['blocks', 'Today’s activity', 'نشاط اليوم', 'DailyActivity'], ['ruler', 'Growth journal', 'سجل النمو', 'Milestones'], ['syringe', 'Health and vaccines', 'الصحة والمطاعيم', 'Health'], ['info', 'I have a concern', 'عندي قلق', 'Screening'], ['steth', 'Find a specialist', 'لاقوا مختص', 'Specialists']]) { const a = link('gd-tile ch-go', '', href), i = el('span', 'ac-icon'); i.innerHTML = svg(icon, 20); a.append(i, el('span', '', say(en, ar))); side.append(a); }
    const about = el('details', 'sx-more'); about.append(el('summary', '', say('Who sees this chat?', 'مين بيشوف المحادثة؟')), el('p', '', say('Only you. To write an answer, your question and ' + nm + '’s first name and age may go to an outside AI service. An answer reaches the family only if you save it.', 'بس أنتم. وعشان ينكتب الجواب، سؤالكم واسم ' + nm + ' الأول وعمره ممكن يروحوا لخدمة ذكاء خارجية. والجواب بيوصل للعيلة بس إذا حفظتوه.').replace('وعمره', child.gender === 'female' ? 'وعمرها' : 'وعمره'))); side.append(about, button('sp-link', say('Clear the conversation', 'امسحوا المحادثة'), clear));
    grid.append(chat, side); root.replaceChildren(grid); show(); if (broken) status.textContent = say('The old conversation could not be read. Clear it to start again.', 'ما قدرنا نقرأ المحادثة القديمة. امسحوها عشان تبلّشوا من جديد.');
  }
  try { draw(); K.onLang(draw); if (draft) { grow(); input.focus(); } } catch (error) { console.error(error); root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
