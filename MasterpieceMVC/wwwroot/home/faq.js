/* FAQ: topic filters, and answers that open and close smoothly. Without JS the native <details> still work. */
(() => {
'use strict';
const section = document.querySelector('#faq.fq-story'); if (!section) return;
const items = [...section.querySelectorAll('.fq-item')], tabs = [...section.querySelectorAll('.fq-tabs button')];
const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
tabs.forEach(tab => tab.addEventListener('click', () => {
  const topic = tab.dataset.topic;
  tabs.forEach(t => t.setAttribute('aria-pressed', String(t === tab)));
  items.forEach(it => it.classList.toggle('is-hidden', topic !== 'all' && !it.dataset.topic.split(' ').includes(topic)));
}));
items.forEach(item => {
  const summary = item.querySelector('summary'), answer = item.querySelector('.fq-answer');
  let anim = null;
  summary.addEventListener('click', e => {
    if (reduced || !answer.animate) return;           // let the browser open it as usual
    e.preventDefault();
    anim?.cancel();
    const opening = !item.open, start = item.offsetHeight;
    if (opening) item.open = true;
    const end = opening ? summary.offsetHeight + answer.offsetHeight : summary.offsetHeight;
    item.style.overflow = 'hidden';
    anim = item.animate({ height: [start + 'px', end + 'px'] }, { duration: 320, easing: 'cubic-bezier(.2,.8,.3,1)' });
    answer.animate({ opacity: opening ? [0, 1] : [1, 0], transform: opening ? ['translateY(-6px)', 'none'] : ['none', 'translateY(-6px)'] }, { duration: 260, fill: 'both' });
    anim.onfinish = () => { anim = null; if (!opening) item.open = false; item.style.overflow = ''; };
  });
});
})();
