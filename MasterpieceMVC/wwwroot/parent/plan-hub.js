/* "My plan and payments": the family's plan, what each plan gives, the payments, and who manages them.
   Plus starts on the Payment page (CliQ); here the family can only choose whether it renews. ?family= opens another family's plan. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const K = window.RafiqServicesKit, S = window.RafiqSpecialists, M = window.RafiqMembership, F = window.RafiqFamily, { el, svg } = K, { say, button } = S;
  const root = document.getElementById('planHub'); let message = '', bad = false, busy = false, allPays = false;
  const day = value => new Date(value).toLocaleDateString(S.locale(), { day: 'numeric', month: 'long', year: 'numeric' }), jod = n => say(Number(n || 0) + ' JOD', Number(n || 0) + ' دينار');
  const bdi = text => { const b = el('bdi', '', text); return b; };
  if (!window.RafiqSetup.readChildren().length) { location.href = 'Onboarding'; return; }

  // Runs a change, waits for the server, and puts the page's copy back if it was not kept.
  async function keep(keys, change, done) {
    if (busy) return; busy = true; const old = keys.map(k => RafiqData.getItem(k)); document.getElementById('rafiqSaveError')?.remove();
    try { change(); if (await RafiqData.saved() === false || document.getElementById('rafiqSaveError')) throw Error('save'); message = done; bad = false; }
    catch {
      document.getElementById('rafiqSaveError')?.remove(); keys.forEach((k, i) => { try { old[i] === null ? RafiqData.removeItem(k) : RafiqData.setItem(k, old[i]); } catch { /* Reloading shows what is saved. */ } });
      message = say('This was not saved. Reload the page and try again.', 'ما انحفظ. حدّثوا الصفحة وجرّبوا مرة ثانية.'); bad = true;
    }
    busy = false; draw();
  }
  function askRenewal(stop, until) {
    const yes = button('screen-flow-primary', stop ? say('Stop the renewal', 'وقّفوا التجديد') : say('Turn it on', 'شغّلوه'), () => { d.close(); keep(['rafiqFamilyMemberships', 'rafiqSubscriptions'], () => M.renewal(stop), stop ? say('Renewal is off.', 'التجديد وقف.') : say('Renewal is on.', 'التجديد شغّال.')); });
    const actions = el('div', 'ap-actions'); actions.append(yes, button('screen-flow-secondary', say('Go back', 'ارجعوا'), () => d.close()));
    const d = S.dialog(stop ? say('Stop renewing Plus?', 'نوقف تجديد Plus؟') : say('Renew Plus?', 'نجدد Plus؟'), [el('p', '', stop ? say('Your family keeps Plus until ' + until + '. All records stay saved.', 'Plus بيضل معكم لحد ' + until + '. وكل السجلات بتضل محفوظة.') : say('Your plan will be marked to renew after ' + until + '.', 'خطتكم بتنحسب للتجديد بعد ' + until + '.')), actions]);
  }
  function upgrade() {
    sessionStorage.setItem('rafiqSelectedPlan', JSON.stringify({ id: 'plus', name: 'RAFIQ Plus', price: M.config.price, currency: 'JOD', familyId: M.familyId(), billing: 'monthly' })); location.href = 'Payment';
  }

  function card(plus, state, until) {
    const mine = plus === state.active, box = el('section', 'cr-card pl-card' + (plus ? ' is-plus' : '')), name = el('div', 'pl-name'), price = el('div', 'pl-price'), list = el('ul', 'pl-list'), c = M.config;
    name.append(el('h2', '', plus ? say('Plus', 'Plus') : say('Free', 'المجاني'))); if (mine) name.append(el('span', 'ap-pill is-good', say('Your plan', 'خطتكم')));
    price.append(el('strong', '', String(plus ? c.price : 0)), el('span', '', say('JOD a month, for the whole family', 'دينار بالشهر، لكل العيلة')));
    const lines = plus
      ? [say('Up to ' + c.plusChildren + ' children', 'لحد ' + c.plusChildren + ' أطفال'), say('The daily activity, and more for the same age', 'النشاط اليومي، وأنشطة أكتر لنفس العمر'), say(c.plusAI + ' questions a day for Rafiq', c.plusAI + ' سؤال باليوم لرفيق'), say('Reminders on the home page', 'تذكيرات على الصفحة الرئيسية')]
      : [say('One child', 'طفل واحد'), say('One activity a day', 'نشاط واحد باليوم'), say(c.freeAI + ' questions a day for Rafiq', c.freeAI + ' أسئلة باليوم لرفيق')];
    for (const text of lines) { const li = el('li'); li.innerHTML = svg('check', 20); li.append(el('span', '', text)); list.append(li); }
    box.append(name, price, list);
    if (plus && !state.active && state.canManage) box.append(button('screen-flow-primary', say('Upgrade to Plus', 'رقّوا لـPlus'), upgrade));
    if (plus && state.active && state.canManage) { const stop = !state.record.cancelAtPeriodEnd; box.append(button('screen-flow-secondary', stop ? say('Stop the renewal', 'وقّفوا التجديد') : say('Turn renewal back on', 'رجّعوا التجديد'), () => askRenewal(stop, until))); }
    return box;
  }
  function payments(id) {
    const box = el('section', 'cr-card'), rows = el('div', 'pl-pays'), me = F.owner(), bookings = S.stored('rafiqBookings') || [];
    const all = (S.stored('rafiqPayments') || []).filter(p => p.type === 'session' ? p.payerId === me : p.familyId === id).sort((a, b) => new Date(b.paidAt || b.createdAt || 0) - new Date(a.paidAt || a.createdAt || 0));
    box.append(el('h2', 'ac-title', say('Payments', 'الدفعات')), rows);
    if (!all.length) { rows.append(el('p', '', say('No payments yet. Sessions and Plus payments will be listed here.', 'ما في دفعات لسا. دفعات الجلسات وPlus بتظهر هون.'))); return box; }
    for (const p of all.slice(0, allPays ? undefined : 4)) {
      const row = el('div', 'pl-pay'), text = el('div'), i = el('span', 'ac-icon'), b = bookings.find(x => x.id === p.bookingId), session = p.type === 'session', at = p.paidAt || p.createdAt, back = /refund/i.test(p.status || '');
      i.innerHTML = svg(session ? 'calendar' : 'star', 20); const title = el('strong', '', session ? say('Session', 'جلسة') : 'Rafiq Plus'); if (b) title.append(say(' with ', ' مع '), bdi(S.nameOf(S.of(b))));
      const small = el('small', '', at ? day(at) : ''); if (p.reference) small.append(' · ', bdi(p.reference)); text.append(title, small); row.append(i, text); if (back) row.append(el('span', 'ap-pill is-calm', say('Returned', 'رجعت'))); row.append(el('b', '', jod(p.amount))); rows.append(row);
    }
    if (all.length > 4) box.append(button('sp-link', allPays ? say('Show less', 'اعرضوا أقل') : say('Show all ' + all.length, 'اعرضوا الكل (' + all.length + ')'), () => { allPays = !allPays; draw(); }));
    return box;
  }
  function familyPart(state) {
    const id = state.familyId, w = F.family(id), manager = F.user(w.billingOwnerId), me = F.owner(), box = el('div', 'pl-family'), who = el('p');
    who.append(say('Managed by ', 'بيدير الخطة: '), bdi(manager?.fullName || manager?.email || say('the main parent', 'صاحب الحساب الأساسي')), w.billingOwnerId === me ? say(' (you)', ' (أنتم)') : ''); box.append(el('h2', '', say('Who manages the plan', 'مين بيدير الخطة')), who);
    if (!state.canManage) box.append(el('p', 'ac-soft', w.billingPaused ? say('Changes are paused for now. Contact support if you need help.', 'التغيير موقف حالياً. تواصلوا مع الدعم إذا بتحتاجوا مساعدة.') : say('Plus is shared with you. Only this person can change it.', 'مزايا الخطة مشتركة معكم، بس هالشخص لحاله بيقدر يغيّرها.')));
    const keys = ['rafiqFamilyBillingTransfers', 'rafiqFamilies', 'rafiqNotifications'], pending = F.array('rafiqFamilyBillingTransfers').filter(t => t.familyId === id && t.status === 'pending');
    for (const t of pending) {
      if (t.to !== me) { box.append(el('p', 'ac-soft', say('Waiting for the other person to accept.', 'بانتظار موافقة الشخص الثاني.'))); continue; }
      const row = el('div', 'ap-actions'); row.append(button('screen-flow-primary', say('Accept', 'موافقين'), () => keep(keys, () => F.respondBilling(t.id, true), say('You manage the plan now.', 'صرتوا أنتم بتديروا الخطة.'))), button('screen-flow-secondary', say('No, thanks', 'لا، شكراً'), () => keep(keys, () => F.respondBilling(t.id, false), say('The request was declined.', 'انرفض الطلب.')))); box.append(el('p', '', say('You were asked to manage this plan.', 'انطلب منكم تديروا هالخطة.')), row);
    }
    const others = state.canManage ? F.members(id).filter(u => u.id !== me) : [];
    if (others.length && !pending.length) {
      const form = el('form', 'pl-form'), label = el('label', '', say('Hand it to someone else', 'سلّموها لشخص ثاني')), pick = el('select'), send = el('button', 'screen-flow-secondary', say('Send the request', 'ابعتوا الطلب')); send.type = 'submit';
      for (const u of others) { const o = el('option', '', u.fullName || u.email); o.value = u.id; pick.append(o); } label.append(pick); form.append(label, send);
      form.onsubmit = e => { e.preventDefault(); keep(keys, () => F.proposeBilling(pick.value, id), say('Sent. They need to accept it first.', 'انبعت. لازم يوافق أول.')); }; box.append(form);
    }
    return box;
  }
  function draw() {
    document.title = say('My plan and payments | RAFIQ', 'خطتي والمدفوعات | رفيق');
    const state = M.state(), until = state.record ? day(state.record.expiresAt) : '', head = el('header', 'ac-head'), words = el('div'), facts = el('div', 'pl-facts');
    words.append(el('h1', '', say('My plan and payments', 'خطتي والمدفوعات')), el('p', '', state.active ? say('Your family is on Plus.', 'عيلتكم على خطة Plus.') : say('Your family is on the Free plan.', 'عيلتكم على الخطة المجانية.')));
    const fact = (a, b) => { const x = el('div'); x.append(el('span', '', a), el('strong', '', b)); facts.append(x); };
    fact(say('Questions left today', 'أسئلة باقية اليوم'), say(M.remaining() + ' of ' + state.aiLimit, M.remaining() + ' من ' + state.aiLimit)); if (state.active) fact(state.record.cancelAtPeriodEnd ? say('Plus ends on', 'Plus بيخلص') : say('Paid until', 'مدفوع لحد'), until); head.append(words, facts);
    const parts = [head], spaces = [...new Set(['family_' + F.owner(), ...window.RafiqSetup.readChildren().map(c => F.familyId(c))])];
    if (spaces.length > 1) {
      const form = el('div', 'pl-form'), label = el('label', '', say('Which family?', 'أي عيلة؟')), pick = el('select');
      for (const s of spaces) { const o = el('option', '', s === 'family_' + F.owner() ? say('My family', 'عيلتي') : F.user(F.family(s).ownerId)?.fullName || say('Another family', 'عيلة ثانية')); o.value = s; pick.append(o); }
      pick.value = state.familyId; pick.onchange = () => { location.href = 'Subscription?family=' + encodeURIComponent(pick.value); }; label.append(pick); form.append(label); parts.push(form);
    }
    if (message) { const line = el('p', bad ? 'bk-error' : 'ap-said', message); line.setAttribute('role', 'status'); parts.push(line); }
    const cards = el('div', 'pl-cards'); cards.append(card(false, state, until), card(true, state, until));
    const both = el('p', 'pl-both'); both.append(el('strong', '', say('With both plans:', 'بالخطتين:')), say('all your records, booking specialists, messages and reports. Each session is paid for on its own.', 'كل سجلاتكم، والحجز مع المختصين، والرسائل، والتقارير. وكل جلسة بتندفع لحالها.'));
    const low = el('div', 'pl-low'), help = el('section', 'cr-card'), list = el('div', 'ac-questions is-one'); help.append(el('h2', 'ac-title', say('Good to know', 'شغلات بتهمكم')), list);
    for (const [q, a] of [
      [say('Is any real money charged?', 'في خصم مصاري حقيقي؟'), say('No. Payments go through CliQ on the JoPACC test system, so no real money moves.', 'لا. الدفع بيمشي عن طريق كليك على نظام جوباك التجريبي، فما بينخصم إشي حقيقي.')],
      [say('What happens when Plus ends?', 'شو بصير لما يخلص Plus؟'), say('You go back to Free. Your children’s pages and records stay saved.', 'بترجعوا للمجاني. وصفحات أطفالكم وسجلاتهم بتضل محفوظة.')],
      [say('Does Plus include sessions?', 'الجلسات محسوبة مع Plus؟'), say('No. You pay for each session when the specialist accepts it.', 'لا. بتدفعوا لكل جلسة لما المختص يقبلها.')]
    ]) { const d = el('details'); d.append(el('summary', '', q), el('p', '', a)); list.append(d); }
    const pays = payments(state.familyId); pays.append(familyPart(state)); low.append(pays, help); parts.push(cards, both, low); root.replaceChildren(...parts);
  }
  root.dataset.noTranslate = '';
  try { draw(); } catch { root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); return; }
  K.onLang(() => { message = ''; draw(); });
});
