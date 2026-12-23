/* Baby of the login and forgot-password pages: the live jointed figure from the home page (baby-rig.js).
   login.js / forgot-password.js keep the form logic and write the state on #baby (idle, watching, cover-eyes, peek, success);
   this file only decides how the baby reacts to it:
   waves hello, follows the pointer, looks at the email box, covers his eyes with his hands while the password
   is typed, lifts one hand when it is shown, shakes his head when the server sent an error, and laughs on sign-in. */
(() => {
'use strict';
const host = document.getElementById('baby'); if (!host) return;
const clamp = (v, a = 0, b = 1) => Math.max(a, Math.min(b, v)), ramp = (a, b, v) => { v = clamp((v - a) / (b - a)); return v * v * (3 - 2 * v); };
// ---------- hands over the eyes ----------
const calm = matchMedia('(prefers-reduced-motion: reduce)'), arms = [...host.querySelectorAll('.lg-arms')];
let pose = 'idle', poseTimer = 0, poseAt = 0;
const show = p => { pose = p; poseAt = performance.now(); arms.forEach(i => i.classList.toggle('is-on', i.dataset.pose === p)); host.dataset.pose = p; };
function hands() {
  clearTimeout(poseTimer);
  const next = { 'cover-eyes': 'cover', peek: 'peek' }[host.dataset.state] || 'idle';
  if (next === pose) return;
  if (calm.matches || (pose !== 'idle' && pose !== 'raising' && next !== 'idle')) return show(next);
  // Between hands down and hands up he passes through "hands on the cheeks".
  if (pose !== 'raising') show('raising');
  poseTimer = setTimeout(() => show(next), 210);
}
Promise.all(arms.map(i => i.decode())).then(() => { new MutationObserver(hands).observe(host, { attributes: true, attributeFilter: ['data-state'] }); hands(); }).catch(() => {});

if (matchMedia('(prefers-reduced-motion: reduce)').matches || !window.RafiqBaby) { host.classList.add('is-still'); return; }

const { Figure } = window.RafiqBaby, rig = '/home/assets/hero/rig/';
const rest = new Figure(host.querySelector('.lg-rest'), 'rest', rig), sit = new Figure(host.querySelector('.lg-sit'), 'sit', rig);
const spring = (k, c) => ({ x: 0, v: 0, to(t, dt) { this.v += (k * (t - this.x) - c * this.v) * dt; return this.x += this.v * dt; } });
const turn = spring(40, 10), nod = spring(40, 10), roll = spring(34, 9), hair = spring(150, 9), eyeX = spring(260, 30), eyeY = spring(260, 30), arm = spring(48, 11), shut = spring(90, 16);
const LOW = -.95;
let now = 0, last = 0, raf = 0, ready = false;
let pointer = null, pointerAt = -9, wave = -9, laugh = -9, shake = -9, blinkAt = 1.6, u = 0;
// Cheeky moves while he waits: a little bounce, a dance, a sneaky look at the form, a shy hide-and-peek.
let trick = '', trickAt = -9, nextTrick = 4.5, lastTrick = '';
const TRICKS = { bounce: 1.7, dance: 2.8, sneak: 2.6, shy: 2.6, wave: 3 };
const side = () => document.documentElement.dir === 'rtl' || document.documentElement.lang === 'ar' ? -1 : 1;
const email = document.getElementById('email');

function look() {
  const r = host.getBoundingClientRect(), cx = r.left + r.width / 2, cy = r.top + r.height * .32;
  const st = host.dataset.state, el = st === 'watching' ? email : null;
  let p = null;
  if (el) { const f = el.getBoundingClientRect(); p = { x: f.left + Math.min(f.width * .4, 180), y: f.top + f.height / 2 }; }
  else if (pointer && now - pointerAt < 3) p = pointer;
  if (!p) return { lx: Math.sin(now * .35) * .12, ly: -.05 };
  return { lx: clamp((p.x - cx) / (innerWidth * .4), -1, 1), ly: clamp((p.y - cy) / (innerHeight * .5), -.6, 1) };
}

function frame(t) {
  raf = 0; if (!ready) return;
  const dt = last ? Math.min(.05, (t - last) / 1000) : .016; last = t; now += dt;
  const st = host.dataset.state, closed = st === 'cover-eyes' || st === 'peek';   // the pictures take over
  let { lx, ly } = look();
  if (closed) { lx = 0; ly = 0; }                                       // faces forward, like the pictures
  // pick a trick when he is idle and nobody is moving the mouse
  if (st === 'idle' && !trick && now > nextTrick && now - pointerAt > 1.2 && now - wave > 3.2) {
    const names = Object.keys(TRICKS).filter(n => n !== lastTrick); trick = names[Math.random() * names.length | 0];
    lastTrick = trick; trickAt = now; if (trick === 'wave') wave = now;
  }
  if (trick && (st !== 'idle' || now - trickAt > TRICKS[trick])) { trick = ''; nextTrick = now + 4 + Math.random() * 4; }
  const tk = now - trickAt, tEnv = trick ? ramp(0, .3, tk) * (1 - ramp(TRICKS[trick] - .35, TRICKS[trick], tk)) : 0;
  let tY = 0, tSquash = 0, tRoll = 0, tBody = 0, tLaugh = 0, tLid = 0;
  if (trick === 'bounce') { const h = Math.abs(Math.sin(tk * Math.PI * 3 / 1.5)) * tEnv; tY = -h * 8; tSquash = (h < .25 ? .025 : -.02) * tEnv; tLaugh = .85 * tEnv; }
  if (trick === 'dance') { const b = Math.sin(tk * 6.5); tRoll = b * .13 * tEnv; tBody = b * .035 * tEnv; tY = -Math.abs(Math.cos(tk * 6.5)) * 3 * tEnv; lx = lx * (1 - tEnv) + b * .45 * tEnv; tLaugh = .7 * tEnv; tLid = .5 * tEnv; }
  if (trick === 'sneak') { const away = tEnv * (1 - ramp(1.5, 1.75, tk)); lx = lx * (1 - away) + side() * .95 * away; ly = ly * (1 - away) + .15 * away; tLid = .38 * away; tLaugh = ramp(1.6, 1.9, tk) * tEnv * .9; }
  if (trick === 'shy') { const hide = tEnv * (1 - ramp(1.4, 1.65, tk)); lx = lx * (1 - hide) - side() * .7 * hide; ly = ly * (1 - hide) + .6 * hide; tLid = .85 * hide; tRoll = -side() * .06 * hide; tLaugh = Math.max(.3 * hide, ramp(1.45, 1.75, tk) * tEnv); }
  const k = now - shake, no = k > 0 && k < 1.3 ? Math.sin(k * 15) * (1 - k / 1.3) : 0;   // head shake on a wrong password
  eyeX.to(lx * 10, dt); eyeY.to(ly * 6, dt); turn.to(lx + no * .9, dt); nod.to(ly, dt);
  if (st === 'success' && now - laugh > 1.6) laugh = now;
  const j = now - laugh, joy = j < 1.6 ? Math.sin(Math.PI * Math.min(1, j / 1.6)) ** .6 : 0;
  roll.to(lx * .06 + no * .1 + joy * Math.sin(j * 9) * .07 + tRoll, dt);
  hair.to(-roll.v * .9 - turn.v * .12 + joy * Math.sin(j * 20) * .5 + (trick === 'bounce' ? tY * .06 : 0), dt);
  let blink = 0; const b = now - blinkAt;
  if (b > 0) blink = b < .06 ? b / .06 : b < .1 ? 1 : b < .2 ? 1 - (b - .1) / .1 : 0;
  if (b > .3) blinkAt = now + (Math.random() < .2 ? .06 : 2.2 + Math.random() * 3.4);
  shut.to(closed ? 0 : tLid, dt);
  blink = Math.max(blink, clamp(shut.x), joy > .55 ? ramp(.55, .85, joy) * .97 : 0);
  const w = now - wave, up = w > 0 && w < 2.9 && !closed, hi = up ? ramp(.45, .8, w) * (1 - ramp(2.5, 2.9, w)) : 0;
  u = clamp(u + (up && w < 2.75 ? 1 : -1) * dt / .34); arm.to(up && w < 2.55 && w > .08 ? -.16 : LOW, dt);
  const s = {
    roll: roll.x, gazeX: eyeX.x, gazeY: eyeY.x, blink, hair: clamp(hair.x, -1.6, 1.6), breath: .5 + .5 * Math.sin(now * 1.75),
    laugh: Math.max(joy, hi * .45, closed ? .8 : 0, tLaugh), bodyX: 0, bodyY: tY, bodyRoll: joy * Math.sin(j * 9 + 1) * .018 + tBody, squash: joy * Math.sin(j * 17) * .012 + tSquash,
    arm: arm.x + hi * Math.sin(w * 11.5) * .17, hand: -clamp(arm.v * .06, -.25, .25) + hi * Math.sin(w * 11.5 - .8) * .16, phase: 0, gait: 0, dir: 1
  };
  if (pose !== 'idle' && t - poseAt > 250) { raf = requestAnimationFrame(frame); return; }   // hidden behind the pictures
  const hx = turn.x * 9, hy = nod.x * 7, showSit = ramp(.2, .6, u), showRest = 1 - ramp(.6, .95, u);
  rest.canvas.style.opacity = showRest; sit.canvas.style.opacity = showSit;
  if (showRest > 0) rest.draw({ ...s, headX: hx - 13 * u, headY: hy - 25 * u });
  if (showSit > 0) sit.draw({ ...s, headX: hx + 13 * (1 - u), headY: hy + 25 * (1 - u) });
  raf = requestAnimationFrame(frame);
}
const run = () => { if (!raf) raf = requestAnimationFrame(frame); };

addEventListener('pointermove', e => { if (e.pointerType === 'mouse') { pointer = { x: e.clientX, y: e.clientY }; pointerAt = now; } }, { passive: true });
host.addEventListener('click', () => { if (now - wave > 3.2 && Math.random() < .5) wave = now; else laugh = now; });
document.addEventListener('visibilitychange', () => { last = 0; if (!document.hidden) run(); });
addEventListener('resize', () => { rest.resize(); sit.resize(); }, { passive: true });
// The server sent the page back with an error (wrong password, no account...): he shakes his head once.
const hadError = [...document.querySelectorAll('.field-error, #formStatus')].some(e => e.textContent.trim());
Promise.all([rest.load(), sit.load()]).then(() => {
  rest.resize(); sit.resize(); ready = true; run();
  if (hadError) setTimeout(() => { shake = now; }, 450); else setTimeout(() => { wave = now; }, 500);
}).catch(() => host.classList.add('is-still'));
})();
