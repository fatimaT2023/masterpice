/* Before the session: Rafiq suggests questions the family can ask the specialist (AiToolsController).
   The family edits them and saves them with the appointment; the specialist sees them on the booking.
   The block sits right after each upcoming appointment's actions ([data-appt], appointment-tracker.js). */
(function () {
  'use strict';
  const OPEN = ['pending', 'accepted', 'reschedule_proposed'];
  const saved = new Map();   // bookingId -> text saved in this visit
  const A = () => window.RafiqAppointments;
  const T = () => window.RafiqAiTools;

  function questionsText(answer) {
    const { t } = T();
    const lines = (answer.questions || []).map((q, i) => (i + 1) + '. ' + q);
    if ((answer.bring || []).length) lines.push('', t('To bring:', 'شو نجيب معنا:'), ...answer.bring.map(b => '- ' + b));
    return lines.join('\n');
  }

  function build(booking) {
    const { t, el, post, working } = T();
    const box = el('section', 'ai-tool ai-prep');
    box.dataset.prepFor = booking.id;
    box.dataset.noTranslate = '';
    const title = el('h3');
    title.append(el('span', null, '✨ ' + t('Prepare your questions', 'جهّزوا أسئلتكم')), el('span', 'ai-badge', 'AI'));
    const intro = el('p', null, t('Rafiq suggests questions for this specialist from your reason for booking and your child\'s age. Edit them, then save them for the specialist.',
      'رفيق بيقترح أسئلة لهالمختص من سبب الحجز وعمر طفلكم. عدّلوها وبعدين احفظوها للمختص.'));
    const text = el('textarea');
    text.maxLength = 1500;
    text.dir = 'auto';
    text.rows = 7;
    text.setAttribute('aria-label', t('Your questions for the specialist', 'أسئلتكم للمختص'));
    text.setAttribute('data-user-content', '');
    const current = saved.has(booking.id) ? saved.get(booking.id) : (booking.familyQuestions || '');
    text.value = current;
    text.hidden = !current;
    const status = el('p', 'ai-status');
    status.setAttribute('role', 'status');
    if (current) status.textContent = t('Saved for the specialist.', 'محفوظة للمختص.');
    const suggest = el('button', current ? 'is-ghost' : '', current ? t('Suggest again', 'اقترح من جديد') : t('Suggest questions', 'اقترح أسئلة'));
    suggest.type = 'button';
    const save = el('button', '', t('Save for the specialist', 'احفظها للمختص'));
    save.type = 'button';
    save.hidden = !current;
    const note = el('p', 'ai-note', t('Suggestions come from a local AI model and are not medical advice.', 'الاقتراحات من نموذج ذكاء اصطناعي محلي، ومش نصيحة طبية.'));

    suggest.addEventListener('click', async () => {
      suggest.disabled = save.disabled = true;
      const stop = working(status, t('Rafiq is preparing questions… this can take up to a minute', 'رفيق عم يجهّز الأسئلة… ممكن ياخد لحد دقيقة'));
      try {
        const answer = await post('/parent/ai/session-questions', { bookingId: booking.id });
        stop();
        text.value = questionsText(answer);
        text.hidden = false;
        save.hidden = false;
        suggest.textContent = t('Suggest again', 'اقترح من جديد');
        suggest.className = 'is-ghost';
        status.textContent = answer.source === 'ai'
          ? t('Here are some ideas. Edit them, then save.', 'هاي أفكار. عدّلوها وبعدين احفظوها.')
          : t('Rafiq\'s AI is busy, so here are general questions. Edit them, then save.', 'الذكاء الاصطناعي مشغول، فهاي أسئلة عامة. عدّلوها وبعدين احفظوها.');
        text.focus();
      } catch (error) { stop(); status.textContent = error.message; }
      finally { suggest.disabled = save.disabled = false; }
    });
    save.addEventListener('click', async () => {
      save.disabled = true;
      try {
        await post('/parent/ai/save-questions', { bookingId: booking.id, text: text.value });
        saved.set(booking.id, text.value.trim());
        status.textContent = text.value.trim() ? t('Saved for the specialist.', 'محفوظة للمختص.') : t('Questions removed.', 'انحذفت الأسئلة.');
      } catch (error) { status.textContent = error.message; }
      finally { save.disabled = false; }
    });

    const actions = el('div', 'ai-actions');
    actions.append(suggest, save);
    box.append(title, intro, text, actions, status, note);
    return box;
  }

  function sync() {
    if (!A() || !T()) return;
    const rows = A().read();
    document.querySelectorAll('[data-appt]').forEach(mount => {
      const booking = rows.find(b => b.id === mount.dataset.appt);
      const existing = mount.parentElement?.querySelector(':scope > .ai-prep[data-prep-for="' + CSS.escape(mount.dataset.appt) + '"]');
      const open = booking && OPEN.includes(A().stateOf(booking));
      if (!open) { existing?.remove(); return; }
      if (!existing) mount.after(build(booking));
    });
  }

  document.addEventListener('DOMContentLoaded', () => {
    sync();
    new MutationObserver(sync).observe(document.body, { childList: true, subtree: true });
    new MutationObserver(() => document.querySelectorAll('.ai-prep').forEach(box => box.remove())).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  });
})();
