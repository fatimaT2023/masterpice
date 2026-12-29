/* Growth journey. The hero baby left on one side; here he comes back in from the other side,
   crawls across the floor (the same jointed figure as the hero, baby-rig.js), stands up,
   and walks on, a little older at each step of the scroll (child-walk.js moves the older drawings).
   Everything follows the scroll itself: he stops when you stop and goes back when you scroll back. */
(() => {
'use strict';
const section = document.querySelector('.growth-story'); if (!section) return;
const $ = s => section.querySelector(s), $$ = s => [...section.querySelectorAll(s)];
const stage = $('.growth-stage'), track = $('.character-track'), gait = $('.growth-gait'), burst = $('.growth-burst');
const ages = $$('.growth-age'), images = ages.map(a => a.querySelector('img:not(.growth-crawl-alternate)')), alternate = $('.growth-crawl-alternate');
const copies = $$('.growth-copy'), buttons = $$('[data-growth-stop]'), entryCopy = $('.growth-entry-copy');
const count = document.getElementById('growthCount');
const room = document.querySelector('.hs-room');
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const clamp = (n, a = 0, b = 1) => Math.max(a, Math.min(b, n)), lerp = (a, b, t) => a + (b - a) * t;
const smooth = n => { n = clamp(n); return n * n * (3 - 2 * n); };

// The story along the scroll (0 = section reaches the top, 1 = section ends).
const CRAWL_IN = .22, CRAWL_END = .30;       // he has crawled in; he crawls on slowly until he stands up
const GROW = [.33, .50, .64, .78, .91];       // where he grows into the next age (each takes WIDTH)
const WIDTH = .07;
const AGES = CSS.supports('timeline-scope:--a') ? .713 : 1;   // the rest of the section is the flight out of the window and through the clouds (hero-scene.css)
const SIZE = [.58, .70, .76, .84, .88, .90];  // how tall he is at each age
const NEAR = [5, 1.5, 1.5, 1.5, 1.5, 1.5];    // how much nearer to us he is than the middle of the rug, in % of the screen height; the crawling baby needs floor under his knees too
const stops = [.26, .40, .55, .69, .83, .97];
const ready = new Array(6).fill(false);

let top = 0, distance = 1, W = innerWidth, raf = 0, active = false, now = 0, last = 0, current = -1;
let x = -.32, at = scrollY, blinkAt = 1.5, walkers = null;
const PACE = 1.8;                            // floor per crawling step, against his reach
let rig = null, unit = .5, side = 0;         // side: how far the room can move sideways before its edge shows
const RB = window.RafiqBaby;

function measure() {
  top = section.getBoundingClientRect().top + scrollY; distance = Math.max(1, (section.offsetHeight - stage.offsetHeight) * AGES); W = stage.clientWidth;
  side = room ? Math.max(0, (room.offsetWidth - W) / 2 - 4) : 0;
  if (walkers) walkers.forEach(w => w.resize());
  if (rig) { rig.resize(); unit = rig.canvas.clientHeight / (RB.VIEW[3] - RB.VIEW[1]) * SIZE[0]; }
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
    img.fit = s; img.style.transform = 'translate(' + ((1 - s) * 50) + '%,' + ((.85 - maxY / 200 * s) * 100) + '%) scale(' + s + ')';
  } catch { /* the drawn framing is a safe fallback */ }
}
async function load(i) {
  const img = images[i]; if (!img || img.dataset.requested) return; img.dataset.requested = 'true';
  if (img.dataset.src) { img.loading = 'eager'; img.src = img.dataset.src; }
  try { await img.decode(); align(img); if (walkers) await RafiqWalker.load(i).catch(noWalk); ready[i] = true; schedule(); } catch { img.dataset.failed = 'true'; }
}

// The cut drawings did not load: show the plain pictures instead.
function noWalk() { walkers?.forEach(w => w.canvas.remove()); images.forEach(i => i.style.visibility = ''); walkers = null; }

// Where he should be on the floor for this scroll point (0..1 of the screen width, left to right in English).
// First only his head comes round the edge of the screen; he looks at us, then crawls the rest of the way in.
const PEEK_IN = .035, PEEK_OUT = .085;
const peekX = () => W <= 600 ? .1 : .035;
function target(p) {
  const mobile = W <= 600, mid = mobile ? .4 : .2, stand = mobile ? .46 : .25, far = mobile ? .54 : .76, look = peekX() + .015;
  if (p <= PEEK_IN) return lerp(-.32, peekX(), smooth(p / PEEK_IN));
  if (p <= PEEK_OUT) return lerp(peekX(), look, (p - PEEK_IN) / (PEEK_OUT - PEEK_IN));
  if (p <= CRAWL_IN) return lerp(look, mid, (p - PEEK_OUT) / (CRAWL_IN - PEEK_OUT));
  if (p <= CRAWL_END) return lerp(mid, stand, (p - CRAWL_IN) / (CRAWL_END - CRAWL_IN));
  return lerp(stand, far, (p - CRAWL_END) / (1 - CRAWL_END));
}

// The room moves past him on narrow screens, where only a part of it fits; before the flight the camera turns back to the window.
const slide = p => side * smooth((p - CRAWL_END) / (1 - CRAWL_END));
const pan = raw => slide(clamp(raw)) * (1 - smooth((raw - 1) / .1));
const walked = p => target(p) * W + slide(p);          // the floor he has really covered, so his shoes never slip

function frame(t) {
  raf = 0; if (!active || document.hidden) { last = 0; return; }
  const gap = last ? Math.min(.2, (t - last) / 1000) : .016, dt = Math.min(.034, gap); last = t; now += dt;
  const ar = document.documentElement.lang === 'ar';
  // at: the scroll, with the jumps of a mouse wheel rounded off. All movement below comes from p alone.
  at += (scrollY - at) * (1 - Math.exp(-gap * 14)); if (reduced.matches || Math.abs(scrollY - at) < .6 || Math.abs(scrollY - at) > innerHeight * 3) at = scrollY;
  const raw = (at - top) / distance, p = clamp(raw);
  x = target(p);

  // Which age is showing, and how far into growing up he is.
  let a = 0, b = 0, g = 0;
  for (let i = 0; i < GROW.length; i++) { if (p >= GROW[i] - WIDTH / 2) { a = i; b = i + 1; g = smooth((p - GROW[i] + WIDTH / 2) / WIDTH); } }
  if (g >= 1) { a = b; g = 0; }
  if (p > .12) { load(a); load(Math.min(5, b)); load(Math.min(5, b + 1)); }
  if (!ready[b] && b > 0) { g = 0; b = a; }
  if (a > 0 && !ready[a]) { const prev = ready.findLastIndex((ok, i) => ok && i < a); a = b = Math.max(0, prev); g = 0; }
  const shown = g > .5 ? b : a;

  // ---- the crawling baby (jointed figure) ----
  const cycle = RB ? RB.STRIDE * unit * PACE : 200, phase = (x + .32) * W / cycle;
  const rigGait = 1.2 * (1 - smooth((p - PEEK_IN * .5) / (PEEK_IN * .5)) * (1 - smooth((p - PEEK_OUT) / .02)));
  if (rig && (a === 0 || b === 0 || g > 0)) {
    const s1 = Math.sin(phase * 2 * Math.PI), bob = Math.cos(phase * 4 * Math.PI);
    let blink = 0; const bl = now - blinkAt; if (bl > 0) blink = bl < .06 ? bl / .06 : bl < .1 ? 1 : bl < .2 ? 1 - (bl - .1) / .1 : 0;
    if (bl > .3) blinkAt = now + 2.2 + Math.random() * 3;
    const d = 1;
    // Peeking: he stops with his head just in view, tilts it, looks straight at us and grins.
    const peek = smooth((p - PEEK_IN * .6) / .02) * (1 - smooth((p - PEEK_OUT + .01) / .02));                                     // in Arabic the whole figure is mirrored, so his own forward stays the same
    rig.draw({ roll: -rigGait * s1 * .05 - peek * (.13 + Math.sin(p * 190) * .1), gazeX: d * 6 * (1 - peek) - peek * 4, gazeY: 1 - peek * 3, blink, hair: -rigGait * s1 * .4 + peek * Math.sin(p * 190) * .4, breath: .5 + .5 * Math.sin(now * 1.75), laugh: .3 + peek * .5,
      bodyX: rigGait * s1 * 9, bodyY: rigGait * bob * 6, bodyRoll: rigGait * s1 * .022, squash: 0, arm: -.95, hand: 0, phase, gait: rigGait, dir: d,
      headX: -rigGait * s1 * 7 + d * 6 * (1 - peek) + peek * 10, headY: rigGait * bob * 5 - peek * 6 });
  } else alternate.style.opacity = '0';
  if (!rig) alternate.style.opacity = String(reduced.matches || a > 0 ? 0 : smooth((Math.sin(phase * Math.PI * 2) + .12) / .24));

  // ---- walking: the older drawings really walk; without WebGL they bounce a little with every step ----
  const pace = i => (images[i].fit || .9) * SIZE[i] * track.offsetHeight;
  let step = 0;
  for (const i of a === b ? [a] : [a, b]) if (i > 0 && ready[i]) {
    const w = walkers?.[i % 2]; if (w) w.wear(i, images[i]);
    step = (walked(p) - walked(GROW[i - 1] - WIDTH / 2)) / ((w?.stride || .5) * pace(i)); w?.draw(step);
  }
  const bounce = reduced.matches || walkers || shown === 0 ? 0 : Math.sin(step * 2 * Math.PI);
  gait.style.transform = bounce ? `translateY(${(-Math.abs(bounce) * 5).toFixed(2)}px) rotate(${(bounce * .8).toFixed(2)}deg)` : 'none';

  // ---- growing: the old age fades up and away, the new one rises into place inside a soft glow ----
  ages.forEach((el, i) => {
    let o = 0, s = 1, y = 0; const big = SIZE[i], near = NEAR[i] * innerHeight / (W <= 860 ? 200 : 100);
    if (i === a && i === b) o = 1;
    else if (i === a) { o = 1 - smooth((g - .44) / .12); s = 1 + g * .07; }
    else if (i === b) { o = smooth((g - .44) / .12); s = .88 + .12 * smooth(g); y = (1 - smooth(g)) * 12; }
    el.style.opacity = String(o);
    el.style.transform = o === 0 ? 'none' : `translateY(${(near + (reduced.matches ? 0 : y)).toFixed(1)}px) scale(${((reduced.matches ? 1 : s) * big).toFixed(3)})`;
    el.setAttribute('aria-hidden', String(i !== shown));
  });
  burst.style.setProperty('--b', a !== b ? g.toFixed(3) : 0);

  // ---- words: they change with him ----
  // The words wait until he has crawled past where they sit.
  const textIn = smooth((p - .19) / .05);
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

  const px = ar ? (1 - x) * W : x * W;
  track.style.transform = `translate(-50%,-50%) translate3d(${px.toFixed(1)}px,0,0)`;
  if (room) room.style.translate = `${((ar ? 1 : -1) * pan(raw)).toFixed(1)}px 0`;
  track.dataset.progress = p.toFixed(4); track.dataset.age = String(shown);
  if (at !== scrollY || now < 1 || a === 0) raf = requestAnimationFrame(frame);
}

buttons.forEach((bt, i) => bt.addEventListener('click', () => scrollTo({ top: top + distance * stops[i], behavior: reduced.matches ? 'instant' : 'smooth' })));
addEventListener('scroll', schedule, { passive: true }); addEventListener('resize', measure, { passive: true });
new MutationObserver(schedule).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
document.addEventListener('visibilitychange', () => { last = 0; schedule(); });
new IntersectionObserver(e => { active = e[0].isIntersecting; section.classList.toggle('is-active', active); if (active) { last = 0; schedule(); } else if (room) room.style.translate = ''; }, { threshold: 0 }).observe(section);
new IntersectionObserver(e => { if (e[0].isIntersecting) { load(1); } }, { rootMargin: '100% 0px' }).observe(section);
// The crawling baby: the hero's jointed figure when WebGL works, the two crawl pictures otherwise.
images[0].decode().then(() => align(images[0])).catch(() => {}); alternate.decode().then(() => align(alternate)).catch(() => {});
ready[0] = true;
if (window.RafiqWalker && !reduced.matches) try { walkers = [new RafiqWalker(), new RafiqWalker()]; } catch { walkers = null; }
if (RB && !reduced.matches) {
  const f = new RB.Figure($('.growth-rig'), 'crawl', '/home/assets/hero/rig/');
  f.load().then(() => { rig = f; section.classList.add('has-rig'); measure(); }).catch(() => {});
}
// The shared room's floor: lower behind the hero, higher for this section on phones, where the child stands near the top.
const span = section.closest('.studio-span');
const floor = () => { if (!span) return; const f = W <= 600 ? smooth((scrollY - (top - innerHeight)) / innerHeight) : 0; span.style.setProperty('--floor', W <= 600 ? lerp(24, 52, f).toFixed(1) + '%' : '30%'); };
addEventListener('scroll', floor, { passive: true }); addEventListener('resize', () => requestAnimationFrame(floor), { passive: true }); requestAnimationFrame(floor);
window.RafiqGrowth = { state: () => ({ x, p: clamp((scrollY - top) / distance), rig: !!rig, age: current }) };
measure();
})();
