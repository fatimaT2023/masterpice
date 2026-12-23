/* The questions float in the room; scrolling gathers them into one card with a clear next step. */
(() => {
'use strict';
const section = document.querySelector('#studio.qa-story'); if (!section) return;
const stage = section.querySelector('.qa-stage'), card = section.querySelector('.qa-card'), line2 = section.querySelector('.qa-l2');
const bubbles = [...section.querySelectorAll('.qa-bubble')];
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const clamp = (n, a = 0, b = 1) => Math.max(a, Math.min(b, n)), lerp = (a, b, t) => a + (b - a) * t;
const smooth = n => { n = clamp(n); return n * n * (3 - 2 * n); };
let top = 0, distance = 1, raf = 0, active = false, now = 0, last = 0, mx = 0, my = 0, tx = 0, ty = 0;
const measure = () => { top = section.getBoundingClientRect().top + scrollY; distance = Math.max(1, section.offsetHeight - stage.offsetHeight); run(); };
const run = () => { if (!raf && active && !reduced.matches) raf = requestAnimationFrame(frame); };

function frame(t) {
  raf = 0; if (!active || document.hidden) { last = 0; return; }
  const dt = last ? Math.min(.05, (t - last) / 1000) : .016; last = t; now += dt;
  const p = (scrollY - top) / distance;                 // below 0 while the section is still coming up
  const W = stage.clientWidth, H = stage.clientHeight, cx = W / 2, cy = H * (parseFloat(card.style.getPropertyValue('--mid')) || 58) / 100;
  tx += (mx - tx) * (1 - Math.exp(-dt * 4)); ty += (my - ty) * (1 - Math.exp(-dt * 4));
  bubbles.forEach((b, i) => {
    const x0 = parseFloat(b.style.getPropertyValue('--x')) / 100 * W, y0 = parseFloat(b.style.getPropertyValue('--y')) / 100 * H;
    const half = b.offsetWidth / 2 + 10, nx = clamp(x0, half, W - half), shift = nx - x0;  // keep every bubble on screen on narrow phones
    const pop = smooth((p + .32 - i * .022) / .12);                       // they pop in one after another
    const gather = smooth((p - .26 - i * .014) / .26);                    // then drift to the middle and shrink away
    const depth = .4 + (i % 3) * .3;
    const fx = Math.sin(now * .7 + i * 1.7) * 9 + tx * 18 * depth, fy = Math.cos(now * .55 + i * 2.3) * 7 + ty * 12 * depth;
    const x = lerp(nx + fx, cx, gather), y = lerp(y0 + fy, cy, gather);
    const s = pop * lerp(1, .2, gather) * (1 + Math.sin(now * 1.3 + i) * .015);
    b.style.opacity = String(pop * (1 - smooth((gather - .55) / .4)));
    b.style.transform = `translate(${(x - x0).toFixed(1)}px,${(y - y0).toFixed(1)}px) translate(-50%,-50%) scale(${s.toFixed(3)}) rotate(${(Math.sin(now * .5 + i) * 2 * (1 - gather)).toFixed(2)}deg)`;
  });
  const c = smooth((p - .5) / .16), ring = Math.sin(Math.PI * smooth((p - .52) / .2));
  card.style.opacity = String(c);
  card.style.transform = `translate(-50%,-50%) translateY(${((1 - c) * 30).toFixed(1)}px) scale(${(.85 + .15 * c + ring * .015).toFixed(3)})`;
  card.style.setProperty('--ring', ring.toFixed(3)); card.classList.toggle('is-on', c > .6); card.inert = c < .6;
  line2.style.opacity = String(smooth((p - .46) / .14)); line2.style.transform = `translateY(${((1 - smooth((p - .46) / .14)) * 14).toFixed(1)}px)`;
  raf = requestAnimationFrame(frame);
}
addEventListener('pointermove', e => { mx = e.clientX / innerWidth - .5; my = e.clientY / innerHeight - .5; }, { passive: true });
addEventListener('resize', measure, { passive: true });
new IntersectionObserver(e => { active = e[0].isIntersecting; if (active) { measure(); } }, { rootMargin: '20% 0px' }).observe(section);
document.addEventListener('visibilitychange', () => { last = 0; run(); });
if (reduced.matches) { card.inert = false; card.classList.add('is-on'); }
measure();
})();
