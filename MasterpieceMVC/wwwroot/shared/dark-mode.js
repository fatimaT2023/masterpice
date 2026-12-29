/* Light / dark switch. The choice is kept in the cookie "rafiqMode": the server reads it, writes data-mode on <html>
   before the page is drawn, and sends the style files with their dark colours (Services/DarkCss.cs). */
(() => {
  'use strict';
  const root = document.documentElement, buttons = new Set();
  const isDark = () => root.dataset.mode === 'dark';
  const saved = () => /(?:^|; )rafiqMode=dark(?:;|$)/.test(document.cookie);
  const arabic = () => root.lang === 'ar';

  // Style files opened in light mode are asked for again, with their dark half; the old one leaves when the new one is ready.
  function darkStyles() {
    return Promise.all([...document.querySelectorAll('link[rel=stylesheet]')].map(link => {
      const url = new URL(link.href, location.href);
      if (url.origin !== location.origin || url.searchParams.has('m') || /\/lib\/|\/dark\.css$/.test(url.pathname)) return null;
      url.searchParams.delete('v'); url.searchParams.set('m', 'dark');
      return new Promise(done => {
        const next = link.cloneNode(); next.href = url.href;
        next.onload = () => { link.remove(); done(); }; next.onerror = () => { next.remove(); done(); };
        link.after(next);
      });
    }));
  }
  // Style files that page scripts add later: in dark mode they get the dark address too.
  new MutationObserver(records => {
    if (!isDark()) return;
    records.forEach(r => r.addedNodes.forEach(node => {
      if (node.localName !== 'link' || node.rel !== 'stylesheet') return;
      const url = new URL(node.href, location.href);
      if (url.origin !== location.origin || url.searchParams.has('m') || /\/lib\/|\/dark\.css$/.test(url.pathname)) return;
      url.searchParams.delete('v'); url.searchParams.set('m', 'dark'); node.href = url.href;
    }));
  }).observe(root, { childList: true, subtree: true });
  let ready = isDark();
  async function set(dark) {
    document.cookie = 'rafiqMode=' + (dark ? 'dark' : 'light') + '; path=/; max-age=31536000; samesite=lax' + (location.protocol === 'https:' ? '; secure' : '');
    if (dark && !ready) { ready = true; await darkStyles(); }
    const change = () => { if (dark) root.dataset.mode = 'dark'; else delete root.dataset.mode; paint(); };
    if (document.startViewTransition && !matchMedia('(prefers-reduced-motion: reduce)').matches) document.startViewTransition(change); else change();
  }
  window.RafiqMode = { set, isDark };

  const sun = '<circle cx="12" cy="12" r="4.200"/><path d="M12 3v1.800M12 19.200V21M3 12h1.800M19.200 12H21M5.600 5.600l1.300 1.300M17.100 17.100l1.300 1.300M18.400 5.600l-1.300 1.300M6.900 17.100l-1.300 1.300"/>';
  const moon = '<path d="M20 14.200A8.300 8.300 0 0 1 9.800 4a8.300 8.300 0 1 0 10.200 10.200Z"/>';
  const icon = paths => '<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' + paths + '</svg>';
  function paint() {
    const dark = isDark(), ar = arabic();
    buttons.forEach(b => {
      if (!b.isConnected) return;
      if (b.dataset.modeSet) { b.setAttribute('aria-pressed', String((b.dataset.modeSet === 'dark') === dark)); b.classList.toggle('is-on', (b.dataset.modeSet === 'dark') === dark); b.innerHTML = icon(b.dataset.modeSet === 'dark' ? moon : sun) + '<span>' + (b.dataset.modeSet === 'dark' ? (ar ? 'غامق' : 'Dark') : (ar ? 'فاتح' : 'Light')) + '</span>'; return; }
      const say = dark ? (ar ? 'الوضع الفاتح' : 'Light mode') : (ar ? 'الوضع الغامق' : 'Dark mode');
      b.innerHTML = icon(dark ? sun : moon); b.setAttribute('aria-label', say); b.title = say;
    });
  }
  function make(value) {
    const b = document.createElement('button'); b.type = 'button'; b.dataset.noTranslate = '';
    if (value) b.dataset.modeSet = value; else b.className = 'mode-toggle';
    b.addEventListener('click', () => set(value ? value === 'dark' : !isDark()));
    buttons.add(b); return b;
  }
  // One switch beside every language switch, and a "Colours" row in the parents' account menu.
  function place() {
    document.querySelectorAll('.home-language,.site-languages,.language-switcher').forEach(group => {
      if (group.dataset.mode) return; group.dataset.mode = 'near';
      const b = make();
      if (group.classList.contains('site-languages-floating')) b.classList.add('mode-toggle-floating');
      group.after(b);
    });
    // The administrator's top bar keeps a place for it.
    document.querySelectorAll('[data-mode-place]:empty').forEach(p => p.append(make()));
    // Specialist and admin pages: beside the bell.
    const seen = selector => [...document.querySelectorAll(selector)].find(e => e.offsetWidth);
    if (!seen('.mode-toggle')) {
      const side = document.querySelector('#sidebar'), bell = side && (seen('.notification-center') || seen('.topbar-actions')), bar = side && seen('.topbar');
      if (bell) bell.classList.contains('topbar-actions') ? bell.prepend(make()) : bell.before(make());
      else if (bar) { const b = make(); b.classList.add('mode-toggle-end'); bar.children.length > 1 ? bar.lastElementChild.before(b) : bar.append(b); }
    }
    const row = document.querySelector('.parent-account-language');
    if (row && !document.querySelector('.parent-account-mode')) {
      const mine = document.createElement('div'); mine.className = 'parent-account-language parent-account-mode'; mine.setAttribute('role', 'group'); mine.dataset.noTranslate = '';
      const title = document.createElement('span'); title.className = 'parent-account-language-title';
      const name = () => { title.textContent = arabic() ? 'الألوان' : 'Colours'; mine.setAttribute('aria-label', title.textContent); };
      name(); new MutationObserver(name).observe(root, { attributes: true, attributeFilter: ['lang'] });
      mine.append(title, make('light'), make('dark')); row.after(mine);
    }
    paint();
  }
  document.addEventListener('DOMContentLoaded', () => { place(); const again = setInterval(place, 400); setTimeout(() => clearInterval(again), 6000); });
  new MutationObserver(paint).observe(root, { attributes: true, attributeFilter: ['lang'] });
  // Back button: a page kept from before the change follows the new choice.
  addEventListener('pageshow', event => { if (event.persisted && saved() !== isDark()) set(saved()); });
})();
