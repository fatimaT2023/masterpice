/* Specialist workspace polish, loaded with the side bar (StaffNav) on every specialist page:
   - the last English words in the Arabic view (week days, "1 case", session type) and
     internal booking codes hidden from view;
   - the shared next-step toast and header style. */
(() => {
  'use strict';
  const ar = () => (document.documentElement.lang || 'ar') !== 'en';
  const here = document.currentScript?.src || location.href;
  // Shared toast + header look from the parent cycle
  for (const [tag, file] of [['script', '../parent/next-step-toast.js'], ['link', '../parent/next-step-toast.css'], ['link', 'specialist-unified.css']]) {
    if (document.querySelector((tag === 'script' ? 'script[src*="' : 'link[href*="') + file.split('/').pop() + '"]')) continue;
    const e = document.createElement(tag); if (tag === 'script') e.src = new URL(file, here).href; else { e.rel = 'stylesheet'; e.href = new URL(file, here).href; } document.head.append(e);
  }
  const WORDS = { Sunday: 'الأحد', Monday: 'الاثنين', Tuesday: 'الثلاثاء', Wednesday: 'الأربعاء', Thursday: 'الخميس', Friday: 'الجمعة', Saturday: 'السبت', Available: 'متاح', Unavailable: 'غير متاح', Scheduled: 'مجدول', 'In-person': 'حضوري', Online: 'عن بُعد', online: 'عن بُعد' };
  const orig = new WeakMap();
  function words() {
    const w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT); let n; const nodes = [];
    while ((n = w.nextNode())) nodes.push(n);
    for (const node of nodes) {
      const el = node.parentElement; if (!el || el.closest('script,style,textarea,select,input')) continue;
      const s = node.textContent, t = s.trim(); if (!t) continue;
      if (ar()) {
        let next = s;
        if (WORDS[t]) next = s.replace(t, WORDS[t]);
        else if (/^(\d+) cases?$/.test(t)) next = s.replace(t, t.replace(/^(\d+) cases?$/, '$1 ' + 'حالة'));
        else if (/\b(In-person|Online)\b/.test(t) && /\d{4}-\d{2}-\d{2}/.test(t)) next = s.replace(/In-person/g, 'حضوري').replace(/Online/g, 'عن بُعد');
        if (next !== s) { if (!orig.has(node)) orig.set(node, s); node.textContent = next; }
      } else if (orig.has(node)) { node.textContent = orig.get(node); orig.delete(node); }
      // Internal booking codes mean nothing to the specialist
      if (/^(demo|showcase)[-_][\w-]+$/.test(t) && !el.children.length && !el.closest('a,button,option')) el.classList.add('sp-code');
    }
  }
  // The fictional "Adam" follow-up example is only useful when the specialist has no real families yet.
  function example() {
    const ex = document.getElementById('careLongTermExample'); if (!ex) return;
    let real = false; try { const me = sessionStorage.getItem('rafiqSpecialistId'); real = JSON.parse(RafiqData.getItem('rafiqBookings') || '[]').some(b => b?.specialistId === me); } catch {}
    ex.hidden = real;
  }
  let busy = false;
  const run = () => { if (busy) return; busy = true; try { words(); example(); } catch {} finally { setTimeout(() => { busy = false; }, 0); } };
  let timer = 0; const later = ms => { clearTimeout(timer); timer = setTimeout(run, ms); };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', () => later(60)); else later(60);
  addEventListener('load', () => { later(150); setTimeout(run, 900); });
  new MutationObserver(() => later(150)).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  const watch = () => document.body && new MutationObserver(m => { if (!busy && m.some(r => r.addedNodes.length)) later(250); }).observe(document.body, { childList: true, subtree: true });
  if (document.body) watch(); else document.addEventListener('DOMContentLoaded', watch);
})();
