/* As you scroll, the phone's screen and the copy beside it move through four feature groups. */
(() => {
'use strict';
const section = document.querySelector('#labs.ph-story'); if (!section) return;
const stage = section.querySelector('.ph-stage'), phone = section.querySelector('.ph-phone'), head = section.querySelector('.ph-head'), end = section.querySelector('.ph-end');
const groups = [...section.querySelectorAll('.ph-group')], apps = [...section.querySelectorAll('.ph-app')], rail = [...section.querySelectorAll('.ph-rail li')];
if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
const clamp = (n, a = 0, b = 1) => Math.max(a, Math.min(b, n)), smooth = n => { n = clamp(n); return n * n * (3 - 2 * n); };
const N = groups.length, START = .1, SPAN = .74;                  // steps run between 10% and 84% of the scroll
let top = 0, dist = 1, raf = 0, active = false, last = 0, now = 0, mx = 0, my = 0, tx = 0, ty = 0, k = 0;
const measure = () => { top = section.getBoundingClientRect().top + scrollY; dist = Math.max(1, section.offsetHeight - stage.offsetHeight); run(); };
const run = () => { if (!raf && active) raf = requestAnimationFrame(frame); };
function frame(t) {
  raf = 0; if (!active || document.hidden) { last = 0; return; }
  const dt = last ? Math.min(.05, (t - last) / 1000) : .016; last = t; now += dt;
  const p = clamp((scrollY - top) / dist, -.3, 1.2);
  const target = clamp((p - START) / SPAN * N, 0, N - .001);        // 0..N, e.g. 1.5 = halfway from group 2 to 3
  k += (target - k) * (1 - Math.exp(-dt * 10));
  const enter = smooth((p + .25) / .3);                               // phone rises in while the section arrives
  const mobile = innerWidth <= 900;
  head.style.opacity = String(1 - smooth((p - .04) / .06));
  head.style.transform = `translateY(${(-smooth((p - .04) / .06) * 30).toFixed(1)}px)`;
  groups.forEach((g, i) => {
    let d = k - i - .5; if (i === N - 1) d = Math.min(d, 0);       // the last group stays to the end                                             // 0 while this group is in the middle of its turn
    const o = p < START ? 0 : smooth(1 - (Math.abs(d) - .3) / .2);
    g.style.opacity = String(o * (i === 0 ? smooth((p - START + .03) / .05) : 1));
    g.style.transform = `${mobile ? '' : 'translateY(-50%) '}translateY(${(-d * 40).toFixed(1)}px)`;
    g.inert = o < .5;
  });
  apps.forEach((a, i) => {
    let d = Math.max(0, k) - i - .5; if (i === N - 1) d = Math.min(d, 0); const o = i === 0 && p < START ? 1 : smooth(1 - (Math.abs(d) - .32) / .18);
    a.style.opacity = String(o); a.style.transform = `translateY(${(-d * 24).toFixed(1)}px) scale(${(.96 + o * .04).toFixed(3)})`;
  });
  rail.forEach((r, i) => r.classList.toggle('is-on', p >= START && Math.floor(k) === i));
  const fin = smooth((p - .86) / .08);
  end.style.opacity = String(fin); end.classList.toggle('is-on', fin > .6); end.inert = fin < .6;
  tx += (mx - tx) * (1 - Math.exp(-dt * 4)); ty += (my - ty) * (1 - Math.exp(-dt * 4));
  const bob = Math.sin(now * 1.1) * 6;
  phone.style.transform = `perspective(1200px) translateY(${((1 - enter) * 120 + bob - fin * (mobile ? 0 : 20)).toFixed(1)}px) rotateY(${(tx * 10).toFixed(2)}deg) rotateX(${(-ty * 6).toFixed(2)}deg) rotateZ(${((1 - enter) * -6 + Math.sin(now * .7) * .6).toFixed(2)}deg) scale(${(1 - fin * .06).toFixed(3)})`;
  phone.style.opacity = String(enter);
  raf = requestAnimationFrame(frame);
}
addEventListener('pointermove', e => { mx = e.clientX / innerWidth - .5; my = e.clientY / innerHeight - .5; }, { passive: true });
addEventListener('resize', measure, { passive: true });
new IntersectionObserver(e => { active = e[0].isIntersecting; if (active) measure(); }, { rootMargin: '20% 0px' }).observe(section);
document.addEventListener('visibilitychange', () => { last = 0; run(); });
end.inert = true; measure();
})();
