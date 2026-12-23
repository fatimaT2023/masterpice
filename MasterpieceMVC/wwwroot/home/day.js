/* A day with RAFIQ: scrolling moves the sun across the room and into night. Three moments appear on the way,
   and at night the baby from the top of the page comes back, sleepy. */
(() => {
'use strict';
const section = document.querySelector('#parents.dy-story'); if (!section) return;
const $ = s => section.querySelector(s);
const stage = $('.dy-stage'), head = $('.dy-head'), warm = $('.dy-warm'), night = $('.dy-night'), stars = $('.dy-stars'), orb = $('.dy-orb'), end = $('.dy-end'), babyBox = $('.dy-baby');
const moments = [...section.querySelectorAll('.dy-moment')];
const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
const clamp = (n, a = 0, b = 1) => Math.max(a, Math.min(b, n)), smooth = n => { n = clamp(n); return n * n * (3 - 2 * n); };
const band = (p, a, b, f = .05) => smooth((p - a) / f) * (1 - smooth((p - b) / f));
for (let i = 0; i < 34; i++) {                                         // the same stars every time
  const s = document.createElement('i'), r = Math.sin(i * 91.7) * 43758.5, q = r - Math.floor(r), r2 = Math.sin(i * 37.1) * 9137.3, q2 = r2 - Math.floor(r2);
  s.style.cssText = `left:${(q * 96 + 2).toFixed(1)}%;top:${(q2 * 92 + 4).toFixed(1)}%;animation-delay:${(-q * 3).toFixed(2)}s;transform:scale(${(.5 + q2).toFixed(2)})`;
  stars.append(s);
}
if (reduced) { end.inert = false; return; }
let raf = 0, active = false, last = 0, now = 0, fig = null, dist = 1, blinkAt = 3;
function frame(t) {
  raf = 0; if (!active || document.hidden) { last = 0; return; }
  const dt = last ? Math.min(.05, (t - last) / 1000) : .016; last = t; now += dt;
  dist = Math.max(1, section.offsetHeight - stage.offsetHeight);
  const p = -section.getBoundingClientRect().top / dist;
  const arrive = smooth((p + .2) / .25), n = smooth((p - .56) / .12) * (1 - smooth((p - .9) / .1));   // morning comes back as you leave, into the same blue room
  warm.style.opacity = String(arrive * (1 - smooth((p - .3) / .12)) * .95);
  night.style.opacity = String(n);
  stars.style.opacity = String(smooth((p - .62) / .1));
  section.style.setProperty('--n', n.toFixed(3)); section.classList.toggle('is-night', n > .5);
  // the sun rises on the left, crosses the sky, and comes back as the moon
  const W = stage.clientWidth, H = stage.clientHeight, ar = document.documentElement.lang === 'ar';
  const day = clamp((p + .05) / .6), ox = (ar ? 1 - (.12 + day * .76) : .12 + day * .76) * W, sky = head.offsetTop + head.offsetHeight + 46,   // the sun stays below the heading
    oy = Math.max(sky, (.42 - Math.sin(day * Math.PI) * .2) * H) + (1 - arrive) * 80;
  const small = W <= 800, moonX = (ar ? (small ? .14 : .2) : (small ? .86 : .8)) * W, ux = ox + (moonX - ox) * n, uy = oy + ((small ? .33 : .24) * H - oy) * n;
  orb.style.transform = `translate(${ux.toFixed(1)}px,${uy.toFixed(1)}px) scale(${(.7 + .3 * arrive).toFixed(2)})`;
  orb.style.opacity = String(arrive * (1 - n * .0));
  const show = [band(p, .04, .26), band(p, .3, .52), band(p, .64, 1.2)];
  moments.forEach((m, i) => {
    const o = show[i]; m.style.opacity = String(o); m.classList.toggle('is-on', o > .6); m.inert = o < .6;
    const card = m.querySelector('.dy-card'), lift = (1 - o) * 26;
    if (card) card.style.translate = `0 ${lift.toFixed(1)}px`;
  });
  const photo = $('.dy-photo');
  if (photo) { const o = show[1]; photo.style.translate = `0 ${((1 - o) * -90).toFixed(1)}px`; photo.style.rotate = `${((1 - o) * (ar ? 14 : -14) + Math.sin(now * .9) * 1.2).toFixed(2)}deg`; }
  const fin = smooth((p - .84) / .06); end.style.opacity = String(fin); end.classList.toggle('is-on', fin > .6); end.inert = fin < .6;
  if (fig && show[2] > .01) {
    // sleepy: eyes half closed; every few seconds they close, the head drops a little, then he stirs
    const c = (now % 6.5) / 6.5, doze = c < .55 ? smooth((c - .2) / .3) : 1 - smooth((c - .75) / .12);
    let blink = .5 + doze * .5; const b = now - blinkAt;
    if (doze < .3 && b > 0) blink = Math.max(blink, b < .1 ? 1 : 0); if (b > 4) blinkAt = now + 2 + (now * 7 % 3);
    const breath = .5 + .5 * Math.sin(now * 1.3);
    fig.draw({ roll: (ar ? -1 : 1) * (.06 + doze * .12), gazeX: 0, gazeY: 2 + doze * 2, blink, hair: Math.sin(now * .8) * .2, breath, laugh: 0,
      bodyX: 0, bodyY: doze * 3, bodyRoll: 0, squash: doze * .01, arm: -.95, hand: 0, phase: 0, gait: 0, dir: 1, headX: (ar ? -1 : 1) * doze * 6, headY: doze * 10 });
  }
  raf = requestAnimationFrame(frame);
}
const run = () => { if (!raf && active) raf = requestAnimationFrame(frame); };
new IntersectionObserver(e => { active = e[0].isIntersecting; run(); }, { rootMargin: '10% 0px' }).observe(section);
document.addEventListener('visibilitychange', () => { last = 0; run(); });
addEventListener('resize', () => fig && fig.resize(), { passive: true });
end.inert = true;
if (window.RafiqBaby) {
  const f = new window.RafiqBaby.Figure(babyBox.querySelector('canvas'), 'rest', '/home/assets/hero/rig/');
  f.load().then(() => { f.resize(); fig = f; }).catch(() => babyBox.classList.add('is-still'));
} else babyBox.classList.add('is-still');
})();
