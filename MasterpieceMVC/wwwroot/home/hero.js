/* Opening hero: the baby sits, waves, follows the pointer, and crawls off the free side of the screen.
   The crawl belongs to the scroll: every place on the page has its own pose, so he stops when you stop and goes back when you scroll back.
   baby-rig.js draws the jointed figure; this file decides how it moves. */
(() => {
'use strict';
const section = document.querySelector('.hero-scroll'); if (!section) return;
const $ = s => section.querySelector(s);
const stage = $('.hero-sticky'), character = $('.hero-character-position'), depth = $('.hero-character-depth'), hit = $('.baby-hit-area');
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const clamp = (v, a = 0, b = 1) => Math.max(a, Math.min(b, v)), ramp = (a, b, v) => { v = clamp((v - a) / (b - a)); return v * v * (3 - 2 * v); };
const still = () => section.classList.add('is-still');
reduced.addEventListener('change', () => location.reload());
if (reduced.matches || !window.RafiqBaby) { still(); window.RafiqHeroReady = true; return; }

const { Figure, STRIDE, VIEW } = window.RafiqBaby;
const rest = new Figure($('.hero-rest'), 'rest', depth.dataset.rig), sit = new Figure($('.hero-sit'), 'sit', depth.dataset.rig), crawl = new Figure($('.hero-crawl'), 'crawl', depth.dataset.rig);
// Springs give the head and body weight: they start late, overshoot a little and settle.
const spring = (k, c) => ({ x: 0, v: 0, to(t, dt) { this.v += (k * (t - this.x) - c * this.v) * dt; return this.x += this.v * dt; } });
const turn = spring(40, 10), nod = spring(40, 10), roll = spring(34, 9), hair = spring(150, 9), eyeX = spring(260, 30), eyeY = spring(260, 30), arm = spring(48, 11);
const PACE = 1.8;                                     // floor covered by one crawling step, compared with the reach of his hands
const LOW = -.95;                                     // where the waving arm starts and ends

let top = 0, distance = 1, exit = 1, unit = .5, x = 0, v = 0, k = 0, gait = 0, dir = 1, u = 0, phase = 0, side = 1, at = scrollY;   // k: 0 sitting, 1 crawling; u: 1 while waving
let now = 0, last = 0, raf = 0, active = true, ready = false;
let waitAt = 5, hop = 0;
let pointer = null, pointerAt = -9, glance = { x: 0, y: 0, until: 0 }, wave = 1e9, laugh = -9, blinkAt = 2.2, tilt = 0, tiltAt = 0;
arm.x = LOW;

function measure() {
  top = section.getBoundingClientRect().top + scrollY; distance = Math.max(1, section.offsetHeight - stage.offsetHeight);
  const box = character.offsetWidth, left = parseFloat(getComputedStyle(character).left) || stage.clientWidth / 2;
  side = left < stage.clientWidth * .45 ? -1 : left > stage.clientWidth * .55 ? 1 : document.documentElement.lang === 'ar' ? -1 : 1; dir = side;
  exit = side * ((side > 0 ? stage.clientWidth - left : left) + box * .52); unit = sit.canvas.clientHeight / (VIEW[3] - VIEW[1]); rest.resize(); sit.resize(); crawl.resize(); run();
}

function frame(t) {
  raf = 0; if (!active || document.hidden || !ready) { last = 0; return; }
  const gap = last ? Math.min(.2, (t - last) / 1000) : .016, dt = Math.min(.034, gap); last = t; now += dt;

  // ---- the scroll says where he is and how far his hands have stepped (at: the scroll, with the jumps of a mouse wheel rounded off) ----
  at += (scrollY - at) * (1 - Math.exp(-gap * 14)); if (Math.abs(scrollY - at) < .6 || Math.abs(scrollY - at) > innerHeight * 2) at = scrollY;
  const p = clamp((at - top) / (distance * .94)), away = p > .004;
  k = clamp(p / .13);
  const go = clamp((p - .07) / .77), before = x; x = exit * (go < .1 ? go * go * 5 : go - .05) / .95;
  v = (x - before) / dt;
  phase = Math.abs(x) / (STRIDE * unit * PACE);
  gait = ramp(.07, .15, p) * 1.2;

  // ---- what he looks at: eyes first, then the head ----
  if (now > glance.until) { const look = Math.random() < .55; glance = { x: look ? Math.random() * 1.6 - .8 : 0, y: look ? Math.random() * .7 - .3 : 0, until: now + 1.3 + Math.random() * 2.4 }; }
  if (now > tiltAt) { tilt = (Math.random() * 2 - 1) * .045; tiltAt = now + 2.5 + Math.random() * 3; }
  let lx = now < 2.6 ? 0 : glance.x, ly = now < 2.6 ? 0 : glance.y;
  if (pointer && now - pointerAt < 4) {
    const r = character.getBoundingClientRect();
    lx = clamp((pointer.x - r.left - r.width * .5) / (innerWidth * .32), -1, 1); ly = clamp((pointer.y - r.top - r.height * .35) / (innerHeight * .48), -1, 1);
  }
  // Nobody is moving the mouse: he looks right at us, waiting. Now and then he peeks down at the buttons,
  // then bounces on the spot as if to say "come on!".
  const idle = !away && u < .05 && (!pointer || now - pointerAt > 2.5) && now > 3.2;
  hop = 0;
  if (idle) {
    lx = 0; ly = -.08; const c = now - waitAt;
    if (c > 0 && c < .9) { ly = .38; lx = 0; }
    else if (c >= 1.1 && c < 2.3) { const e = Math.sin(Math.PI * (c - 1.1) / 1.2); hop = Math.abs(Math.sin((c - 1.1) * Math.PI * 2.5)) * e; }
    else if (c >= 2.6) waitAt = now + 3.2 + Math.random() * 2.2;
  } else if (now > waitAt - 1) waitAt = now + 2.5;
  if (gait > .3) { lx = dir * .7; ly = .1; }
  const g = Math.sin(phase * 2 * Math.PI), bob = Math.cos(phase * 4 * Math.PI);
  const j = now - laugh, joy = j < 1.5 ? Math.sin(Math.PI * Math.min(1, j / 1.5)) ** .6 : 0;
  eyeX.to(lx * 10, dt); eyeY.to(ly * 6, dt); turn.to(lx, dt); nod.to(ly, dt);
  roll.to(tilt * (1 - gait) + lx * .06 - gait * g * .055 + joy * Math.sin(j * 9) * .07, dt);
  hair.to(-roll.v * .9 - turn.v * .12 - clamp(v / (STRIDE * unit), -4, 4) * .1 + joy * Math.sin(j * 20) * .5, dt);

  // ---- blinking, now and then twice ----
  let blink = 0; const b = now - blinkAt;
  if (b > 0) blink = b < .06 ? b / .06 : b < .1 ? 1 : b < .2 ? 1 - (b - .1) / .1 : 0;
  if (b > .3) blinkAt = now + (Math.random() < .2 ? .06 : 2.2 + Math.random() * 3.4);
  blink = Math.max(blink, joy > .55 ? ramp(.55, .85, joy) * .97 : 0);

  // ---- waving: the arm comes up, the hand swings, the arm goes down ----
  const w = now - wave, up = w > 0 && w < 2.9 && !away, hi = up ? ramp(.45, .8, w) * (1 - ramp(2.5, 2.9, w)) : 0;
  u = Math.min(clamp(u + (up && w < 2.75 ? 1 : -1) * dt / .34), 1 - clamp(p / .05)); arm.to(up && w < 2.55 && w > .08 ? -.16 : LOW, dt);
  const breath = .5 + .5 * Math.sin(now * 1.75), change = Math.sin(Math.PI * k);
  const hx = turn.x * 9, hy = nod.x * 7;                // the whole head shifts a little toward what he sees
  const s = {
    roll: roll.x, gazeX: eyeX.x, gazeY: eyeY.x, blink, hair: clamp(hair.x, -1.6, 1.6), breath, laugh: Math.max(joy, hi * .45, hop * .6),
     bodyX: 0, bodyY: 0, bodyRoll: joy * Math.sin(j * 9 + 1) * .018, squash: joy * Math.sin(j * 17) * .012 + change * .045 - hop * .025,
    arm: arm.x + hi * Math.sin(w * 11.5) * .17, hand: -clamp(arm.v * .06, -.25, .25) + hi * Math.sin(w * 11.5 - .8) * .16, phase, gait, dir
  };
  // Changing pose: both figures bring the head to the same spot, so only the body changes under it.
  const seated = 1 - ramp(.5, .72, k), showCrawl = ramp(.26, .5, k), showSit = ramp(.2, .6, u), showRest = seated * (1 - ramp(.6, .95, u));
  rest.canvas.style.opacity = showRest;
  if (showRest > 0) rest.draw({ ...s, headX: hx - 13 * u, headY: hy - 25 * u - hop * 9, bodyY: -hop * 5 });
  sit.canvas.style.opacity = showSit; crawl.canvas.style.opacity = showCrawl;
  if (showSit > 0) sit.draw({ ...s, headX: hx + 13 * (1 - u), headY: hy + 25 * (1 - u) });
  if (showCrawl > 0) crawl.draw({ ...s, headX: hx - gait * g * 7, headY: hy + gait * bob * 5, bodyX: gait * g * 9, bodyY: gait * bob * 6, bodyRoll: gait * g * .022 });

  section.classList.toggle('is-crawling', k > .6);
  character.style.transform = `translate(-50%,-50%) translate3d(${x.toFixed(2)}px,${(ramp(.05, .5, p) * innerHeight * (innerWidth <= 860 ? .02 : .055)).toFixed(2)}px,0)`;
  raf = requestAnimationFrame(frame);
}
const run = () => { if (!raf) raf = requestAnimationFrame(frame); };

stage.addEventListener('pointermove', e => { if (e.pointerType === 'mouse') { pointer = { x: e.clientX, y: e.clientY }; pointerAt = now; } }, { passive: true });
stage.addEventListener('pointerleave', () => { pointer = null; });
hit.addEventListener('click', () => { if (now - wave > 3 && Math.random() < .5) wave = now; else laugh = now; });

addEventListener('resize', measure, { passive: true });
new MutationObserver(() => requestAnimationFrame(measure)).observe(document.documentElement, { attributes: true, attributeFilter: ['lang', 'dir'] });
document.addEventListener('visibilitychange', () => { last = 0; if (!document.hidden) run(); });
new IntersectionObserver(e => { active = e[0].isIntersecting; section.classList.toggle('is-active', active); if (active) run(); }).observe(section);
Promise.all([rest.load(), sit.load(), crawl.load()]).then(() => { ready = true; measure(); window.RafiqHeroReady = true; dispatchEvent(new Event('rafiq:hero-ready')); }).catch(() => { still(); dispatchEvent(new Event('rafiq:hero-ready')); });
// He waves once the opening screen has gone.
(window.RafiqLoader ? RafiqLoader.done : Promise.resolve()).then(() => { wave = now + .35; });
window.RafiqHero = { state: () => ({ x, k, v, gait, now, u, arm: arm.x }) };
})();
