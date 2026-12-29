/* Contact page baby: waves hello, follows the pointer with his eyes, looks at the box you are typing in,
   and laughs when a request is sent. Uses the same jointed figure as the home hero (baby-rig.js). */
(() => {
'use strict';
const box = document.querySelector('.ct-baby'); if (!box) return;
const figBox = box.querySelector('.ct-figure'), bubble = box.querySelector('.ct-bubble');
const clamp = (v, a = 0, b = 1) => Math.max(a, Math.min(b, v)), ramp = (a, b, v) => { v = clamp((v - a) / (b - a)); return v * v * (3 - 2 * v); };
const say = (on) => bubble.classList.toggle('is-on', on);
if (matchMedia('(prefers-reduced-motion: reduce)').matches || !window.RafiqBaby) { box.classList.add('is-still'); setTimeout(() => say(true), 400); return; }

const { Figure } = window.RafiqBaby, rig = '/home/assets/hero/rig/';
const rest = new Figure(box.querySelector('.ct-rest'), 'rest', rig), sit = new Figure(box.querySelector('.ct-sit'), 'sit', rig);
const spring = (k, c) => ({ x: 0, v: 0, to(t, dt) { this.v += (k * (t - this.x) - c * this.v) * dt; return this.x += this.v * dt; } });
const turn = spring(40, 10), nod = spring(40, 10), roll = spring(34, 9), hair = spring(150, 9), eyeX = spring(260, 30), eyeY = spring(260, 30), arm = spring(48, 11);
const LOW = -.95;
let now = 0, last = 0, raf = 0, ready = false, visible = true;
let pointer = null, pointerAt = -9, focusEl = null, wave = -9, laugh = -9, blinkAt = 1.6, u = 0;

function target() {
  const r = figBox.getBoundingClientRect(), cx = r.left + r.width / 2, cy = r.top + r.height * .32;
  let p = null;
  if (focusEl) { const f = focusEl.getBoundingClientRect(); p = { x: f.left + Math.min(f.width / 2, 160), y: f.top + f.height / 2 }; }
  else if (pointer && now - pointerAt < 3) p = pointer;
  if (!p) return { lx: Math.sin(now * .35) * .12, ly: -.05 };
  return { lx: clamp((p.x - cx) / (innerWidth * .45), -1, 1), ly: clamp((p.y - cy) / (innerHeight * .5), -.6, 1) };
}

function frame(t) {
  raf = 0; if (!ready || !visible) return;
  const dt = last ? Math.min(.05, (t - last) / 1000) : .016; last = t; now += dt;
  const { lx, ly } = target();
  eyeX.to(lx * 10, dt); eyeY.to(ly * 6, dt); turn.to(lx, dt); nod.to(ly, dt);
  const j = now - laugh, joy = j < 1.6 ? Math.sin(Math.PI * Math.min(1, j / 1.6)) ** .6 : 0;
  roll.to(lx * .06 + joy * Math.sin(j * 9) * .07, dt);
  hair.to(-roll.v * .9 - turn.v * .12 + joy * Math.sin(j * 20) * .5, dt);
  let blink = 0; const b = now - blinkAt;
  if (b > 0) blink = b < .06 ? b / .06 : b < .1 ? 1 : b < .2 ? 1 - (b - .1) / .1 : 0;
  if (b > .3) blinkAt = now + (Math.random() < .2 ? .06 : 2.2 + Math.random() * 3.4);
  blink = Math.max(blink, joy > .55 ? ramp(.55, .85, joy) * .97 : 0);
  const w = now - wave, up = w > 0 && w < 2.9, hi = up ? ramp(.45, .8, w) * (1 - ramp(2.5, 2.9, w)) : 0;
  u = clamp(u + (up && w < 2.75 ? 1 : -1) * dt / .34); arm.to(up && w < 2.55 && w > .08 ? -.16 : LOW, dt);
  const s = {
    roll: roll.x, gazeX: eyeX.x, gazeY: eyeY.x, blink, hair: clamp(hair.x, -1.6, 1.6), breath: .5 + .5 * Math.sin(now * 1.75), laugh: Math.max(joy, hi * .45),
    bodyX: 0, bodyY: 0, bodyRoll: joy * Math.sin(j * 9 + 1) * .018, squash: joy * Math.sin(j * 17) * .012,
    arm: arm.x + hi * Math.sin(w * 11.5) * .17, hand: -clamp(arm.v * .06, -.25, .25) + hi * Math.sin(w * 11.5 - .8) * .16, phase: 0, gait: 0, dir: 1
  };
  const hx = turn.x * 9, hy = nod.x * 7, showSit = ramp(.2, .6, u), showRest = 1 - ramp(.6, .95, u);
  rest.canvas.style.opacity = showRest; sit.canvas.style.opacity = showSit;
  if (showRest > 0) rest.draw({ ...s, headX: hx - 13 * u, headY: hy - 25 * u });
  if (showSit > 0) sit.draw({ ...s, headX: hx + 13 * (1 - u), headY: hy + 25 * (1 - u) });
  raf = requestAnimationFrame(frame);
}
const run = () => { if (!raf) raf = requestAnimationFrame(frame); };
const hello = () => { if (now - wave > 3.2) { wave = now + .1; say(true); setTimeout(() => say(false), 3600); } };

addEventListener('pointermove', e => { if (e.pointerType === 'mouse') { pointer = { x: e.clientX, y: e.clientY }; pointerAt = now; } }, { passive: true });
document.addEventListener('focusin', e => { if (e.target.matches('input,textarea,select')) focusEl = e.target; });
document.addEventListener('focusout', () => { focusEl = null; });
figBox.addEventListener('click', () => { if (Math.random() < .5) hello(); else laugh = now; });
// A request was saved: the status line changes, and he is happy about it.
const feedback = document.getElementById('supportFeedback');
if (feedback) new MutationObserver(() => { if (feedback.textContent.trim()) laugh = now; }).observe(feedback, { childList: true, characterData: true, subtree: true });

new IntersectionObserver(e => { visible = e[0].isIntersecting; last = 0; run(); if (visible && ready) setTimeout(hello, 500); }).observe(box);
document.addEventListener('visibilitychange', () => { last = 0; if (!document.hidden) run(); });
addEventListener('resize', () => { rest.resize(); sit.resize(); }, { passive: true });
Promise.all([rest.load(), sit.load()]).then(() => { rest.resize(); sit.resize(); ready = true; run(); setTimeout(hello, 500); })
  .catch(() => { box.classList.add('is-still'); say(true); });
})();
