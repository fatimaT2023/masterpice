/* Side bar of the specialist and admin pages: opening the panels, the small numbers, language and log out.
   The menu itself is written in C# (Services/StaffMenu.cs). */
(() => {
  'use strict';
  const nav = document.getElementById('staffNav'); if (!nav) return;
  document.body.dataset.specialistLanguageInSettings = 'true'; // the language switch is in the account panel
  const areas = [...nav.querySelectorAll('li[data-area]')], shade = nav.querySelector('.sn-shade');
  const phone = matchMedia('(max-width:950px)');
  let open = null, timer = 0;

  function show(area) {
    clearTimeout(timer);
    if (open === area) return;
    open = area;
    areas.forEach(a => { a.classList.toggle('is-open', a === area); a.querySelector('.sn-icon').setAttribute('aria-expanded', String(a === area)); });
    nav.classList.toggle('is-open', !!area);
    shade.hidden = !(area && phone.matches);
  }
  const later = (area, ms) => { clearTimeout(timer); timer = setTimeout(() => show(area), ms); };

  // Mouse: stop on an icon and its panel opens; leave and it closes. The short wait keeps a passing mouse quiet.
  areas.forEach(area => {
    area.addEventListener('pointerenter', e => { if (e.pointerType === 'mouse' && !phone.matches) later(area, open ? 110 : 60); });
    // Finger, or a phone: the first touch opens the pages instead of leaving.
    let touch = false;
    const icon = area.querySelector('.sn-icon');
    icon.addEventListener('pointerdown', e => { touch = e.pointerType !== 'mouse'; });
    icon.addEventListener('click', e => { if (!touch && !phone.matches) return; touch = false; e.preventDefault(); show(open === area ? null : area); });
    // Keyboard: Tab reaches the icon, then the pages of its panel.
    area.addEventListener('focusin', e => { if (!phone.matches && e.target.matches(':focus-visible')) show(area); });
  });
  nav.addEventListener('pointerleave', e => { if (e.pointerType === 'mouse' && !phone.matches) later(null, 220); });
  nav.addEventListener('focusout', e => { if (e.relatedTarget && !nav.contains(e.relatedTarget)) show(null); });
  document.addEventListener('pointerdown', e => { if (open && !nav.contains(e.target)) show(null); });
  shade.addEventListener('click', () => show(null));
  document.addEventListener('keydown', e => { if (e.key === 'Escape' && open) { const icon = open.querySelector('.sn-icon'); show(null); if (nav.contains(document.activeElement)) icon.focus({ preventScroll: true }); } });
  phone.addEventListener('change', () => show(null));

  // Small numbers: RafiqStaffNav.count('Messages', 2, 'Unread messages')
  function count(page, n, title) {
    document.querySelectorAll('[data-count="' + page + '"]').forEach(b => { b.hidden = !n; b.dataset.n = n; b.textContent = n > 9 ? '9+' : String(n || ''); if (title) b.title = title; });
    areas.forEach(area => {
      const sum = area.querySelector('[data-sum]'); if (!sum) return;
      const total = [...area.querySelectorAll('[data-count]')].reduce((t, b) => t + (+b.dataset.n || 0), 0);
      sum.hidden = !total; sum.textContent = total > 9 ? '9+' : String(total || '');
    });
  }
  window.RafiqStaffNav = { count };

  // The language buttons: in the account panel, and on the settings page.
  const paint = () => document.querySelectorAll('[data-sn-language]').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.snLanguage === (document.documentElement.lang || 'en'))));
  document.addEventListener('click', e => { const b = e.target.closest?.('[data-sn-language]'); if (b) window.RafiqLanguage?.setLanguage(b.dataset.snLanguage); });
  new MutationObserver(paint).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] }); paint(); addEventListener('DOMContentLoaded', paint);

  // Phones: the open page is always in sight in the row of tabs.
  addEventListener('load', () => { const tabs = document.querySelector('.sn-tabs'), here = tabs?.querySelector('[aria-current]'); if (here) tabs.scrollLeft += here.getBoundingClientRect().left - tabs.getBoundingClientRect().left - 60; });

  const dialog = document.getElementById('snDialog');
  nav.querySelectorAll('[data-sn-leave]').forEach(b => b.addEventListener('click', () => { show(null); dialog.returnValue = ''; dialog.showModal(); }));
  dialog.addEventListener('close', () => { if (dialog.returnValue === 'leave') window.RafiqLogout(); });
  dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });
})();
