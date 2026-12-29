/* RAFIQ opening screen (loader.scene.css draws it). Opens when the hero baby is ready, or after 3.5 s at most.
   The sunrise plays in full on the first visit of a browser session; later visits get a short version. */
(() => {
'use strict';
const root = document.documentElement, box = document.querySelector('.rq-loader'), wait = ms => new Promise(r => setTimeout(r, ms));
let finish; window.RafiqLoader = { done: new Promise(r => { finish = r; }) };
if (!box || !root.classList.contains('rq-loading')) { root.classList.remove('rq-loading'); finish(); return; }
const shortest = sessionStorage.getItem('rafiqIntroSeen') === '1' ? 700 : 2000; sessionStorage.setItem('rafiqIntroSeen', '1');
const heroReady = new Promise(r => { if (window.RafiqHeroReady) r(); else addEventListener('rafiq:hero-ready', r, { once: true }); });
Promise.race([Promise.all([heroReady, document.fonts ? document.fonts.ready : 0]), wait(3500)])
  .then(() => wait(Math.max(0, (performance.getEntriesByType('paint')[0]?.startTime || 0) + shortest - performance.now())))
  .then(() => { box.classList.add('is-leaving'); root.classList.add('rq-open'); return wait(960); })
  .then(() => { root.classList.remove('rq-loading', 'rq-open', 'rq-ar'); box.remove(); finish(); });
})();
