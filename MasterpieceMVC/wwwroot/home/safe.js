/* As you scroll, the chat plays out: everyday guidance, a refused diagnosis, an urgent case that pauses
   normal guidance, then the lock. Each moment lights up the matching rule. */
(() => {
'use strict';
const section = document.querySelector('#safety.sf-story'); if (!section) return;
if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
const $ = s => section.querySelector(s), $$ = s => [...section.querySelectorAll(s)];
const stage = $('.sf-stage'), chat = $('.sf-chat'), win = $('.sf-win'), feed = $('.sf-feed'), dots = $('.sf-dots'), lock = $('.sf-lock'), end = $('.sf-end');
const msgs = $$('.sf-msg'), rules = $$('.sf-rules li');
const AT = msgs.map(m => +m.dataset.at), RULE = [.15, .38, .6, .78];
const THINK = [[.08, .13], [.31, .37], [.55, .6]];              // "RAFIQ is typing" before each answer
let raf = 0, shift = 0;
function update() {
  raf = 0;
  const dist = Math.max(1, section.offsetHeight - stage.offsetHeight), p = -section.getBoundingClientRect().top / dist;
  let last = -1;
  msgs.forEach((m, i) => { const on = p >= AT[i]; m.classList.toggle('is-on', on); if (on) last = i; });
  msgs.forEach((m, i) => m.classList.toggle('sf-last', i === last));
  const thinking = THINK.some(([a, b]) => p >= a && p < b);
  dots.classList.toggle('is-on', thinking);
  if (last >= 0 && msgs[last].nextElementSibling !== dots) msgs[last].after(dots);   // the dots sit under the newest message
  chat.classList.toggle('is-paused', p >= AT[AT.length - 1]);
  // keep the newest message in view, like a real chat
  const bottomEl = thinking ? dots : (last >= 0 ? msgs[last] : null);
  const want = bottomEl ? Math.max(0, bottomEl.offsetTop + bottomEl.offsetHeight + 20 - win.clientHeight) : 0;
  shift += (want - shift) * .35; if (Math.abs(want - shift) > .5) run();
  feed.style.transform = `translateY(${(-shift).toFixed(1)}px)`;
  rules.forEach((r, i) => r.classList.toggle('is-on', p >= RULE[i]));
  lock.classList.toggle('is-on', p >= .76);
  end.classList.toggle('is-on', p >= .86);
}
const run = () => { if (!raf) raf = requestAnimationFrame(update); };
addEventListener('scroll', run, { passive: true });
addEventListener('resize', run, { passive: true });
update();
})();
