/* Growth journey. The hero baby left on one side; here he comes back in from the other side,
   crawls across the floor (the same jointed figure as the hero, baby-rig.js), stands up,
   and grows a little older at each step of the scroll. */
(() => {
'use strict';
const section = document.querySelector('.growth-story'); if (!section) return;
const $ = s => section.querySelector(s), $$ = s => [...section.querySelectorAll(s)];
const stage = $('.growth-stage'), track = $('.character-track'), gait = $('.growth-gait'), burst = $('.growth-burst');
const ages = $$('.growth-age'), images = ages.map(a => a.querySelector('img:not(.growth-crawl-alternate)')), alternate = $('.growth-crawl-alternate');
const copies = $$('.growth-copy'), buttons = $$('[data-growth-stop]'), entryCopy = $('.growth-entry-copy');
const line = $('.growth-timeline-line>span'), count = document.getElementById('growthCount'), shadow = $('.growth-floor-shadow');
const prints = $('.growth-prints'), ink = prints.getContext('2d'), marks = [], lastU = {};
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const clamp = (n, a = 0, b = 1) => Math.max(a, Math.min(b, n)), lerp = (a, b, t) => a + (b - a) * t;
const smooth = n => { n = clamp(n); return n * n * (3 - 2 * n); };

// The story along the scroll (0 = section reaches the top, 1 = section ends).
const CRAWL_END = .24;                       // he has crawled in and stops near the middle
const GROW = [.33, .50, .64, .78, .91];       // where he grows into the next age (each takes WIDTH)
const WIDTH = .07;
const stops = [.18, .40, .55, .69, .83, .97];
const ready = new Array(6).fill(false);

let top = 0, distance = 1, W = innerWidth, raf = 0, active = false, now = 0, last = 0, current = -1;
let x = -.32, v = 0, phase = 0, walk = 0, rigGait = 0, dir = 1, blinkAt = 1.5;
let rig = null, unit = .5;
const RB = window.RafiqBaby;

function measure() {
  top = section.getBoundingClientRect().top + scrollY; distance = Math.max(1, section.offsetHeight - stage.offsetHeight); W = stage.clientWidth;
  if (rig) { rig.resize(); unit = rig.canvas.clientHeight / (RB.VIEW[3] - RB.VIEW[1]); }
  if (prints.width !== Math.round(W * (devicePixelRatio || 1))) { prints.width = Math.round(W * (devicePixelRatio || 1)); prints.height = Math.round(stage.clientHeight * (devicePixelRatio || 1)); }
  schedule();
}
const schedule = () => { if (!raf && active && !document.hidden) raf = requestAnimationFrame(frame); };

function align(img) {
  try {
    const c = document.createElement('canvas'); c.width = 160; c.height = 200;
    const g = c.getContext('2d', { willReadFrequently: true }); g.drawImage(img, 0, 0, 160, 200); const d = g.getImageData(0, 0, 160, 200).data;
    let minX = 160, maxX = 0, minY = 200, maxY = 0;
    for (let y = 0; y < 200; y++) for (let xx = 0; xx < 160; xx++) if (d[(y * 160 + xx) * 4 + 3] > 100) { minX = Math.min(minX, xx); maxX = Math.max(maxX, xx); minY = Math.min(minY, y); maxY = Math.max(maxY, y); }
    const s = Math.min(.765 / ((maxY - minY) / 200), .84 / ((maxX - minX) / 160));
    img.style.transform = 'translate(' + ((1 - s) * 50) + '%,' + ((.85 - maxY / 200 * s) * 100) + '%) scale(' + s + ')';
  } catch { /* the drawn framing is a safe fallback */ }
}
async function load(i) {
  const img = images[i]; if (!img || img.dataset.requested) return; img.dataset.requested = 'true';
  if (img.dataset.src) { img.loading = 'eager'; img.src = img.dataset.src; }
  try { await img.decode(); align(img); ready[i] = true; schedule(); } catch { img.dataset.failed = 'true'; }
}

// Where he should be on the floor for this scroll point (0..1 of the screen width, left to right in English).
// First only his head comes round the edge of the screen; he looks at us, then crawls the rest of the way in.
const PEEK_IN = .035, PEEK_OUT = .10;
const peekX = () => W <= 600 ? .1 : .035;
function target(p) {
  const mobile = W <= 600, mid = mobile ? .5 : .56, far = mobile ? .56 : .66;
  if (p <= PEEK_IN) return lerp(-.32, peekX(), smooth(p / PEEK_IN));
  if (p <= PEEK_OUT) return peekX();
  if (p <= CRAWL_END) return lerp(peekX(), mid, smooth((p - PEEK_OUT) / (CRAWL_END - PEEK_OUT)));
  return lerp(mid, far, (p - CRAWL_END) / (1 - CRAWL_END));
}

function frame(t) {
  raf = 0; if (!active || document.hidden) { last = 0; return; }
  const dt = last ? Math.min(.034, (t - last) / 1000) : .016; last = t; now += dt;
  const ar = document.documentElement.lang === 'ar';
  const p = clamp((scrollY - top) / distance);

  // He follows the scroll, but at a baby's pace: never faster than a quick crawl.
  const goal = target(p), crawling = x < (W <= 600 ? .5 : .56) - .005 || p < CRAWL_END;
  const fastest = rig ? (RB.STRIDE * unit * 4.5) / W : 1.2;
  v += (clamp((goal - x) * 5, -fastest, fastest) - v) * (1 - Math.exp(-dt * 8));
  if (reduced.matches) { x = goal; v = 0; }
  const before = x; x += v * dt; if (Math.abs(goal - x) < .0004 && Math.abs(v) < .002) v = 0;
  const moved = Math.abs(x - before) * W;
  if (Math.abs(v) > .002) dir = Math.sign(v);

  // Which age is showing, and how far into growing up he is.
  let a = 0, b = 0, g = 0;
  for (let i = 0; i < GROW.length; i++) { if (p >= GROW[i] - WIDTH / 2) { a = i; b = i + 1; g = smooth((p - GROW[i] + WIDTH / 2) / WIDTH); } }
  if (g >= 1) { a = b; g = 0; }
  if (p > .12) { load(Math.min(5, b)); load(Math.min(5, b + 1)); }
  if (!ready[b] && b > 0) { g = 0; b = a; }
  if (a > 0 && !ready[a]) { const prev = ready.findLastIndex((ok, i) => ok && i < a); a = b = Math.max(0, prev); g = 0; }
  const shown = g > .5 ? b : a;

  // ---- the crawling baby (jointed figure) ----
  const crawlPhase = rig ? moved / (RB.STRIDE * unit) : moved / 120;
  if (a === 0) phase += crawlPhase;
  rigGait += (clamp(Math.abs(v) * W / (RB ? RB.STRIDE * unit * 1.8 : 200)) - rigGait) * (1 - Math.exp(-dt * 7));
  if (rig && (a === 0 || b === 0 || g > 0)) {
    const s1 = Math.sin(phase * 2 * Math.PI), bob = Math.cos(phase * 4 * Math.PI);
    let blink = 0; const bl = now - blinkAt; if (bl > 0) blink = bl < .06 ? bl / .06 : bl < .1 ? 1 : bl < .2 ? 1 - (bl - .1) / .1 : 0;
    if (bl > .3) blinkAt = now + 2.2 + Math.random() * 3;
    const d = dir;
    // Peeking: he stops with his head just in view, tilts it, looks straight at us and grins.
    const peek = smooth((p - PEEK_IN * .6) / .02) * (1 - smooth((p - PEEK_OUT + .01) / .02)) * clamp(1 - Math.abs(v) * 8);                                     // in Arabic the whole figure is mirrored, so his own forward stays the same
    rig.draw({ roll: -rigGait * s1 * .05 - peek * (.2 + Math.sin(now * 2.2) * .03), gazeX: d * 6 * (1 - peek) - peek * 4, gazeY: 1 - peek * 3, blink, hair: -rigGait * s1 * .4 + peek * Math.sin(now * 2.2) * .3, breath: .5 + .5 * Math.sin(now * 1.75), laugh: .3 + peek * .5,
      bodyX: rigGait * s1 * 9, bodyY: rigGait * bob * 6, bodyRoll: rigGait * s1 * .022, squash: 0, arm: -.95, hand: 0, phase, gait: rigGait, dir: d,
      headX: -rigGait * s1 * 7 + d * 6 * (1 - peek) + peek * 10, headY: rigGait * bob * 5 - peek * 6 });
    stamp(d, ar);
  } else alternate.style.opacity = '0';
  if (!rig) alternate.style.opacity = String(reduced.matches || a > 0 ? 0 : smooth((Math.sin(phase * Math.PI * 2) + .12) / .24));

  // ---- walking: a little bounce with every step once he is on his feet ----
  if (a > 0 || g > .5) walk += moved / 70;
  const step = reduced.matches || a === 0 && g < .5 ? 0 : Math.abs(Math.sin(walk * Math.PI)) * clamp(Math.abs(v) * 60);
  const sway = reduced.matches ? 0 : Math.sin(walk * Math.PI) * clamp(Math.abs(v) * 60) * .8;
  gait.style.transform = reduced.matches ? 'none' : `translateY(${(-step * 5).toFixed(2)}px) rotate(${sway.toFixed(2)}deg)`;

  // ---- growing: the old age fades up and away, the new one rises into place inside a soft glow ----
  ages.forEach((el, i) => {
    let o = 0, s = 1, y = 0;
    if (i === a && i === b) o = 1;
    else if (i === a) { o = 1 - smooth((g - .44) / .12); s = 1 + g * .07; }
    else if (i === b) { o = smooth((g - .44) / .12); s = .88 + .12 * smooth(g); y = (1 - smooth(g)) * 12; }
    el.style.opacity = String(o);
    el.style.transform = reduced.matches || o === 0 ? 'none' : `translateY(${y.toFixed(1)}px) scale(${s.toFixed(3)})`;
    el.setAttribute('aria-hidden', String(i !== shown));
  });
  burst.style.setProperty('--b', a !== b ? g.toFixed(3) : 0);
  shadow.style.transform = `scaleX(${a === 0 && g < .5 ? 1 : .62})`;

  // ---- words: they change with him ----
  // The words wait until he has crawled past where they sit.
  const textIn = smooth((p - .16) / .06) * smooth((x - (W <= 600 ? -1 : .47)) / .06);
  copies.forEach((copy, i) => {
    const o = (i === shown ? 1 : 0) * textIn, tw = a !== b ? Math.abs(g - .5) * 2 : 1;
    const op = o * (a !== b ? tw : 1);
    copy.style.opacity = String(op);
    copy.style.transform = reduced.matches ? 'none' : `translateY(${((1 - (a !== b ? tw : 1)) * (g < .5 ? -10 : 12)).toFixed(1)}px)`;
    copy.inert = i !== shown || op < .1; copy.setAttribute('aria-hidden', String(copy.inert)); copy.classList.toggle('is-current', !copy.inert);
  });
  entryCopy.style.opacity = String(1 - smooth((p - .08) / .07)); entryCopy.setAttribute('aria-hidden', String(p > .15));
  if (current !== shown) {
    current = shown; count.textContent = String(current + 1).padStart(2, '0') + ' / 06';
    buttons.forEach((bt, i) => i === current ? bt.setAttribute('aria-current', 'step') : bt.removeAttribute('aria-current'));
  }
  line.style.transform = `scaleY(${p.toFixed(4)})`;

  const px = ar ? (1 - x) * W : x * W;
  track.style.transform = `translate(-50%,-50%) translate3d(${px.toFixed(1)}px,0,0)`;
  track.dataset.progress = p.toFixed(4); track.dataset.age = String(shown);
  const settled = Math.abs(v) < .002 && Math.abs(goal - x) < .001 && !marks.length;
  if (!settled || now < 1 || a === 0) raf = requestAnimationFrame(frame);
}

// Soft white hand prints on the floor, the same as in the hero.
function stamp(d, ar) {
  const o = stage.getBoundingClientRect(), r = rig.canvas.getBoundingClientRect(), dpr = devicePixelRatio || 1;
  if (rigGait > .25) for (const n of ['armL', 'armR']) {
    const l = RB.LIMBS[n], q = (((phase + l.phase) % 1) + 1) % 1;
    if (lastU[n] !== undefined && lastU[n] < RB.SWING && q >= RB.SWING) {
      const X = l.shadow[0] + l.reach * rigGait * d, Y = l.shadow[1] - 6;
      const fx = (X - RB.VIEW[0]) / (RB.VIEW[2] - RB.VIEW[0]) * r.width;
      marks.push({ x: ar ? r.right - o.left - fx : r.left - o.left + fx, y: r.top - o.top + (Y - RB.VIEW[1]) / (RB.VIEW[3] - RB.VIEW[1]) * r.height, size: r.height / 1462 * 70, t: now });
    }
    lastU[n] = q;
  } else for (const n in lastU) delete lastU[n];
  ink.setTransform(dpr, 0, 0, dpr, 0, 0); ink.clearRect(0, 0, o.width, o.height);
  for (let i = marks.length - 1; i >= 0; i--) {
    const m = marks[i], age = now - m.t; if (age > 3) { marks.splice(i, 1); continue; }
    ink.save(); ink.translate(m.x, m.y); ink.scale(m.size / 60, m.size / 60 * .42);
    ink.globalAlpha = .85 * Math.min(1, age / .12) * (1 - age / 3); ink.fillStyle = '#fff'; ink.shadowColor = 'rgba(80,140,190,.35)'; ink.shadowBlur = 6;
    ink.beginPath(); ink.ellipse(0, 6, 22, 18, 0, 0, 7);
    for (const [fx, fy, fr] of [[-14, -16, 6], [-4, -22, 6.5], [7, -21, 6.5], [17, -14, 6], [-25, 2, 6]]) { ink.moveTo(fx + fr, fy); ink.ellipse(fx, fy, fr, fr * 1.25, 0, 0, 7); }
    ink.fill(); ink.restore();
  }
}

buttons.forEach((bt, i) => bt.addEventListener('click', () => scrollTo({ top: top + distance * stops[i], behavior: reduced.matches ? 'instant' : 'smooth' })));
addEventListener('scroll', schedule, { passive: true }); addEventListener('resize', measure, { passive: true });
new MutationObserver(() => { marks.length = 0; schedule(); }).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
document.addEventListener('visibilitychange', () => { last = 0; schedule(); });
new IntersectionObserver(e => { active = e[0].isIntersecting; section.classList.toggle('is-active', active); if (active) { last = 0; schedule(); } }, { threshold: 0 }).observe(section);
new IntersectionObserver(e => { if (e[0].isIntersecting) { load(1); } }, { rootMargin: '100% 0px' }).observe(section);
// The crawling baby: the hero's jointed figure when WebGL works, the two crawl pictures otherwise.
images[0].decode().then(() => align(images[0])).catch(() => {}); alternate.decode().then(() => align(alternate)).catch(() => {});
ready[0] = true;
if (RB && !reduced.matches) {
  const f = new RB.Figure($('.growth-rig'), 'crawl', '/home/assets/hero/rig/');
  f.load().then(() => { rig = f; section.classList.add('has-rig'); measure(); }).catch(() => {});
}
// The shared room's floor: lower behind the hero, higher for this section on phones, where the child stands near the top.
const span = section.closest('.studio-span');
const floor = () => { if (!span) return; const f = W <= 600 ? smooth((scrollY - (top - innerHeight)) / innerHeight) : 0; span.style.setProperty('--floor', W <= 600 ? lerp(24, 52, f).toFixed(1) + '%' : '30%'); };
addEventListener('scroll', floor, { passive: true }); addEventListener('resize', () => requestAnimationFrame(floor), { passive: true }); requestAnimationFrame(floor);
window.RafiqGrowth = { state: () => ({ x, v, p: clamp((scrollY - top) / distance), rig: !!rig, age: current }) };
measure();
})();
