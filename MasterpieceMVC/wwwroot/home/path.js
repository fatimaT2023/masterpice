/* Footprints appear along a winding path as you scroll; each of the three stops lights up with its step. */
(() => {
'use strict';
const section = document.querySelector('#process.wk-story'); if (!section) return;
if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
const stage = section.querySelector('.wk-stage'), svg = section.querySelector('.wk-map'), guide = section.querySelector('.wk-guide');
const layer = section.querySelector('.wk-prints'), stops = [...section.querySelectorAll('.wk-stop')], cards = [...section.querySelectorAll('.wk-card')], end = section.querySelector('.wk-end');
const AT = [.2, .56, .92];                                 // where the three stops sit along the path
const foot = 'M12 44c-6 0-9-5-9-12C3 22 6 16 12 16s9 5 9 13c0 4-2 6-2 9 0 4-3 6-7 6z';
const toes = '<circle cx="5" cy="11" r="2.6"/><circle cx="9.5" cy="7" r="3"/><circle cx="14.5" cy="5.6" r="3.2"/><circle cx="19.5" cy="7.5" r="3.4"/><circle cx="22.5" cy="12.5" r="2.2"/>';
let prints = [], top = 0, dist = 1, raf = 0, len = 1;
const clamp = (n, a = 0, b = 1) => Math.max(a, Math.min(b, n));

function layout() {
  const W = stage.clientWidth, H = stage.clientHeight, ar = document.documentElement.lang === 'ar', mobile = W <= 700;
  const X = x => (ar ? 1 - x : x) * W, Y = y => y * H;
  svg.setAttribute('viewBox', `0 0 ${W} ${H}`);
  const d = mobile
    ? `M${X(.12)} ${Y(.3)} C${X(.2)} ${Y(.42)} ${X(.04)} ${Y(.5)} ${X(.12)} ${Y(.6)} S${X(.2)} ${Y(.76)} ${X(.12)} ${Y(.86)}`
    : `M${X(-.02)} ${Y(.7)} C${X(.14)} ${Y(.48)} ${X(.26)} ${Y(.5)} ${X(.36)} ${Y(.62)} S${X(.5)} ${Y(.82)} ${X(.62)} ${Y(.64)} S${X(.78)} ${Y(.42)} ${X(.9)} ${Y(.56)}`;
  guide.setAttribute('d', d); len = guide.getTotalLength();
  layer.textContent = ''; prints = [];
  const gap = mobile ? 30 : 40;
  for (let s = 10, i = 0; s < len * AT[2] - 20; s += gap, i++) {
    const a = guide.getPointAtLength(s), b = guide.getPointAtLength(Math.min(len, s + 2));
    const ang = Math.atan2(b.y - a.y, b.x - a.x), side = i % 2 ? 1 : -1, nx = -Math.sin(ang) * 8 * side, ny = Math.cos(ang) * 8 * side;
    const el = document.createElement('span'); el.className = 'wk-print';
    el.style.setProperty('--at', `translate(${(a.x + nx).toFixed(1)}px,${(a.y + ny).toFixed(1)}px) rotate(${(ang * 180 / Math.PI + 90).toFixed(1)}deg)${side > 0 ? ' scaleX(-1)' : ''}`);
    el.innerHTML = `<svg viewBox="0 0 26 46" fill="currentColor"><path d="${foot}"/>${toes}</svg>`;
    layer.append(el); prints.push([el, s / len]);
  }
  stops.forEach((st, i) => {
    const pt = guide.getPointAtLength(len * AT[i]); st.style.transform = ''; st.style.left = pt.x + 'px'; st.style.top = pt.y + 'px';
    const c = cards[i]; c.style.width = ''; const cw = c.offsetWidth, ch = c.offsetHeight;
    let cx, cy;
    if (mobile) { const w = Math.min(260, (ar ? pt.x : W - pt.x) - 50); c.style.width = w + 'px'; cx = ar ? pt.x - 34 - w : pt.x + 34; cy = pt.y - c.offsetHeight / 2; }
    else { const up = i !== 1; cx = clamp(pt.x - cw / 2, 16, W - cw - 16); cy = up ? pt.y - ch - 40 : pt.y + 40; }
    c.style.left = cx + 'px'; c.style.top = cy + 'px';
  });
  if (!mobile) { const last = guide.getPointAtLength(len * AT[2]), ew = end.offsetWidth; end.style.left = clamp(last.x - ew / 2, 16, W - ew - 16) + 'px'; end.style.top = (last.y + 44) + 'px'; }   // the button waits at the end of the path
  top = section.getBoundingClientRect().top + scrollY; dist = Math.max(1, section.offsetHeight - stage.offsetHeight);
  update();
}
function update() {
  raf = 0;
  const p = -section.getBoundingClientRect().top / dist, walked = clamp((p - .05) / .78) * AT[2];   // how far along the path the footprints have reached
  prints.forEach(([el, at]) => el.classList.toggle('is-on', at <= walked));
  stops.forEach((s, i) => { const on = walked >= AT[i] - .01; s.classList.toggle('is-on', on); cards[i].classList.toggle('is-on', on); });
  const fin = p > .86; end.classList.toggle('is-on', fin); end.inert = !fin;
}
addEventListener('scroll', () => { if (!raf) raf = requestAnimationFrame(update); }, { passive: true });
addEventListener('resize', layout, { passive: true });
new MutationObserver(layout).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
if (document.fonts?.ready) document.fonts.ready.then(layout);
layout();
})();
