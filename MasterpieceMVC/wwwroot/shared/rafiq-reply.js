/* Rafiq's answer to one saved note (POST /parent/ai/note-reply, NoteAdviceService).
   The growth journal and the end of an activity both ask and draw it here. */
(function () {
  'use strict';
  const K = window.RafiqServicesKit, { el } = K, say = (en, arabic) => K.lang() === 'ar' ? arabic : en;
  async function ask(noteId) {
    const stop = new AbortController(), timer = setTimeout(() => stop.abort(), 30000);
    try { await RafiqData.saved(); return await window.RafiqAiTools.post('/parent/ai/note-reply', { noteId }, stop.signal); }
    finally { clearTimeout(timer); }
  }
  // state: 'waiting', 'failed', or the answer itself. Without an answer there is no card.
  function card(state, childId, retry) {
    if (!state) return null;
    const box = el('section', 'gj-rafiq'), head = el('p', 'gj-rafiq-name'), kid = 'child=' + encodeURIComponent(childId); box.setAttribute('role', 'status');
    const way = (label, href) => { const a = el('a', 'gj-way', label); a.href = href; return a; }, specialist = () => way(say('Talk to a specialist', 'احكوا مع مختص'), 'Specialists?' + kid);
    head.innerHTML = K.svg('star', 16); head.append(say('Rafiq', 'رفيق')); box.append(head);
    if (state === 'waiting') { box.classList.add('is-waiting'); box.append(el('p', '', say('Rafiq is reading what you wrote…', 'رفيق عم يقرأ اللي كتبتوه…'))); return box; }
    if (state === 'failed') {
      const again = el('button', 'gj-link', say('Try again', 'جرّبوا مرة ثانية')); again.type = 'button'; again.onclick = retry;
      box.append(el('p', '', say('Your note is saved, but Rafiq could not answer now.', 'ملاحظتكم محفوظة، بس رفيق ما قدر يرد هلّق.')), again); return box;
    }
    // A rule written by the Rafiq team.
    if (state.rule) { box.classList.toggle('is-urgent', state.urgent === true); box.append(el('p', 'gj-rule', state.rule)); if (!state.urgent) box.append(specialist()); return box; }
    if (state.urgent) { box.classList.add('is-urgent'); box.append(el('p', '', say('If this is happening now, call 911 or go to the nearest hospital.', 'إذا هالإشي عم بيصير هلّق، اتصلوا بـ 911 أو روحوا لأقرب مستشفى.'))); return box; }
    if (state.reply) box.append(el('p', '', state.reply));
    if (state.pattern) box.append(el('p', 'gj-pattern', state.pattern));
    const list = el('ul'); for (const step of state.steps || []) list.append(el('li', '', step)); box.append(el('h4', '', say('Try this', 'جرّبوا هيك')), list);
    const ways = el('div', 'gj-ways');
    if (state.activity) ways.append(way(say('Play: ', 'العبوا: ') + state.activity.title, 'Activities?' + kid + '&activity=' + encodeURIComponent(state.activity.key)));
    if (state.specialist) ways.append(specialist());
    if (ways.childElementCount) box.append(ways);
    box.append(el('p', 'gj-private', say('Ideas for home, not a diagnosis.', 'أفكار للبيت، مش تشخيص.')));
    return box;
  }
  window.RafiqNoteReply = { ask, card };
})();
