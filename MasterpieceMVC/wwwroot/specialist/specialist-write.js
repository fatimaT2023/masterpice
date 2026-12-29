/* Writing pages of an appointment (session notes, report): ideas to add with one click, the AI draft, and a question before leaving unsaved text. */
(() => {
  'use strict';
  const form = document.querySelector('form[data-keep]'); if (!form) return;
  const get = id => document.getElementById(id), arabic = () => document.documentElement.lang === 'ar', say = (en, ar) => arabic() ? ar : en;
  let changed = false;
  form.addEventListener('input', () => { changed = true; form.dataset.changed = ''; });
  // A field with a problem inside a closed part: open the part, so the browser can show it.
  form.addEventListener('invalid', event => { const part = event.target.closest('details:not([open])'); if (part) part.open = true; }, true);
  form.addEventListener('submit', () => { changed = false; });
  window.addEventListener('beforeunload', event => { if (changed) event.preventDefault(); });

  form.addEventListener('click', event => {
    const idea = event.target.closest('[data-idea-en]'); if (!idea) return;
    const field = get('sdRecommendations'), line = arabic() ? idea.dataset.ideaAr : idea.dataset.ideaEn, lines = field.value.split('\n').filter(x => x.trim());
    if (!lines.includes(line)) { field.value = [...lines, line].join('\n'); changed = true; }
    field.focus();
  });

  // The draft only fills the fields. Nothing is saved or sent until the specialist does it (AiToolsController.ReportDraft).
  const box = get('sdAi'); if (!box) return;
  const fields = { summary: get('sdSummary'), observations: get('sdObservations'), recommendations: get('sdRecommendations'), followUp: get('sdFollowUp') };
  const notes = get('sdAiNotes'), draft = box.querySelector('[data-draft]'), undo = box.querySelector('[data-undo]'), status = box.querySelector('[data-status]');
  const fill = values => { for (const [key, field] of Object.entries(fields)) field.value = values[key] || ''; changed = true; };
  let before;
  draft.addEventListener('click', async () => {
    if (notes.value.trim().length < 15) { status.textContent = say('Write a sentence or two first.', 'اكتب جملة أو جملتين أولًا.'); notes.focus(); return; }
    draft.disabled = true; status.textContent = say('Preparing the draft. It can take a minute.', 'يجهّز المسودة، وقد يستغرق دقيقة.');
    try {
      const answer = await fetch('/specialist/ai/report-draft', { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: form.elements.__RequestVerificationToken.value, bookingId: box.dataset.booking, notes: notes.value }) });
      if (!answer.ok) throw Error(answer.status === 400 ? await answer.text() : '');
      const values = await answer.json();
      before = Object.fromEntries(Object.entries(fields).map(([key, field]) => [key, field.value]));
      fill(values); undo.hidden = false; status.textContent = say('The draft is below. Review every part.', 'المسودة في الأسفل. راجع كل جزء.');
      fields.summary.scrollIntoView({ block: 'center' }); fields.summary.focus({ preventScroll: true });
    } catch (error) { status.textContent = error.message || say('The draft did not work. Try again, or write it yourself.', 'لم تجهز المسودة. حاول مرة أخرى أو اكتبها بنفسك.'); }
    draft.disabled = false;
  });
  undo.addEventListener('click', () => { fill(before); undo.hidden = true; status.textContent = say('Your text is back.', 'عاد نصّك.'); });
})();
