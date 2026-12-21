/* During/after the session: the specialist's quick notes become a draft report (AiToolsController, local model).
   The draft only fills the form fields; nothing is saved or sent until the specialist reviews it and submits as usual.
   "Undo" puts back what was in the fields before. */
(function () {
  'use strict';
  const FIELDS = ['reportSummary', 'reportObservations', 'reportRecommendations', 'followUp'];
  const KEYS = { reportSummary: 'summary', reportObservations: 'observations', reportRecommendations: 'recommendations', followUp: 'followUp' };

  function build() {
    const { t, el, post, working } = window.RafiqAiTools;
    const main = document.querySelector('.report-main');
    const fields = FIELDS.map(id => document.getElementById(id));
    if (!main || fields.some(f => !f) || fields.some(f => f.disabled || f.readOnly)) return;
    document.getElementById('reportAiCard')?.remove();

    const box = el('section', 'ai-tool');
    box.id = 'reportAiCard';
    box.dataset.noTranslate = '';
    const title = el('h3');
    title.append(el('span', null, '✨ ' + t('Draft the report from your notes', 'جهّز التقرير من ملاحظاتك')), el('span', 'ai-badge', 'AI'));
    const intro = el('p', null, t('Write quick notes from the session. Rafiq arranges them into the report sections below, using only what you wrote. You review and edit everything before submitting.',
      'اكتب ملاحظات سريعة من الجلسة. رفيق برتّبها بأقسام التقرير تحت، من اللي كتبته بس. إنت بتراجع وبتعدّل كل شي قبل الإرسال.'));
    const notes = el('textarea');
    notes.id = 'reportAiNotes';
    notes.maxLength = 3000;
    notes.dir = 'auto';
    notes.rows = 5;
    notes.placeholder = t('e.g. good eye contact, about 15 words, difficulty with k/g, picture cards worked well. Home: name objects, two-word phrases. Review in one month.',
      'مثلاً: تواصل بصري جيد، حوالي 15 كلمة، صعوبة بـ ك/ق، بطاقات الصور نفعت. بالبيت: تسمية الأشياء، جمل من كلمتين. مراجعة بعد شهر.');
    notes.setAttribute('aria-label', t('Quick session notes', 'ملاحظات الجلسة السريعة'));
    const status = el('p', 'ai-status');
    status.setAttribute('role', 'status');
    const draft = el('button', '', t('Draft the report', 'جهّز المسودة'));
    draft.type = 'button';
    const undo = el('button', 'is-ghost', t('Undo', 'تراجع'));
    undo.type = 'button';
    undo.hidden = true;
    const note = el('p', 'ai-note', t('Drafted with a local AI model. You are responsible for the final report.', 'المسودة من نموذج ذكاء اصطناعي محلي. التقرير النهائي مسؤوليتك.'));
    let before = null;

    const fill = values => fields.forEach(f => { f.value = values[f.id] ?? ''; f.dispatchEvent(new Event('input', { bubbles: true })); });

    draft.addEventListener('click', async () => {
      if (notes.value.trim().length < 15) { status.textContent = t('Write a few quick notes first (at least a sentence).', 'اكتب كم ملاحظة سريعة أول (جملة على الأقل).'); notes.focus(); return; }
      draft.disabled = true;
      const stop = working(status, t('Rafiq is drafting… this can take up to a minute', 'رفيق عم يجهّز المسودة… ممكن ياخد لحد دقيقة'));
      try {
        const answer = await post('/specialist/ai/report-draft', { bookingId: sessionStorage.getItem('rafiqSelectedSpecialistBooking') || '', notes: notes.value });
        stop();
        before = Object.fromEntries(fields.map(f => [f.id, f.value]));
        fill(Object.fromEntries(FIELDS.map(id => [id, answer[KEYS[id]] || ''])));
        undo.hidden = false;
        status.textContent = t('Draft added below. Review every section before you submit.', 'انضافت المسودة تحت. راجع كل قسم قبل ما ترسل.');
        fields[0].scrollIntoView({ behavior: 'smooth', block: 'center' });
      } catch (error) { stop(); status.textContent = error.message; }
      finally { draft.disabled = false; }
    });
    undo.addEventListener('click', () => {
      if (!before) return;
      fill(before);
      before = null;
      undo.hidden = true;
      status.textContent = t('Your earlier text is back.', 'رجع النص اللي كان قبل.');
    });

    const actions = el('div', 'ai-actions');
    actions.append(draft, undo);
    box.append(title, intro, notes, actions, status, note);
    main.prepend(box);
  }

  document.addEventListener('DOMContentLoaded', () => {
    // After report-form.js has filled or locked the form.
    setTimeout(build, 0);
    new MutationObserver(() => { if (!document.getElementById('reportAiNotes')?.value) build(); })
      .observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  });
})();
