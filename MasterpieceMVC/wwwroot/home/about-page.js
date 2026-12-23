/* About page: cards rise in as they come into view. */
(() => {
'use strict';
const items = [...document.querySelectorAll('.ab-reveal')]; if (!items.length) return;
if (!('IntersectionObserver' in window) || matchMedia('(prefers-reduced-motion: reduce)').matches) { items.forEach(i => i.classList.add('is-in')); return; }
items.forEach(i => { const sib = [...i.parentElement.children].indexOf(i); i.style.transitionDelay = (sib * .1) + 's'; });
const io = new IntersectionObserver(es => es.forEach(e => { if (e.isIntersecting) { e.target.classList.add('is-in'); io.unobserve(e.target); } }), { threshold: .2 });
items.forEach(i => io.observe(i));
})();
