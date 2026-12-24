/* What the support space pages share (my child's card, first steps, everyday tools, visits): opening the right child,
   saving to the server, the page heading, chips and printing. These tools belong to a child with a diagnosis. */
(() => {
  'use strict';
  const K = window.RafiqServicesKit, S = window.RafiqSpecialists, { el, svg } = K, { say, link, button } = S;
  let child, root, said = '', bad = false;
  const nm = () => '\u2068' + (child?.name || say('your child', 'طفلكم')) + '\u2069';
  const at = page => { const u = new URL(page, location.href); u.searchParams.set('child', child.id); return u.pathname.split('/').pop() + u.search + u.hash; };
  const icon = (name, size = 22) => { const i = el('span', 'ac-icon'); i.innerHTML = svg(name, size); return i; };
  const fresh = () => window.RafiqSetup.readChildren().find(c => c.id === child.id);
  const friendly = error => /Stale|changed/i.test(error?.message || '') ? say('This changed in another window. Reload the page, then try again.', 'هالصفحة تغيّرت بشاشة ثانية. حدّثوها وجرّبوا مرة ثانية.') : say('This was not saved. Check your connection and try again.', 'ما انحفظ. تأكدوا من الإنترنت وجرّبوا مرة ثانية.');

  // Runs a change and waits for the server. If the server does not keep it, the child's old copy comes back and it throws.
  async function keep(work) {
    const before = child; document.getElementById('rafiqSaveError')?.remove(); child = work(child);
    if (await RafiqData.saved() === false || document.getElementById('rafiqSaveError')) { document.getElementById('rafiqSaveError')?.remove(); try { window.RafiqSetup.writeChildren([before]); await RafiqData.saved(); } catch { /* Reloading shows what is saved. */ } document.getElementById('rafiqSaveError')?.remove(); child = before; throw Error('save'); }
    return child;
  }
  const tell = (text, isBad = false) => { said = text; bad = isBad; };
  function message() { if (!said) return null; const p = el('p', bad ? 'bk-error' : 'ap-said', said); p.setAttribute('role', 'status'); p.tabIndex = -1; said = ''; bad = false; return p; }
  function head(title, text, ...actions) {
    const box = el('header', 'ac-head'), words = el('div'); if (document.body.dataset.space !== 'hub') words.append(link('sp-link sx-back', say('Support space', 'مساحة الدعم'), at('SupportJourney')));
    words.append(el('h1', '', title)); if (text) words.append(el('p', '', text)); box.append(words); if (actions.length) { const a = el('div', 'st-foot'); a.append(...actions); box.append(a); } return box;
  }
  function field(label, input, hint) { const l = el('label', 'sx-field'); l.append(el('span', '', label), input); if (hint) l.append(el('small', '', hint)); if (input.tagName !== 'SELECT') input.dir = 'auto'; return l; }
  function area(value = '', rows = 2, max = 2000) { const t = el('textarea'); t.rows = rows; t.maxLength = max; t.value = value; return t; }
  function text(value = '', max = 200) { const t = el('input'); t.type = 'text'; t.maxLength = max; t.value = value; return t; }
  function check(label, checked, change) { const l = el('label', 'sx-check'), i = el('input'); i.type = 'checkbox'; i.checked = !!checked; if (change) i.onchange = () => change(i.checked, i); l.append(i, el('span', '', label)); l.input = i; return l; }
  function chip(label, pressed, click) { const b = button('sx-chip', label, () => click(b)); b.setAttribute('aria-pressed', String(!!pressed)); return b; }
  function tabs(items, now, go, name) { const nav = el('div', 'sx-tabs'); nav.setAttribute('role', 'group'); nav.setAttribute('aria-label', name); for (const [key, label] of items) { const b = button('', label, () => { go(key); root.querySelector('.sx-tabs [aria-pressed=true]')?.focus({ preventScroll: true }); }); b.setAttribute('aria-pressed', String(key === now)); nav.append(b); } return nav; }
  // Prints only the given content: it is copied to the end of the page and everything else is hidden on paper.
  function print(node, kind = '') { document.querySelector('.sx-paper')?.remove(); const paper = el('div', 'sx-paper ' + kind); paper.dir = S.ar() ? 'rtl' : 'ltr'; paper.append(node.cloneNode(true)); document.body.append(paper); document.body.classList.add('sx-printing'); const done = () => { paper.remove(); document.body.classList.remove('sx-printing'); }; window.addEventListener('afterprint', done, { once: true }); window.print(); }
  async function copy(value, line) { try { await navigator.clipboard.writeText(value); line.textContent = say('Copied.', 'انتسخ.'); } catch { line.textContent = say('It could not be copied. Select the text and copy it.', 'ما زبط النسخ. حدّدوا النص وانسخوه.'); } }
  const line = () => { const p = el('p', 'ac-line'); p.setAttribute('role', 'status'); return p; };

  function off() {
    const box = el('section', 'cr-card pf-missing'), a = el('div', 'bk-actions'); a.append(link('screen-flow-primary', say('Add support tools', 'ضيفوا أدوات الدعم'), 'SupportDiscovery?child=' + encodeURIComponent(child.id) + '&return=home'), link('screen-flow-secondary', say('Something worries me', 'في إشي مقلقني'), 'Screening'));
    box.append(el('h1', '', say('Support space', 'مساحة الدعم')), el('p', '', say('These tools are for children who have a diagnosis. If ' + nm() + ' has one, tell Rafiq and they open here.', 'هالأدوات للأطفال اللي عندهم تشخيص. إذا عند ' + nm() + ' تشخيص، خبّروا رفيق وبتنفتح هون.')), a); return box;
  }
  // rootId: the page's <main>. everyone: true when the page is open to a child without a diagnosis too.
  function start(rootId, title, draw, everyone = false) {
    document.addEventListener('DOMContentLoaded', () => {
      root = document.getElementById(rootId); root.dataset.noTranslate = '';
      const paint = () => { const [en, ar] = title; document.title = say(en + ' | RAFIQ', ar + ' | رفيق'); const bar = root.querySelector(':scope>.parent-records-tabs'), note = message(), parts = everyone || window.RafiqSupportJourney.active(child) ? draw(child) : [off()]; if (note) parts.splice(1, 0, note); root.replaceChildren(...(bar ? [bar] : []), ...parts); };
      window.RafiqSpace.paint = paint;
      try {
        const kids = window.RafiqSetup.readChildren(), wanted = new URLSearchParams(location.search).get('child') || window.RafiqFamily.selected(); child = kids.find(c => c.id === wanted) || kids[0]; if (!child) { location.replace('Onboarding'); return; }
        if (window.RafiqFamily.selected() !== child.id) { window.RafiqFamily.select(child.id); if (window.RafiqFamily.selected() === child.id) { RafiqData.saved().finally(() => location.reload()); return; } } paint(); // the menu above shows the chosen child too
        K.onLang(paint);
      } catch (error) { console.error(error); root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
    });
  }
  window.RafiqSpace = { get child() { return child; }, get root() { return root; }, nm, at, icon, fresh, keep, tell, friendly, head, field, area, text, check, chip, tabs, print, copy, line, start };
})();
