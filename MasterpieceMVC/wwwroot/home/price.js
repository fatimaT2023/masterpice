/* The pricing cards rise in when the section comes into view, and each price counts up to its real value. */
(() => {
'use strict';
const section = document.querySelector('#plans.pr-story'); if (!section) return;
const nums = [...section.querySelectorAll('.pr-num[data-value]')];
const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
const show = (el, v) => { const d = +el.dataset.decimals || 0; el.textContent = v.toFixed(d); };
function count() {
  if (reduced) { nums.forEach(n => show(n, +n.dataset.value)); return; }
  const start = performance.now(), T = 1100;
  const step = t => {
    const k = Math.min(1, (t - start) / T), e = 1 - Math.pow(1 - k, 3);
    nums.forEach(n => show(n, +n.dataset.value * e));
    if (k < 1) requestAnimationFrame(step);
  };
  requestAnimationFrame(step);
}
if (!('IntersectionObserver' in window)) { section.classList.add('is-in'); return; }
nums.forEach(n => show(n, 0));
const io = new IntersectionObserver(e => {
  if (!e[0].isIntersecting) return;
  section.classList.add('is-in'); setTimeout(count, 250); io.disconnect();
}, { threshold: .25 });
io.observe(section);
})();
