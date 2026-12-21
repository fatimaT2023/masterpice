/* After the session: Rafiq explains the specialist's report in plain words (AiToolsController, local model).
   The explanation is saved with the report once per language, so opening the report again does not ask the model. */
(function () {
  'use strict';
  function selectedReport() {
    const id = sessionStorage.getItem('rafiqSelectedReportBooking');
    try { return (JSON.parse(RafiqData.getItem('rafiqSpecialistReports')) || []).find(r => r.bookingId === id && r.status === 'submitted') || null; }
    catch (e) { return null; }
  }

  function build() {
    const { t, el, post, lang, working } = window.RafiqAiTools;
    const report = selectedReport();
    const summary = document.getElementById('reportSummary');
    document.getElementById('reportExplainCard')?.remove();
    if (!report || !summary || document.getElementById('reportView')?.hidden) return;

    const box = el('section', 'ai-tool');
    box.id = 'reportExplainCard';
    box.dataset.noTranslate = '';
    const title = el('h3');
    title.append(el('span', null, '✨ ' + t('This report in simple words', 'التقرير بكلام بسيط')), el('span', 'ai-badge', 'AI'));
    const body = el('div');
    const status = el('p', 'ai-status');
    status.setAttribute('role', 'status');
    const explain = el('button', '', t('Explain this report simply', 'اشرحولي التقرير'));
    explain.type = 'button';
    const note = el('p', 'ai-note', t('A simplified explanation by a local AI model. The specialist\'s report is the reference.', 'شرح مبسّط من نموذج ذكاء اصطناعي محلي. المرجع هو تقرير المختص.'));

    const list = (heading, items) => {
      if (!items || !items.length) return;
      body.append(el('h4', null, heading));
      const ul = el('ul');
      items.forEach(item => { const li = el('li', null, item); li.setAttribute('data-user-content', ''); ul.append(li); });
      body.append(ul);
    };
    const show = answer => {
      body.replaceChildren();
      String(answer.meaning || '').split(/\n+/).filter(Boolean).forEach(p => { const para = el('p', null, p); para.setAttribute('data-user-content', ''); body.append(para); });
      list(t('What you can do at home this week', 'شو بتقدروا تعملوا بالبيت هالأسبوع'), answer.atHome);
      list(t('Questions you may want to ask the specialist', 'أسئلة ممكن تسألوها للمختص'), answer.askSpecialist);
      explain.hidden = true;
      status.textContent = '';
    };

    const cached = report.aiExplain && report.aiExplain[lang()];
    if (cached) show(cached);
    else body.append(el('p', null, t('Not sure what some words mean? Rafiq can explain the specialist\'s report in plain language, with simple steps for home.',
      'في كلمات مش واضحة؟ رفيق بيقدر يشرح تقرير المختص بكلام بسيط، مع خطوات سهلة للبيت.')));

    explain.addEventListener('click', async () => {
      explain.disabled = true;
      const stop = working(status, t('Rafiq is reading the report… this can take up to a minute', 'رفيق عم يقرأ التقرير… ممكن ياخد لحد دقيقة'));
      try {
        const answer = await post('/parent/ai/explain-report', { reportId: report.id });
        stop();
        report.aiExplain = { ...(report.aiExplain || {}), [lang()]: answer };
        show(answer);
      } catch (error) { stop(); status.textContent = error.message; }
      finally { explain.disabled = false; }
    });

    const actions = el('div', 'ai-actions');
    actions.append(explain);
    box.append(title, body, actions, status, note);
    const anchor = summary.closest('section') || summary.parentElement;
    anchor.before(box);
  }

  document.addEventListener('DOMContentLoaded', () => {
    setTimeout(build, 0);
    new MutationObserver(build).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  });
})();
