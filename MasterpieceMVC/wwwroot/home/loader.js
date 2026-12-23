/* RAFIQ opening screen. Waits for the hero baby (or 3.5 s at most), then hands the logo to the navbar.
   Shown in full on the first visit of a browser session; later visits get a short version. */
(() => {
'use strict';
const root = document.documentElement, box = document.querySelector('.rq-loader');
let finish; const done = new Promise(r => { finish = r; });
window.RafiqLoader = { done };
if (!box || !root.classList.contains('rq-loading')) { root.classList.remove('rq-loading'); finish(); return; }
const quick = sessionStorage.getItem('rafiqIntroSeen') === '1'; sessionStorage.setItem('rafiqIntroSeen', '1');
const start = performance.now(), brand = box.querySelector('.rq-brand'), wait = ms => new Promise(r => setTimeout(r, ms));
// Four little steps walk in from the lower left and stop where the logo appears.
const steps = [[-250, 150, -14, 0], [-170, 105, 10, 1], [-96, 70, -12, 0], [-22, 30, 8, 1]];
const foot = 'M12 44c-6 0-9-5-9-12C3 22 6 16 12 16s9 5 9 13c0 4-2 6-2 9 0 4-3 6-7 6z';
const toes = '<circle cx="5" cy="11" r="2.6"/><circle cx="9.5" cy="7" r="3"/><circle cx="14.5" cy="5.6" r="3.2"/><circle cx="19.5" cy="7.5" r="3.4"/><circle cx="22.5" cy="12.5" r="2.2"/>';
const stepsBox = box.querySelector('.rq-steps');
if (!quick) steps.forEach(([x, y, a, right], i) => {
  const el = document.createElement('span'); el.className = 'rq-step';
  el.style.setProperty('--at', `translate(${x}px,${y}px) rotate(${a + 55}deg)${right ? ' scaleX(-1)' : ''}`);
  el.innerHTML = `<svg viewBox="0 0 26 46" fill="currentColor"><path d="${foot}"/>${toes}</svg>`;
  stepsBox.append(el); setTimeout(() => el.classList.add('is-on'), 120 + i * 210);
});
setTimeout(() => brand.classList.add('is-on'), quick ? 60 : 750);
const heroReady = new Promise(r => { if (window.RafiqHeroReady) r(); else addEventListener('rafiq:hero-ready', r, { once: true }); });
Promise.race([Promise.all([heroReady, document.fonts ? document.fonts.ready : 0]), wait(3500)])
  .then(() => wait(Math.max(0, (quick ? 1300 : 2900) - (performance.now() - start))))
  .then(() => {
    // Fly the big logo onto the small one in the navbar, then uncover the page.
    const from = box.querySelector('.rq-logo').getBoundingClientRect(), target = document.querySelector('.navbar .rq-logo');
    box.classList.add('is-leaving'); root.classList.add('rq-revealing');
    if (target) {
      const to = target.getBoundingClientRect(), s = to.width / from.width;
      brand.animate([{ transform: 'none' }, { transform: `translate(${to.left - from.left}px,${to.top - from.top}px) scale(${s})` }], { duration: 650, easing: 'cubic-bezier(.6,0,.2,1)', fill: 'forwards' });
    }
    return wait(680);
  })
  .then(() => { root.classList.remove('rq-loading', 'rq-revealing'); box.remove(); finish(); });
})();
