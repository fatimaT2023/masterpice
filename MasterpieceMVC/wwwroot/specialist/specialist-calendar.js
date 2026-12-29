/* The tear-off calendar of a specialist: only the movement. Every sheet, day and note comes ready from C#
   (SpecialistController.Schedule, Views/Specialist/_Calendar.cshtml); without this file the same links open as pages. */
(() => {
  const root = document.querySelector('[data-calendar]'); if (!root) return;
  const $ = s => root.querySelector(s), calm = matchMedia('(prefers-reduced-motion:reduce)').matches, sleep = ms => new Promise(r => setTimeout(r, calm ? 0 : ms));
  let busy = false;

  async function get(url, body) {
    const address = new URL(url, location); if (body) body.set('part', 'true'); else address.searchParams.set('part', 'true');
    const r = await fetch(address, body ? { method: 'POST', body } : {}); if (!r.ok || r.redirected) throw 0; return r.text();
  }
  function show(html, url) { const air = $('.tc-air'); root.innerHTML = html; if (air) $('.tc-pad').append(air); if (url) history.replaceState(null, '', url); }
  // One thing at a time; when the answer does not come, the link opens as a page.
  async function step(url, work) { if (busy) return; busy = true; try { await work(); } catch { location.href = url; } busy = false; }

  // ---------- tearing ----------
  // t: how much of the edge is torn (0 to 1), a: how far the loose part swings (degrees), side: the corner it starts from.
  function lift(right) {
    const pad = $('.tc-pad'), top = $('.tc-first'), air = document.createElement('div'), hold = top.cloneNode(true), loose = top.cloneNode(true), w = pad.clientWidth, h = pad.clientHeight, edge = 42, rag = [];
    air.className = 'tc-air'; air.setAttribute('aria-hidden', 'true'); air.inert = true; air.append(hold, loose); pad.append(air); top.style.visibility = 'hidden';
    for (let x = 0; x < w; x += 4 + Math.random() * 5) rag.push([x, edge + Math.random() * 4.6]); rag.push([w, edge]);
    let last = 0; const sign = right ? 1 : -1, one = { air, w, t: 0, a: 0 };
    one.draw = () => {
      const x = right ? w * (1 - one.t) : w * one.t, part = rag.filter(p => right ? p[0] >= x : p[0] <= x), l = Math.min(1, .25 + one.t);
      hold.style.clipPath = right ? `inset(0 ${w - x}px 0 0)` : `inset(0 0 0 ${x}px)`;
      loose.style.clipPath = `polygon(${[[x, edge], ...(right ? part : part.reverse()), [right ? w : 0, h], [x, h]].map(p => p[0].toFixed(1) + 'px ' + p[1].toFixed(1) + 'px').join()})`;
      loose.style.transformOrigin = `${x}px ${edge}px`; loose.style.transform = `perspective(1500px) rotate(${sign * one.a}deg) rotateY(${-sign * 9 * l}deg)`; loose.style.background = `linear-gradient(to ${right ? 'right' : 'left'},var(--fold) ${(right ? x : w - x) - 1}px,var(--paper) ${(right ? x : w - x) + 60}px)`;
      air.style.filter = `drop-shadow(${-sign * 4}px ${4 + 9 * l}px ${6 + 12 * l}px rgba(18,63,56,.28))`;
      if (Math.abs(one.t - last) > .05 && !calm) { last = one.t; const c = document.createElement('i'); c.className = 'tc-crumb'; c.style.cssText = `left:${x}px;top:${edge}px;--s:${2 + Math.random() * 3}px;--x:${(Math.random() - .5) * 60}px;--y:${40 + Math.random() * 70}px`; c.onanimationend = () => c.remove(); air.append(c); }
    };
    // Moves t and a to a goal; easing in, like paper that gives way.
    one.go = (t, a, ms) => new Promise(done => { const t0 = one.t, a0 = one.a, start = performance.now(); (function frame(now) { const p = calm ? 1 : Math.min(1, Math.max(0, now - start) / ms), e = p * p * (3 - 2 * p); one.t = t0 + (t - t0) * e; one.a = a0 + (a - a0) * e; one.draw(); p < 1 ? requestAnimationFrame(frame) : done(); })(start); });
    one.back = async () => { await one.go(0, 0, 220); air.remove(); top.style.visibility = ''; };
    one.fall = async () => { hold.remove(); const from = loose.style.transform; if (!calm) await loose.animate([{ transform: from, opacity: 1 }, { transform: `translate(${-sign * 60}px,${h * .45}px) ${from} rotate(${sign * 12}deg)`, opacity: 1, offset: .55 }, { transform: `translate(${-sign * 90}px,${h * 1.15}px) ${from} rotate(${sign * 24}deg)`, opacity: 0 }], { duration: 760, easing: 'cubic-bezier(.5,.05,.85,.6)', fill: 'forwards' }).finished; air.remove(); };
    one.draw(); return one;
  }
  async function off(sheet, html, url) { root.classList.remove('is-back'); root.classList.add('is-torn'); show(html, url); await sheet.fall(); }
  const tear = url => step(url, async () => { const html = await get(url), sheet = lift(document.documentElement.dir !== 'rtl'); await sheet.go(1, 24, 560); await off(sheet, html, url); });
  const back = url => step(url, async () => { const html = await get(url); root.classList.remove('is-back', 'is-torn'); show(html, url); void root.offsetWidth; root.classList.add('is-back'); });

  // The sheet can be pulled anywhere; a plain click still opens the day under it.
  let hand = null, pulled = false;
  root.addEventListener('dragstart', e => e.preventDefault());
  root.addEventListener('pointerdown', e => { pulled = false; if (!busy && !e.button && e.target.closest('.tc-first') && !$('.tc-open')) hand = { id: e.pointerId, x: e.clientX, y: e.clientY }; });
  addEventListener('pointermove', e => {
    if (!hand || e.pointerId !== hand.id) return; const dx = e.clientX - hand.x, dy = e.clientY - hand.y, d = Math.hypot(dx, dy);
    if (!hand.sheet) { if (d < 8) return; const box = $('.tc-pad').getBoundingClientRect(), at = (hand.x - box.left) / box.width; hand.right = at > .5; hand.share = Math.min(.6, hand.right ? 1 - at : at) + .06; hand.sheet = lift(hand.right); hand.url = $('[data-next]').href; hand.html = get(hand.url).catch(() => null); pulled = busy = true; document.body.style.cursor = 'grabbing'; }
    const near = Math.min(1, d / 80), s = hand.sheet; hand.d = d; s.t = Math.min(.97, hand.share * near + Math.max(0, d - 80) / 420); s.a = Math.min(34, 4 + 14 * s.t + Math.max(0, dy) * .05); s.draw();
  });
  async function drop(e) {
    if (!hand || e.pointerId !== hand.id) return; const { sheet, html, url, d } = hand; hand = null; if (!sheet) return; document.body.style.cursor = '';
    if (e.type === 'pointerup' && d > 90) { await sheet.go(1, 28, 240); const next = await html; if (!next) return location.assign(url); await off(sheet, next, url); } else await sheet.back();
    busy = false;
  }
  addEventListener('pointerup', drop); addEventListener('pointercancel', drop);

  // ---------- a day and its note ----------
  const open = (link, day) => step(link.href, async () => {
    const html = await get(link.href), cell = $(`.tc-first [data-open="${day}"]`)?.getBoundingClientRect(); root.classList.remove('is-back'); show(html, link.href); const box = $('.tc-open'), pad = $('.tc-pad').getBoundingClientRect(), first = $('.tc-note textarea') || box;
    if (cell) { box.style.setProperty('--ox', cell.left + cell.width / 2 - pad.left - box.offsetLeft + 'px'); box.style.setProperty('--oy', cell.top + cell.height / 2 - pad.top - box.offsetTop + 'px'); }
    first.focus({ preventScroll: true }); if (first.value) first.setSelectionRange(first.value.length, first.value.length);
  });
  const close = (url, body) => step(url, async () => {
    const day = $('.tc-form [name=day]')?.value || $('.tc-ghost')?.dataset.open, html = await get(body ? $('.tc-form').action : url, body);
    $('.tc-pad').classList.add('is-closing'); await sleep(250); show(html, url); $(`.tc-first [data-open="${day}"]`)?.focus({ preventScroll: true });
  });

  root.addEventListener('click', e => {
    if (pulled) { pulled = false; e.preventDefault(); return; }
    const a = e.target.closest('a'); if (!a || e.ctrlKey || e.metaKey || e.shiftKey || e.button) return;
    const { go, open: day, close: shut } = a.dataset; if (go == null && day == null && shut == null) return; e.preventDefault();
    if (a.getAttribute('aria-current')) return; if (shut != null) close(a.href); else if (day) open(a, day); else go === 'tear' ? tear(a.href) : back(a.href);
  }, true);
  root.addEventListener('submit', e => { e.preventDefault(); const body = new FormData(e.target, e.submitter); close($('[data-close]').href, body); });
  root.addEventListener('keydown', e => {
    if (e.key === 'Escape' && $('.tc-open')) return close($('[data-close]').href);
    if (e.key === 'Enter' && (e.ctrlKey || e.metaKey) && e.target.matches('.tc-note textarea')) return e.target.form.requestSubmit();
    const rtl = document.documentElement.dir === 'rtl' ? -1 : 1, by = { ArrowRight: rtl, ArrowLeft: -rtl, ArrowDown: 7, ArrowUp: -7 }[e.key]; if (!by || !e.target.matches('.tc-first .tc-cell')) return;
    const days = [...root.querySelectorAll('.tc-first a.tc-cell')], next = days[days.indexOf(e.target) + by]; if (next) { e.preventDefault(); next.focus(); }
  });
})();
