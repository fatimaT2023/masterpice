/* Screening ("I have a concern"): the parent tells Rafiq in their own words, Rafiq asks a few short questions,
   then suggests a small plan for the week whose buttons do the step (add to our days, write a note, open an activity, book).
   After a week it asks how things are and adapts. The AI (ConcernCoachService) writes the words and picks from those steps;
   assess() decides how soon to see a specialist with fixed rules, and tips/builtIn() replace the AI when it does not answer.
   concern-plan.js keeps the plan and shows it on the home page. Never a score or a diagnosis. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const model = window.RafiqConcerns, setup = window.RafiqSetup, K = window.RafiqServicesKit, { el, svg } = K, root = document.getElementById('concernHub'), params = new URLSearchParams(location.search);
  const ar = () => K.lang() === 'ar', say = (en, arabic) => ar() ? arabic : en, pick = pair => pair ? say(...pair) : '';
  const button = (cls, label, click) => { const b = el('button', cls, label); b.type = 'button'; b.onclick = click; return b; };
  const link = (cls, label, href) => { const a = el('a', cls, label); a.href = href; return a; };
  // Each area uses one of the model's question sets (topic). The ids are the ones on the Support page.
  const who = { speech: ['a speech and language specialist', 'مختص نطق ولغة'], development: ['a child development specialist', 'مختص نمو أطفال'], psychology: ['a child psychologist', 'مختص نفسي للأطفال'], occupational: ['an occupational therapist', 'مختص علاج وظيفي'], pediatrician: ['a paediatrician', 'طبيب أطفال'] };
  const areas = {
    development: { icon: 'child', name: ['Growth and development', 'النمو والتطوّر'], line: ['Sitting, walking, new skills', 'القعدة، المشي، مهارات جديدة'], topic: 'social', skills: '', hint: ['Think of a skill you expected by now: moving, playing or understanding.', 'فكّروا بمهارة كنتوا متوقعينها هلّق: حركة، لعب أو فهم.'] },
    speech: { icon: 'talk', name: ['Speech and language', 'النطق واللغة'], line: ['Words, sounds, understanding', 'الكلمات، الأصوات، الفهم'], topic: 'communication', skills: 'language', hint: ['Think of the last time your child wanted to tell you something.', 'فكّروا بآخر مرة حاول طفلكم يحكيلكم إشي.'] },
    behaviour: { icon: 'wave', name: ['Behaviour and attention', 'السلوك والانتباه'], line: ['Tantrums, focus, waiting', 'نوبات الغضب، التركيز، الانتظار'], topic: 'emotions', skills: 'social', hint: ['Think of one hard moment this week: what happened before it, and how it ended.', 'فكّروا بلحظة صعبة هالأسبوع: شو صار قبلها، وكيف خلصت.'] },
    emotional: { icon: 'smile', name: ['Feelings', 'المشاعر'], line: ['Worries, fears, separation', 'القلق، الخوف، الانفصال'], topic: 'emotions', skills: 'social', hint: ['Think of a moment when your child was very worried, scared or sad.', 'فكّروا بلحظة كان فيها طفلكم قلقان أو خايف أو زعلان كثير.'] },
    learning: { icon: 'puzzle', name: ['Learning', 'التعلّم'], line: ['Stories, colours, counting', 'القصص، الألوان، العدّ'], topic: 'social', skills: 'cognitive', hint: ['Think of a learning moment: a puzzle, a story, colours or counting.', 'فكّروا بلحظة تعلّم: بازل، قصة، ألوان أو عدّ.'] },
    sensory: { icon: 'ear', name: ['Senses', 'الحواس'], line: ['Noise, touch, textures', 'الأصوات، اللمس، الملمس'], topic: 'movement', skills: 'movement', hint: ['Think of a strong reaction to noise, light, clothes, food textures or touch.', 'فكّروا بردة فعل قوية على صوت أو ضو أو أواعي أو ملمس أكل أو لمس.'] },
    feeding: { icon: 'spoon', name: ['Eating', 'الأكل'], line: ['Few foods, chewing, allergies', 'أنواع قليلة، المضغ، الحساسية'], topic: 'unsure', skills: null, hint: ['Think of a recent meal: what you offered and what happened.', 'فكّروا بوجبة قريبة: شو قدّمتوا وشو صار.'] },
    sleep: { icon: 'moon', name: ['Sleep', 'النوم'], line: ['Bedtime, waking at night', 'وقت النوم، الصحيان بالليل'], topic: 'emotions', skills: null, hint: ['Think of a recent night: what happened, and for how long.', 'فكّروا بليلة قريبة: شو صار، وقديش طوّل.'] },
    medical: { icon: 'steth', name: ['Physical health', 'الصحة الجسدية'], line: ['Hearing, seeing, a condition', 'السمع، النظر، حالة صحية'], topic: 'unsure', skills: null, hint: ['Think of what you noticed: hearing, looking at things, or a change in health.', 'فكّروا باللي لاحظتوه: السمع، النظر، أو تغيير بالصحة.'] },
    genetic: { icon: 'dna', name: ['Genetic conditions', 'المتلازمات الوراثية'], line: ['Down syndrome and others', 'متلازمة داون وغيرها'], topic: 'social', skills: '', hint: ['Think of an everyday moment you want to ask a specialist about.', 'فكّروا بموقف يومي بدكم تسألوا المختص عنه.'] },
    everyday: { icon: 'home', name: ['Everyday life', 'الحياة اليومية'], line: ['Friends, nursery, toilet', 'الأصحاب، الحضانة، الحمّام'], topic: 'social', skills: 'social', hint: ['Think of a recent moment at home, at nursery or with friends.', 'فكّروا بموقف قريب بالبيت أو بالحضانة أو مع الأصحاب.'] },
    other: { icon: 'info', name: ['Something else', 'إشي ثاني'], line: ['Or you are not sure', 'أو مش متأكدين'], topic: 'unsure', skills: '', hint: ['Describe one moment that made you stop and wonder.', 'احكوا عن لحظة خلّتكم توقفوا وتفكروا.'] }
  };
  const fromTopic = { communication: 'speech', movement: 'development', social: 'development', emotions: 'emotional', unsure: 'other' };
  // Answers are saved with the model's English wording and shown in the page's language.
  const wording = {
    example: ['What did you notice?', 'شو لاحظتوا؟'], onset: ['When did it start?', 'من متى بلّش؟'], context: ['Where do you notice it?', 'وين بتلاحظوه؟'], change: ['Has your child stopped doing something they used to do?', 'في إشي كان طفلكم يعمله وبطّل؟'],
    'Recently': ['Recently', 'من فترة قريبة'], 'Several weeks ago': ['A few weeks ago', 'من كم أسبوع'], 'Several months ago': ['A few months ago', 'من كم شهر'], 'It has been a long-standing concern': ['A long time ago', 'من زمان'], 'I’m not sure': ['We are not sure', 'مش متأكدين'],
    'In one particular situation': ['In one situation', 'بموقف واحد'], 'In several everyday situations': ['In several situations', 'بأكثر من موقف'], 'Someone else mentioned it to me': ['Someone else noticed it', 'حدا ثاني لاحظه'], 'I’m not sure yet': ['We are not sure yet', 'لسا مش متأكدين'], 'Yes': ['Yes', 'آه'], 'No': ['No', 'لا']
  };
  const words = value => wording[value] ? pick(wording[value]) : value;
  // One small thing to try and one thing to watch per area: used when no AI model answers.
  const tips = {
    development: [['Practise one skill, five minutes', 'تمرّنوا على مهارة وحدة، خمس دقايق'], ['Choose one skill and turn it into a short game on the floor, once a day.', 'اختاروا مهارة وحدة، وخلّوها لعبة قصيرة على الأرض، مرة باليوم.'], ['Write which skill you tried and how much help was needed.', 'اكتبوا أي مهارة جرّبتوا، وقديش احتاج طفلكم مساعدة.']],
    speech: [['Name things and wait', 'سمّوا الأشياء واستنّوا'], ['When your child wants something, say its name, then wait five seconds before giving it.', 'لما طفلكم بده إشي، قولوا اسمه، واستنّوا خمس ثواني قبل ما تعطوه.'], ['Write any new word, sound or gesture, and when it came.', 'اكتبوا أي كلمة أو صوت أو إشارة جديدة، ومتى طلعت.']],
    behaviour: [['Warn before every change', 'نبّهوا قبل أي تغيير'], ['Two minutes before you stop a game or leave, say calmly what comes next.', 'قبل ما توقفوا اللعب أو تطلعوا بدقيقتين، احكوا بهدوء شو الجاي.'], ['After a hard moment, write what happened just before it and what calmed it.', 'بعد أي نوبة، اكتبوا شو صار قبلها بالزبط، وشو هدّاها.']],
    emotional: [['Name the feeling first', 'سمّوا الشعور بالأول'], ['When your child is upset, sit close and say the feeling: “You are scared”. Then help.', 'لما طفلكم يزعل، اقعدوا جنبه وسمّوا الشعور: «هاد خوف». وبعدها ساعدوه.'], ['Write what started the feeling and how long it lasted.', 'اكتبوا شو بدّا الشعور، وقديش طوّل.']],
    learning: [['Read one short story a day', 'اقرأوا قصة قصيرة كل يوم'], ['Same time every day. Stop at one picture and ask: “What do you see?”', 'بنفس الوقت كل يوم. وقفوا عند صورة واسألوا: «شو شايف؟»'], ['Write what held your child’s attention and for how long.', 'اكتبوا شو شدّ انتباه طفلكم، وقديش ركّز معه.']],
    sensory: [['Make one calm corner', 'جهّزوا زاوية هادية'], ['A quiet place with a soft light. Go there together when things get too much.', 'مكان هادي وضوّه خفيف. روحوا عليه سوا لما الجو يصير كثير على طفلكم.'], ['Write what bothered your child: a sound, a light or a touch.', 'اكتبوا شو ضايق طفلكم: صوت، ضو، أو لمس.']],
    feeding: [['One new bite next to a favourite', 'لقمة جديدة جنب أكلة بيحبها'], ['Put a very small piece next to a food your child likes. No pressure to eat it.', 'حطّوا قطعة صغيرة كثير جنب أكلة مفضّلة. بدون ضغط ياكلها.'], ['Write what you offered and what was eaten.', 'اكتبوا شو قدّمتوا، وشو انأكل.']],
    sleep: [['The same three steps every night', 'نفس الثلاث خطوات كل ليلة'], ['Wash, a short story, then lights down. At the same time every night, without screens in the last hour.', 'غسيل، قصة قصيرة، وبعدها ضو خفيف. بنفس الوقت كل ليلة، وبدون شاشات بآخر ساعة.'], ['Write bedtime, how many times your child woke, and what helped.', 'اكتبوا وقت النوم، وكم مرة صحي طفلكم، وشو ساعد.']],
    medical: [['Write it down when it happens', 'اكتبوها وقت ما تصير'], ['Each time you notice it, write the time and what was happening. A doctor will ask about this.', 'كل ما تلاحظوا الإشي، اكتبوا الساعة وشو كان عم بيصير. الطبيب رح يسأل عنها.'], ['A short video can help the doctor too.', 'وفيديو قصير كمان بيساعد الطبيب.']],
    genetic: [['Repeat one daily skill together', 'كرّروا مهارة يومية سوا'], ['Choose one thing from your day, like holding a cup, and do it slowly together every day.', 'اختاروا إشي من يومكم، مثل مسك الكاسة، واعملوه سوا ببطء كل يوم.'], ['Write your questions as they come, so none is forgotten.', 'اكتبوا أسئلتكم وقت ما تخطر عبالكم، عشان ما تنتسى.']],
    everyday: [['Practise with one child, shortly', 'جرّبوا مع طفل واحد، ووقت قصير'], ['Try the hard situation in a small way: one friend, a short time, and stay close.', 'جرّبوا الموقف الصعب بشكل صغير: صاحب واحد، وقت قصير، وضلّوا قريبين.'], ['Write what went well and what was still hard.', 'اكتبوا شو زبط، وشو ضل صعب.']],
    other: [['Ten quiet minutes together', 'عشر دقايق هادية سوا'], ['Once a day, follow your child’s play without a phone, and only watch.', 'مرة باليوم، العبوا اللي بده إياه طفلكم بدون تلفون، وبس لاحظوا.'], ['Write one moment that made you wonder.', 'اكتبوا لحظة وحدة خلّتكم تفكروا.']]
  };
  const P = window.RafiqConcernPlan, order = ['example', 'extra', 'onset', 'context', 'change'];
  let child, context, state, area, screen = 'chat', draft = '', busy = null, topicsOpen = false, noteOpen = false, message = '';

  const childName = () => child.name || say('your child', 'طفلكم');
  const fresh = () => ({ id: 'concern_' + (globalThis.crypto?.randomUUID?.() || Date.now()), childId: child.id, topic: '', answers: {}, status: 'draft', version: 1 });
  const begin = () => { state = fresh(); area = null; draft = ''; message = ''; topicsOpen = noteOpen = false; screen = 'chat'; };
  const persist = () => { if (state.topic) P.save(state); };
  const notSaved = () => say('This was not saved. Please try again.', 'ما انحفظت. جرّبوا كمان مرة.');
  const urgent = () => state.urgent === true || window.RafiqConcernWords.urgent(state.answers.example);
  const emergency = () => say('If this is happening now, call 911 or go to the nearest hospital.', 'إذا هالإشي عم بيصير هلّق، اتصلوا بـ 911 أو روحوا لأقرب مستشفى.');
  const longDate = value => new Intl.DateTimeFormat(ar() ? 'ar-JO-u-nu-latn' : 'en-GB', { weekday: 'long', day: 'numeric', month: 'long' }).format(new Date(value));
  function setArea(id) { area = id; state.topic = areas[id].topic; RafiqData.setItem('rafiqConcernArea_' + child.id, id); }
  function show(card, focus) {
    const tabs = root.querySelector(':scope>.parent-records-tabs'); card.dataset.screen = screen; root.replaceChildren(...(tabs ? [tabs] : []), card);
    if (focus) { const target = card.querySelector('[data-focus]') || card.querySelector('h1'); target.tabIndex = target.matches('textarea,button') ? 0 : -1; target.focus({ preventScroll: true }); }
  }
  // Asks Rafiq's AI, but never keeps the family waiting: after 15 seconds the page goes on by itself.
  async function askRafiq(path, fields) {
    const stop = new AbortController(), timer = setTimeout(() => stop.abort(), 15000);
    try { return await window.RafiqAiTools.post(path, { childId: child.id, ...fields }, stop.signal); } catch { return null; } finally { clearTimeout(timer); }
  }

  // ---------- 1. The conversation ----------
  function pending() {
    if (!state.answers.example) return { id: 'example' };
    if (state.extra?.question && !state.extra.answer) return { id: 'extra', options: state.extra.options };
    return model.questions(state.topic, context).slice(1).find(q => !state.answers[q.id]) || null;
  }
  async function tell(text) {
    const mine = state, guess = window.RafiqConcernWords.guess(text); mine.answers.example = text; if (!area) setArea(guess || 'other'); else state.topic = areas[area].topic; draft = ''; topicsOpen = false;
    try { persist(); } catch { message = notSaved(); mine.answers = {}; draft = text; draw(true); return; }
    if (urgent()) { draw(true); return; }
    busy = 'listen'; draw(true); const reply = await askRafiq('/parent/ai/concern-listen', { text });
    if (state !== mine || busy !== 'listen') return; busy = null;
    if (reply) {
      if (!mine.chosen && !guess && Object.hasOwn(areas, reply.area) && reply.area !== 'other') setArea(reply.area);
      // A rule written by the Rafiq team answers first, in its own words.
      if (reply.urgent) mine.urgent = true; if (reply.rule) mine.rule = reply.rule;
      mine.reply = reply.reply || ''; if (reply.question && reply.options?.length > 1) mine.extra = { question: reply.question, options: reply.options };
      // What the parent already said is not asked again.
      mine.inferred = []; for (const id of ['onset', 'context']) if (reply[id]) { mine.answers[id] = reply[id]; mine.inferred.push(id); }
    }
    try { persist(); } catch { message = notSaved(); } draw(true);
  }
  function answer(id, value) {
    message = ''; const before = structuredClone(state); if (id === 'extra') state.extra.answer = value; else state.answers[id] = value;
    try { persist(); if (!pending()) { finish(); makePlan(); return; } } catch { state = before; message = notSaved(); } draw(true);
  }
  function undo() {
    message = ''; busy = null; const given = order.filter(id => !state.inferred?.includes(id) && (id === 'extra' ? state.extra?.answer : state.answers[id])), last = given.at(-1);
    if (!last) { state = fresh(); area = null; draw(true); return; }
    if (last === 'extra') delete state.extra.answer; else delete state.answers[last];
    if (last === 'example') { draft = root.querySelector('.cn-bubble.is-parent')?.textContent || ''; const chosen = state.chosen; state = { ...fresh(), id: state.id, chosen, topic: chosen ? state.topic : '' }; if (!chosen) area = null; }
    state.status = 'draft'; try { persist(); } catch { message = notSaved(); } draw(true);
  }
  function drawChat(focus) {
    const card = el('section', 'cr-card cn-chat'), head = el('header', 'cn-chat-head'), face = el('span', 'cn-face'), title = el('div'), log = el('div', 'cn-log'), now = busy ? null : pending(), error = el('p', 'cn-error', message);
    face.innerHTML = svg('talk', 24); title.append(el('h1', '', say('Tell Rafiq', 'احكوا لرفيق')), el('p', '', say('An AI helper, not a doctor', 'مساعد ذكي، مش طبيب'))); head.append(face, title);
    if (state.answers.example || area) head.append(button('cn-link cn-back', say('Back', 'رجوع'), undo)); error.setAttribute('role', 'alert');
    log.setAttribute('role', 'log'); log.setAttribute('aria-label', say('Conversation with Rafiq', 'محادثة مع رفيق')); log.tabIndex = 0;
    const rafiq = (...texts) => { const b = el('div', 'cn-bubble is-rafiq'); for (const x of texts) if (x) b.append(el('p', '', x)); if (state.answers.example && log.childElementCount) b.lastChild.className = 'cn-question'; log.append(b); }, parent = x => log.append(el('div', 'cn-bubble is-parent', x));
    rafiq(state.answers.example || !area ? say('Hello, I am Rafiq. What is on your mind about ' + childName() + '?', 'أهلًا، أنا رفيق. شو شاغل بالكم على ' + childName() + '؟') : say('Tell me about it: ', 'احكولي عن الموضوع: ') + pick(areas[area].name), !state.answers.example && area ? pick(areas[area].hint) : say('Write it the way you would tell a friend.', 'اكتبوها كأنكم بتحكوا مع حدا قريب.'));
    if (state.answers.example) {
      parent(state.answers.example); if (urgent() || state.rule) log.append(el('div', 'cn-bubble is-rule' + (urgent() ? ' is-urgent' : ' is-rafiq'), state.rule || emergency()));
      if (busy === 'listen') { const wait = el('div', 'cn-bubble is-rafiq is-typing', say('Rafiq is reading…', 'رفيق عم بيقرأ…')); log.append(wait); }
      else {
        let lead = state.reply || say('Thank you for telling me. A few quick questions, then a small plan.', 'شكرًا إنكم حكيتولي. كم سؤال سريع، وبعدها خطة صغيرة.');
        const asked = [...(state.extra ? [['extra', state.extra.question, state.extra.answer]] : []), ...model.questions(state.topic, context).slice(1).filter(q => !state.inferred?.includes(q.id)).map(q => [q.id, words(q.id), state.answers[q.id]])];
        for (const [, question, reply] of asked) { rafiq(lead, question); lead = ''; if (!reply) break; parent(words(reply)); }
      }
    }
    card.append(head, log);
    if (now?.id === 'example' || now?.id === 'extra') {
      const form = el('form', 'cn-compose'), field = el('textarea', 'cn-text'), send = el('button', 'screen-flow-primary', say('Send', 'ابعتوا')), first = now.id === 'example'; send.type = 'submit';
      field.rows = first ? 3 : 1; field.maxLength = first ? 1200 : 300; field.value = first ? draft : ''; field.placeholder = first ? say('Write here…', 'اكتبوا هون…') : say('Or write your own answer…', 'أو اكتبوا جوابكم…'); field.setAttribute('aria-label', field.placeholder); if (first) field.dataset.focus = '';
      field.oninput = () => { if (first) draft = field.value; error.textContent = message = ''; }; field.onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) { e.preventDefault(); form.requestSubmit(); } };
      form.onsubmit = e => { e.preventDefault(); const text = field.value.trim(); if (!text) { error.textContent = say('Write one short sentence first.', 'اكتبوا جملة قصيرة بالأول.'); field.focus(); return; } if (first) tell(text); else answer('extra', text); };
      if (!first) card.append(choices(now)); form.append(field, send);
      if (first && !area) {
        const girl = child.gender === 'female', examples = el('div', 'cn-examples');
        for (const [en, boy, her] of [['Does not say many words', 'ما بيحكي كثير', 'ما بتحكي كثير'], ['Wakes a lot at night', 'بيصحى كثير بالليل', 'بتصحى كثير بالليل'], ['Gets very angry', 'بيعصّب كثير', 'بتعصّب كثير'], ['Eats very little', 'بياكل قليل', 'بتاكل قليل']]) { const x = say(en, girl ? her : boy); examples.append(button('cn-example', x, () => { draft = field.value = (draft.trim() ? draft.trim() + say('. ', '، ') : '') + x; field.focus(); })); }
        examples.setAttribute('role', 'group'); examples.setAttribute('aria-label', say('Ways to start', 'بدايات بتساعدكم')); card.append(examples);
      }
      card.append(form, error); if (first) card.append(el('p', 'cn-small', say('Rafiq uses AI to understand your words. Please do not write full names.', 'رفيق بيستخدم ذكاء اصطناعي ليفهم كلامكم. بلا ما تكتبوا أسماء كاملة.')));
    } else { if (now) card.append(choices(now)); card.append(error); }
    if (now?.id === 'example' || (state.answers.example && !busy)) card.append(topics());
    show(card, focus); log.scrollTop = log.scrollHeight;
  }
  function choices(q) {
    const box = el('div', 'cn-choices'); box.setAttribute('role', 'group'); box.setAttribute('aria-label', q.id === 'extra' ? state.extra.question : words(q.id)); box.dataset.focus = '';
    for (const value of q.options) { const b = button('cn-choice', words(value), () => answer(q.id, value)); b.dataset.value = value; box.append(b); } return box;
  }
  function topics() {
    const box = el('details', 'cn-topics'), grid = el('div', 'cn-areas'); box.open = topicsOpen; box.ontoggle = () => { topicsOpen = box.open; };
    box.append(el('summary', '', area ? say('About: ' + pick(areas[area].name) + '. Change it', 'عن: ' + pick(areas[area].name) + '. غيّروه') : say('I would rather choose a topic', 'بفضّل أختار موضوع')), grid);
    for (const [id, a] of Object.entries(areas)) { const b = button('cn-area', undefined, () => { topicsOpen = false; setArea(id); state.chosen = true; try { persist(); } catch { message = notSaved(); } draw(true); }), i = el('span', 'cn-icon'); i.innerHTML = svg(a.icon, 22); b.dataset.area = id; b.setAttribute('aria-pressed', String(id === area)); b.append(i, el('strong', '', pick(a.name))); grid.append(b); }
    return box;
  }

  // ---------- 2. Saving, and the rules that decide how soon to ask a specialist ----------
  function journal(entry) {
    const key = 'rafiqAgeObservations_' + child.id, notes = JSON.parse(RafiqData.getItem(key) || '[]'); if (!Array.isArray(notes)) throw Error('Invalid notes');
    const old = notes.findIndex(n => n?.id === entry.id), row = { childId: child.id, sourcePage: 'Screening', createdAt: old >= 0 ? notes[old].createdAt : new Date().toISOString(), ageBandId: context.band?.id || null, ageBasis: context.basis, chronologicalAgeMonths: context.chronological.totalMonths, ageDays: context.chronological.days, ...entry };
    Object.assign(row, window.RafiqFamily.stamp(row, old >= 0 ? notes[old] : null)); if (old >= 0) notes[old] = row; else notes.push(row); RafiqData.setItem(key, JSON.stringify(notes));
  }
  const extraLine = () => state.extra?.answer ? state.extra.question + ' ' + state.extra.answer : '';
  function finish() {
    const summary = model.summary(child, state.topic, state.answers);
    journal({ id: state.id, type: 'concern', topic: state.topic, text: [pick(areas[area].name), ...summary.answers.map(a => words(a.id) + ' ' + words(a.answer)), extraLine()].filter(Boolean).join('\n') });
    window.RafiqFamily.notify(child.id, 'Child concern saved', 'Milestones');
    state = { ...state, status: 'complete', summary, completedAt: state.completedAt || new Date().toISOString() }; persist();
  }
  // Plain rules on the family's own answers and their latest skills list. The AI never decides this.
  function assess() {
    const a = state.answers, reasons = []; let level = 'watch';
    if (a.change === 'Yes') { level = 'soon'; reasons.push(say('Your child stopped doing something they used to do.', 'في إشي كان طفلكم يعمله وبطّل.')); }
    const consult = reason => { if (level === 'watch') level = 'consult'; reasons.push(reason); };
    if (state.followup === 'same') consult(say('A week passed and it is still the same.', 'مرق أسبوع وضل نفس الإشي.'));
    if (state.followup === 'worse') consult(say('It got worse during the week.', 'الوضع صار أسوأ خلال الأسبوع.'));
    if (['Several months ago', 'It has been a long-standing concern'].includes(a.onset)) consult(say('You have noticed it for months.', 'بتلاحظوه من شهور.'));
    if (a.context === 'Someone else mentioned it to me') consult(say('Someone else noticed it too.', 'في حدا ثاني لاحظه كمان.'));
    const skills = areas[area].skills;
    if (skills !== null) try {
      const checks = JSON.parse(RafiqData.getItem('rafiqMilestoneChecks_' + child.id) || '{}'), month = k => Number(k.match(/^cdc(\d+)/)?.[1] || 0), latest = Math.max(0, ...Object.keys(checks).map(month));
      const notYet = Object.entries(checks).filter(([k, v]) => v === 'not_yet' && month(k) === latest && (!skills || k.includes(':' + skills + ':'))).length;
      if (notYet >= 2) consult(say(`${notYet} skills for this age are marked “not yet” in the growth journal.`, `${notYet} مهارات لهالعمر معلّمة «لسا» بسجل النمو.`));
    } catch { /* The skills list only adds a reason. */ }
    return { level, reasons };
  }
  const specialty = () => state.answers.change === 'Yes' || area === 'sleep' ? 'pediatrician' : model.topics[state.topic].specialty;
  function bookingNote() {
    const a = state.answers, head = pick(areas[area].name) + ' · ' + K.ageLabel(context.chronological), note = state.plan?.notes?.at(-1)?.text;
    const rest = [...['onset', 'context', 'change'].map(id => words(id) + ' ' + words(a[id])), extraLine(), note ? say('Noticed later: ', 'لاحظنا بعدين: ') + note.slice(0, 120) : ''].filter(Boolean).join('\n').slice(0, 330), start = head + '\n' + words('example') + ' ';
    return (start + a.example.slice(0, Math.max(0, 499 - start.length - rest.length)) + '\n' + rest).slice(0, 500);
  }

  // ---------- 3. The plan ----------
  function builtIn(level) {
    const [title, text, watch] = tips[area], steps = [{ action: 'routine', title: pick(title), text: pick(text) }, { action: 'note', title: say('Write what you notice', 'اكتبوا شو بتلاحظوا'), text: pick(watch) }];
    return { intro: '', steps: level === 'watch' ? steps : [{ action: 'specialist', title: '', text: '' }, ...steps] };
  }
  function setPlan(made, level) {
    const now = Date.now(); state.plan = { createdAt: new Date(now).toISOString(), reviewAt: new Date(now + P.WEEK).toISOString(), level, intro: made.intro || '', source: made.model ? 'ai' : 'built-in', steps: made.steps.map(s => ({ action: s.action, title: s.title, text: s.text })), days: [], notes: [] }; state.level = level;
    try { persist(); } catch { message = notSaved(); }
  }
  async function makePlan() {
    const mine = state, { level } = assess(), last = state.history?.at(-1); screen = 'plan'; busy = 'plan'; draw(true);
    const details = { area, ...state.answers, extraQuestion: state.extra?.question, extraAnswer: state.extra?.answer, level, tried: last?.steps || [], notes: last?.notes || [] };
    const made = urgent() ? null : await askRafiq('/parent/ai/concern-plan', { details: JSON.stringify(details) });
    if (state !== mine) return; busy = null; const own = builtIn(level);
    if (made?.steps?.length && !made.steps.some(s => s.action === 'routine')) made.steps.splice(made.steps[0].action === 'specialist' ? 1 : 0, 0, own.steps.find(s => s.action === 'routine'));
    setPlan(made?.steps?.length ? made : own, level); draw(true);
  }
  function archive(outcome) {
    const p = state.plan; state.history = [...(state.history || []), { at: p.createdAt, outcome, days: p.days?.length || 0, steps: p.steps.filter(s => s.added).map(s => s.title), notes: (p.notes || []).map(n => n.text) }].slice(-6); state.followup = outcome; delete state.plan;
  }
  async function toSpecialists() {
    try { window.RafiqConcernBooking.write(child.id, bookingNote()); await RafiqData.saved?.(); location.assign('Specialists?specialty=' + encodeURIComponent(specialty())); } catch { message = notSaved(); draw(); }
  }
  function followUp(outcome) {
    if (outcome === 'better') { try { P.better(child, state); } catch { message = notSaved(); } draw(true); return; }
    archive(outcome); if (outcome === 'same') { makePlan(); return; }
    const { level } = assess(); setPlan(builtIn(level), level); toSpecialists();
  }
  function stepCard(step, i, main) {
    const li = el('li', 'cn-step'), copy = el('div', 'cn-step-copy'), acts = el('div', 'cn-step-acts'), someone = pick(who[specialty()] || who.pediatrician), plan = state.plan; li.dataset.action = step.action;
    const title = step.action === 'specialist' ? say('Talk to ' + someone, 'احكوا مع ' + someone) : step.title;
    const text = step.text || (plan.level === 'soon' ? say('When a child stops using a skill, it is good to ask early. It does not mean something is wrong.', 'لما طفل يبطّل يعمل مهارة كان يعرفها، منيح نسأل بدري. هاد ما بيعني إنه في مشكلة.') : say('Your summary goes with the booking, so you do not start from zero.', 'الملخص بيروح مع الحجز، فما بترجعوا تحكوا كل إشي من الأول.'));
    copy.append(el('h2', '', title), el('p', '', text)); const cls = main ? 'screen-flow-primary' : 'screen-flow-secondary', done = x => acts.append(el('span', 'cn-done', x));
    const store = change => { const before = structuredClone(state); try { change(); persist(); message = ''; } catch { state = before; message = notSaved(); } draw(); };
    if (step.action === 'routine') { if (!step.added) acts.append(button(cls, say('Add it to our days', 'ضيفوه لأيامنا'), () => store(() => { step.added = true; }))); else { done(say('On your home page ✓', 'صار بصفحتكم الرئيسية ✓')); if (!plan.days.includes(P.day())) acts.append(button('cn-link', say('We did it today', 'عملناها اليوم'), () => store(() => P.tick(state)))); else done(say('Done today ✓', 'عملناها اليوم ✓')); } }
    if (step.action === 'activity') { const a = link(cls, say('Open today’s activity', 'افتحوا نشاط اليوم'), 'DailyActivity'); acts.append(a); }
    if (step.action === 'specialist') acts.append(button(cls, say('Choose and book', 'اختاروا واحجزوا'), toSpecialists));
    if (step.action === 'note') {
      if (plan.notes.length) done(say(plan.notes.length + (plan.notes.length === 1 ? ' note saved ✓' : ' notes saved ✓'), plan.notes.length === 1 ? 'انحفظت ملاحظة ✓' : 'انحفظوا ' + plan.notes.length + ' ملاحظات ✓'));
      if (!noteOpen) acts.append(button(plan.notes.length ? 'cn-link' : cls, plan.notes.length ? say('Add another', 'زيدوا كمان') : say('Write a note', 'اكتبوا ملاحظة'), () => { noteOpen = true; draw(); root.querySelector('.cn-note textarea').focus(); }));
      else {
        const form = el('form', 'cn-note'), field = el('textarea', 'cn-text'), send = el('button', 'screen-flow-primary', say('Save', 'احفظوا')); send.type = 'submit'; field.rows = 2; field.maxLength = 600; field.setAttribute('aria-label', say('Your note', 'ملاحظتكم')); field.placeholder = say('What did you see today?', 'شو لاحظتوا اليوم؟');
        form.onsubmit = e => { e.preventDefault(); const value = field.value.trim(); if (!value) { field.focus(); return; } store(() => { const id = 'concernnote_' + (globalThis.crypto?.randomUUID?.() || Date.now()); journal({ id, type: 'observation', text: value }); plan.notes.push({ id, text: value.slice(0, 300), at: new Date().toISOString() }); plan.notes = plan.notes.slice(-10); noteOpen = false; }); };
        form.append(field, send); copy.append(form);
      }
    }
    li.append(el('span', 'cn-number', String(i + 1)), copy, acts); return li;
  }
  function drawPlan(focus) {
    const card = el('section', 'cr-card cn-plan'), error = el('p', 'cn-error', message); error.setAttribute('role', 'alert');
    if (busy === 'plan') { const wait = el('div', 'cn-wait'), face = el('span', 'cn-face'); face.innerHTML = svg('talk', 30); wait.setAttribute('role', 'status'); wait.append(face, el('h1', '', say('Rafiq is preparing a small plan…', 'رفيق بيجهّز خطة صغيرة…')), el('p', '', say('A few seconds.', 'كم ثانية بس.'))); card.append(wait); show(card, focus); return; }
    const plan = state.plan, { reasons } = assess(), again = () => button('cn-link', say('Another concern', 'قلق ثاني'), () => { begin(); draw(true); });
    if (plan.closedAt) { const wait = el('div', 'cn-wait'), face = el('span', 'cn-face'); face.innerHTML = svg('smile', 30); wait.append(face, el('h1', '', say('Lovely news!', 'خبر بيفرّح!')), el('p', '', say('We closed it and kept it in the growth journal.', 'سكّرنا الموضوع وحفظناه بسجل النمو.')), again()); card.append(wait); show(card, focus); return; }
    if (P.due(plan)) {
      const box = el('div', 'cn-review'), foot = el('div', 'cn-foot'); for (const [id, text] of P.answers()) { const b = button(id === 'better' ? 'screen-flow-primary' : 'screen-flow-secondary', text, () => followUp(id)); b.dataset.outcome = id; foot.append(b); }
      box.append(el('h2', '', say('A week has passed. How is it now?', 'مرق أسبوع. كيف صار الوضع؟')), foot); card.append(box);
    }
    card.append(el('h1', '', say('This week’s plan for ' + childName(), 'خطة ' + childName() + ' لهالأسبوع')), el('p', 'cn-lead', plan.intro || say('Small steps from what you told us. Start with one.', 'خطوات صغيرة من اللي حكيتوه. ابدأوا بوحدة.')));
    if (urgent()) card.append(el('p', 'cn-small cn-urgent cn-rule', state.rule || emergency()));
    if (plan.level !== 'watch' && reasons.length) card.append(el('p', 'cn-why', say('Why a specialist first? ', 'ليش المختص أول إشي؟ ') + reasons.join(' ')));
    const list = el('ol', 'cn-steps'), first = plan.steps.findIndex(s => !(s.added || (s.action === 'note' && plan.notes.length))); plan.steps.forEach((s, i) => list.append(stepCard(s, i, i === first))); card.append(list, error);
    if (!urgent() && ['feeding', 'medical'].includes(area)) card.append(el('p', 'cn-small cn-urgent', say('If eating or breathing ever seems unsafe, contact a doctor straight away.', 'إذا حسّيتوا إنه الأكل أو التنفّس مش آمن، احكوا مع طبيب فورًا.')));
    if (!P.due(plan)) card.append(el('p', 'cn-later', say('Rafiq will ask you how it went on ' + longDate(plan.reviewAt) + '.', 'رفيق بيسألكم كيف صار الوضع يوم ' + longDate(plan.reviewAt) + '.')));
    const mine = el('details', 'cn-answers'), dl = el('dl'), end = el('div', 'cn-end'); mine.append(el('summary', '', say('Your answers', 'إجاباتكم')), dl);
    for (const id of order) if (id === 'extra' ? state.extra?.answer : state.answers[id]) dl.append(el('dt', '', id === 'extra' ? state.extra.question : words(id)), el('dd', '', id === 'extra' ? state.extra.answer : words(state.answers[id])));
    if (context.supported) mine.append(button('cn-link', say('Change the answers', 'عدّلوا الإجابات'), () => { delete state.plan; delete state.followup; state.inferred = []; for (const id of ['onset', 'context']) delete state.answers[id]; screen = 'chat'; undo(); }));
    end.append(el('p', 'cn-small', plan.source === 'ai' ? say('Suggestions by an AI helper. Your answers are in the growth journal. Not a diagnosis.', 'اقتراحات من مساعد ذكي. وإجاباتكم محفوظة بسجل النمو. مش تشخيص.') : say('Your answers are in the growth journal. This is not a diagnosis.', 'إجاباتكم محفوظة بسجل النمو. هاد مش تشخيص.'))); if (context.supported) end.append(again()); card.append(mine, end); show(card, focus);
  }
  function drawTooOld() {
    const card = el('section', 'cr-card cn-plan'), foot = el('div', 'cn-foot'); foot.append(link('screen-flow-primary', say('Find a specialist', 'لاقوا مختص'), 'Specialists'), link('screen-flow-secondary', say('Check the child’s details', 'راجعوا بيانات الطفل'), 'ChildProfile'));
    card.append(el('h1', '', say('Rafiq’s questions are for ages 0 to 6', 'أسئلة رفيق لعمر 0 لـ 6 سنين')), el('p', 'cn-lead', say('You can still talk to a specialist about anything that worries you.', 'بتقدروا تحكوا مع مختص عن أي إشي مقلقكم.')), foot); show(card);
  }
  function draw(focus = false) {
    document.title = say('I have a concern | RAFIQ', 'عندي قلق | رفيق');
    if (!context.supported && screen !== 'plan') return drawTooOld();
    if (screen === 'plan') drawPlan(focus); else drawChat(focus);
  }

  root.dataset.noTranslate = '';
  try {
    const children = setup.readChildren(), wanted = params.get('child') || window.RafiqFamily.selected(); child = children.find(c => c.id === wanted) || children[0]; if (!child) { location.replace('Onboarding'); return; }
    window.RafiqFamily.select(child.id); context = setup.childContext(child);
    const raw = JSON.parse(RafiqData.getItem('rafiqConcernJourney_' + child.id) || 'null'), saved = raw?.childId === child.id && raw.version === 1 && Object.hasOwn(model.topics, raw.topic) && raw.answers && typeof raw.answers === 'object' ? raw : null, savedArea = RafiqData.getItem('rafiqConcernArea_' + child.id);
    const complete = saved?.status === 'complete' && ['example', 'onset', 'context', 'change'].every(id => typeof saved.answers[id] === 'string'), asked = params.get('area'), follow = params.get('followup'); begin();
    if (Object.hasOwn(areas, asked || '') && !(saved && !complete && savedArea === asked)) { area = asked; state.topic = areas[asked].topic; state.chosen = true; }
    else if (saved && !(complete && saved.plan?.closedAt)) {
      state = saved; area = areas[savedArea]?.topic === saved.topic ? savedArea : fromTopic[saved.topic];
      if (complete) { screen = 'plan'; if (!state.plan) { const { level } = assess(); setPlan(builtIn(level), level); } }
    }
    if (params.has('area') || params.has('followup')) history.replaceState(null, '', location.pathname);
    if (screen === 'plan' && P.due(state.plan) && ['same', 'worse'].includes(follow)) followUp(follow); else draw();
    K.onLang(() => draw());
  } catch (error) { console.error(error); root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
