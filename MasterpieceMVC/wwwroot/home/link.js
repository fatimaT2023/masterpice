/* A booking flies from the parent's phone to the specialist's laptop, the notes get written,
   and the report flies back to the phone. All driven by scroll. */
(() => {
'use strict';
const section = document.querySelector('#openings.sp-story'); if (!section) return;
if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
const $ = s => section.querySelector(s), $$ = s => [...section.querySelectorAll(s)];
const stage = $('.sp-stage'), phone = $('.sp-phone'), laptop = $('.sp-laptop'), slot = $('.sp-slot.new'), notify = $('.sp-notify'), earn = $('.sp-earn'), end = $('.sp-end');
const flyA = $('.sp-fly-book'), flyB = $('.sp-fly-report'), lines = $$('.sp-line'), says = $$('.sp-say span'), booking = $('.sp-booking');
const clamp = (n, a = 0, b = 1) => Math.max(a, Math.min(b, n)), smooth = n => { n = clamp(n); return n * n * (3 - 2 * n); };
const band = (p, a, b, f = .04) => smooth((p - a) / f) * (1 - smooth((p - b) / f));
let raf = 0, full = lines.map(() => 0);
const measureLines = () => { full = lines.map(l => { l.style.width = 'auto'; const w = l.scrollWidth; return w; }); };
function centre(el) { const r = el.getBoundingClientRect(), s = stage.getBoundingClientRect(); return [r.left - s.left + r.width / 2, r.top - s.top + r.height / 2]; }
function fly(el, from, to, t) {                                   // along a little arc, with a small turn
  const [ax, ay] = centre(from), [bx, by] = centre(to), e = smooth(t), x = ax + (bx - ax) * e, y = ay + (by - ay) * e - Math.sin(Math.PI * e) * 120;
  el.style.opacity = String(t <= 0 || t >= 1 ? 0 : smooth(t / .12) * (1 - smooth((t - .88) / .12)));
  el.style.transform = `translate(${x.toFixed(1)}px,${y.toFixed(1)}px) translate(-50%,-50%) rotate(${(Math.sin(Math.PI * e) * (bx > ax ? 6 : -6)).toFixed(1)}deg) scale(${(.85 + Math.sin(Math.PI * e) * .2).toFixed(3)})`;
}
function update() {
  raf = 0;
  const dist = Math.max(1, section.offsetHeight - stage.offsetHeight), p = -section.getBoundingClientRect().top / dist;
  booking.style.opacity = String(1 - smooth((p - .14) / .04) * .55);
  fly(flyA, phone, slot, (p - .12) / .16);
  slot.classList.toggle('is-on', p > .27);
  const typed = clamp((p - .36) / .2) * lines.length;                // the notes appear line by line
  lines.forEach((l, i) => { const t = clamp(typed - i); l.style.width = (t * full[i]).toFixed(1) + 'px'; l.classList.toggle('is-typing', t > 0 && t < 1); });
  fly(flyB, laptop.querySelector('.sp-notes'), phone, (p - .6) / .16);
  const n = smooth((p - .74) / .04); notify.style.opacity = String(n); notify.style.transform = `translateY(${((1 - n) * -1.5).toFixed(2)}em)`;
  const e = smooth((p - .76) / .05); earn.style.opacity = String(e); earn.style.transform = `translateY(${((1 - e) * 8).toFixed(1)}px)`;
  const marks = [band(p, .04, .3), band(p, .32, .58), band(p, .62, .86)];
  says.forEach((s, i) => { s.style.opacity = String(marks[i]); s.style.transform = `translateY(${((1 - marks[i]) * 10).toFixed(1)}px)`; });
  const fin = smooth((p - .88) / .05); end.style.opacity = String(fin); end.classList.toggle('is-on', fin > .6); end.inert = fin < .6;
}
const run = () => { if (!raf) raf = requestAnimationFrame(update); };
addEventListener('scroll', run, { passive: true });
addEventListener('resize', () => { measureLines(); run(); }, { passive: true });
new MutationObserver(() => setTimeout(() => { measureLines(); run(); }, 60)).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
end.inert = true;
(document.fonts?.ready || Promise.resolve()).then(() => { measureLines(); update(); });
measureLines(); update();
})();
