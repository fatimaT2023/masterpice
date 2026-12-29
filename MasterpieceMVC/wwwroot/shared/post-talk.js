/* Likes and comments change in place. Every button already works as an ordinary form (PostTalkController); this only asks for the changed part. */
(() => {
  'use strict';
  document.addEventListener('submit', async event => {
    const box = event.target.closest('[data-talk]'); if (!box) return;
    event.preventDefault(); if (box.ariaBusy === 'true') return;
    const button = event.submitter, data = new FormData(event.target), key = button?.dataset.key, writing = event.target.id !== 'tf-' + box.dataset.talk;
    data.set('Child', window.RafiqFamily?.selected() || ''); box.ariaBusy = 'true';
    try {
      const answer = await fetch(button?.hasAttribute('formaction') ? button.formAction : event.target.action, { method: 'POST', body: data, headers: { 'X-Requested-With': 'fetch' } });
      if (!answer.ok || answer.redirected) throw Error();
      box.insertAdjacentHTML('afterend', await answer.text()); const now = box.nextElementSibling;
      // Earlier comments that were open stay open.
      if (box.querySelector('.pt-early')?.open && now.querySelector('.pt-early')) now.querySelector('.pt-early').open = true;
      box.remove();
      (now.querySelector('.pt-problem:not(:empty)')?.closest('form').querySelector('textarea') || (writing ? now.querySelector('.pt-write:last-of-type textarea') : now.querySelector(`[data-key="${key}"]`)))?.focus({ preventScroll: true });
    } catch {
      box.ariaBusy = 'false';
      box.querySelector('.pt-status').textContent = document.documentElement.lang === 'ar' ? 'ما زبط. حدّثوا الصفحة وجربوا مرة ثانية.' : 'That did not work. Reload the page and try again.';
    }
  });
  // A link from a notice: open what holds the comment.
  const goal = location.hash.length > 3 && document.getElementById(location.hash.slice(1)); if (!goal) return;
  for (let at = goal; at; at = at.parentElement) { if (at.localName === 'details') at.open = true; if (at.popover) at.showPopover(); }
  goal.scrollIntoView({ block: 'center' }); goal.classList.add('is-goal');
})();
