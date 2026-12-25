(() => {
  const footer = document.getElementById('rafiq-footer');
  if (!footer) return;
  const ar = () => document.documentElement.lang === 'ar';
  const year = footer.querySelector('#footerYear'); if (year) year.textContent = new Date().getFullYear();

  // Copy the support email and say so on the button for a moment.
  const copyBtn = footer.querySelector('[data-copy-email]');
  copyBtn?.addEventListener('click', async () => {
    const label = copyBtn.firstChild;
    const before = label.textContent;
    try { await navigator.clipboard.writeText(copyBtn.dataset.copyEmail); label.textContent = ar() ? 'تم النسخ ✓' : 'Copied ✓'; }
    catch { label.textContent = copyBtn.dataset.copyEmail; }
    copyBtn.classList.add('is-done');
    setTimeout(() => { label.textContent = before; copyBtn.classList.remove('is-done'); }, 1800);
  });

  footer.querySelector('.ft-top')?.addEventListener('click', () =>
    scrollTo({ top: 0, behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' }));

  const dialog = footer.querySelector('dialog');
  const contact = copyBtn?.dataset.copyEmail || '';
  const copy = {
    privacy: [['Privacy Policy', `The RAFIQ privacy policy has not been published in this preview. For privacy questions, contact ${contact}.`],
              ['سياسة الخصوصية', `لم تُنشر سياسة الخصوصية في هذه النسخة بعد. لأي سؤال عن الخصوصية راسلونا على ${contact}.`]],
    terms: [['Terms of Use', 'Terms of Use are not yet published in this preview. Contact the team before registering for live services.'],
            ['شروط الاستخدام', 'لم تُنشر شروط الاستخدام في هذه النسخة بعد. تواصلوا مع الفريق قبل التسجيل في الخدمات الفعلية.']],
    accessibility: [['Accessibility', `This site supports keyboard navigation, visible focus and reduced-motion settings. If something is hard to use, contact ${contact}.`],
                    ['إمكانية الوصول', `الموقع يدعم التنقل بلوحة المفاتيح وإظهار التركيز وتقليل الحركة. إذا واجهتم صعوبة راسلونا على ${contact}.`]]
  };
  footer.querySelectorAll('[data-footer-info]').forEach(button => button.addEventListener('click', () => {
    const [title, body] = copy[button.dataset.footerInfo][ar() ? 1 : 0];
    dialog.querySelector('h2').textContent = title; dialog.querySelector('p').textContent = body; dialog.showModal();
  }));
  dialog?.querySelector('.gf-close').addEventListener('click', () => dialog.close());
  dialog?.addEventListener('click', e => {
    if (e.target !== dialog) return;
    const r = dialog.getBoundingClientRect();
    if (e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom) dialog.close();
  });
})();
