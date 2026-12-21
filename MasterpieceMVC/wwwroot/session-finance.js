/* Session payments through CliQ (JoPACC sandbox, shared/cliq-pay.js) and the finance view of bookings.
   The server records the payment after JoPACC confirms it; no real money moves in the sandbox. */
(() => {
  'use strict';
  const read = (key, fallback) => {
    try { return JSON.parse(RafiqData.getItem(key)) ?? fallback; }
    catch { return fallback; }
  };
  const save = (key, value) => RafiqData.setItem(key, JSON.stringify(value));
  const money = n => `${Number(n || 0).toFixed(2)} JOD`;
  const round = n => Math.round(n * 100) / 100;
  const rate = () => {
    const n = Number(read('rafiqCommissionRate', 10));
    return Number.isFinite(n) && n >= 0 && n <= 100 ? n : 10;
  };
  function reconcile() {
    const bookings = read('rafiqBookings', []);
    let changed = false;
    bookings.forEach(b => {
      if (!b.sessionPayment) return;
      const p = b.sessionPayment;
      if (b.status === 'cancelled' && p.status === 'paid' && p.payoutStatus !== 'transferred') {
        p.refundRecipientId=p.payerId||b.createdBy||b.parentId;p.refundTo='original_payment_method';p.status = 'refund_pending'; p.payoutStatus = 'blocked'; changed = true;
      }
      if (b.status === 'completed' && p.status === 'paid' && p.payoutStatus === 'held') {
        p.payoutStatus = 'pending'; changed = true;
      }
    });
    if (changed) save('rafiqBookings', bookings);
    return bookings;
  }
  Object.assign(window.RafiqHomeArabic = window.RafiqHomeArabic || {}, {
    'Pay before your session': 'ادفعوا قبل الجلسة',
    'CliQ · JoPACC sandbox': 'كليك · بيئة JoPACC التجريبية',
    'Your appointment is confirmed once CliQ confirms the payment. No real money moves in the sandbox.': 'موعدكم بيتأكد لما كليك يأكّد الدفع. ما في مصاري حقيقية بتتحرك بالبيئة التجريبية.',
    'I understand this payment goes through the JoPACC sandbox.': 'بفهم إنه هالدفع بيصير على بيئة JoPACC التجريبية.',
    'Awaiting payment': 'بانتظار الدفع', 'Back': 'رجوع',
    'Sending the request to CliQ...': 'عم نبعت الطلب لكليك...', 'Waiting for JoPACC to confirm...': 'عم نستنى تأكيد JoPACC...',
    'Paid. Reference: ': 'تم الدفع. الرقم المرجعي: '
  });
  // bookingId: the appointment being paid. Resolves with the recorded payment, or null if the family went back.
  function checkout(amount, details = {}, bookingId = '') {
    return new Promise(resolve => {
      const price = Number(amount);
      if (!Number.isFinite(price) || price < 0 || !bookingId || !window.RafiqCliQ) { resolve(null); return; }
      const dialog = document.createElement('dialog');
      dialog.className = 'sf-dialog';
      dialog.innerHTML = `<form method="dialog"><h2>Pay before your session</h2><p>CliQ · JoPACC sandbox</p><strong class="sf-amount">${money(price)}</strong><p>Your appointment is confirmed once CliQ confirms the payment. No real money moves in the sandbox.</p><label><input type="checkbox" required> I understand this payment goes through the JoPACC sandbox.</label><p role="status" class="sf-message">Awaiting payment</p><div class="sf-actions"><button type="button" data-cancel>Back</button><button type="submit" data-pay>Pay ${money(price)} · CliQ</button></div></form>`;
      dialog.setAttribute('aria-label', 'Pay with CliQ');
      const summary = document.createElement('dl'); summary.className = 'sf-checkout-summary';
      for (const [label, value] of Object.entries(details)) { const dt = document.createElement('dt'), dd = document.createElement('dd'); dt.textContent = label; dd.textContent = String(value); dd.setAttribute('data-user-content', ''); summary.append(dt, dd); }
      dialog.querySelector('.sf-amount').after(summary);
      const message = dialog.querySelector('.sf-message'), payButton = dialog.querySelector('[data-pay]'), back = dialog.querySelector('[data-cancel]');
      let settled = false, busy = false;
      const finish = value => { if (settled) return; settled = true; clearTimeout(timeout); dialog.close(); dialog.remove(); resolve(value); };
      const timeout = setTimeout(() => { if (!busy) finish(null); }, 10 * 60 * 1000);
      back.onclick = () => { if (!busy) finish(null); };
      dialog.addEventListener('cancel', e => { e.preventDefault(); if (!busy) finish(null); });
      dialog.querySelector('form').onsubmit = async e => {
        e.preventDefault();
        if (busy) return;
        busy = true; payButton.disabled = true; back.disabled = true;
        try {
          const paid = await window.RafiqCliQ.pay('session', bookingId, step => {
            if (step === 'sending') message.textContent = 'Sending the request to CliQ...';
            if (step === 'confirming') message.textContent = 'Waiting for JoPACC to confirm...';
          });
          message.textContent = 'Paid. Reference: ' + paid.reference;
          finish({ payerId: paid.payerId, payerName: window.RafiqFamily?.actor().name || 'Caregiver', refundTo: 'original_payment_method',
            provider: 'cliq', status: 'paid', amount: Number(paid.amount), commissionRate: Number(paid.commissionRate),
            commission: Number(paid.commission), specialistNet: Number(paid.specialistNet), payoutStatus: paid.payoutStatus || 'held',
            reference: paid.reference, paidAt: paid.paidAt, isSandbox: true });
        } catch (error) {
          message.textContent = error.message;
          busy = false; payButton.disabled = false; back.disabled = false;
        }
      };
      document.body.append(dialog); dialog.showModal();
    });
  }
  window.RafiqFinance = { checkout, reconcile, money };

  function panel() {
    reconcile();
    const admin = location.pathname.endsWith('/billing-management.html');
    if (admin) return; // Admin finance has its own unified workspace.
    const doctor = location.pathname.endsWith('/earnings.html');
    const parent = location.pathname.endsWith('/bookings.html');
    if (!admin && !doctor && !parent) return;
    const profile = read('rafiqSpecialistProfile', null);
    if (doctor && (!profile || profile.status !== 'approved')) return;
    const host = doctor ? document.getElementById('earningsView') : document.querySelector('main');
    if (!host) return;
    const section = document.createElement('section'); section.className = 'sf-panel';
    host.prepend(section);
    const text = (tag, value, target) => { const e = document.createElement(tag); e.textContent = value; target.append(e); return e; };
    function render() {
      section.replaceChildren();
      text('h2', admin ? 'Session payments & settlements' : doctor ? 'Your session settlements' : 'Session payment status', section);
      text('p', 'Demo records only. Orange Money is not connected. Gateway fees are not included. Cancelled sessions require a full demo refund.', section);
      if (admin) {
        const label = text('label', 'Commission for new bookings (%) ', section);
        const input = document.createElement('input'); Object.assign(input, {type:'number', min:'0', max:'100', step:'0.1', value:String(rate())}); label.append(input);
        const button = text('button', 'Save commission', section);
        button.onclick = () => { if (!input.checkValidity() || input.value === '') { input.reportValidity(); return; } save('rafiqCommissionRate', Number(input.value)); button.textContent = 'Saved'; };
      }
      let rows = reconcile().filter(b => b.sessionPayment);
      if (doctor) rows = rows.filter(b => b.specialistId === profile.id);
      if (!rows.length) { text('p', 'No demo session payments yet. New paid bookings will appear here.', section); return; }
      const paid = rows.filter(b => b.sessionPayment.status === 'paid');
      const due = paid.filter(b => b.status === 'completed' && b.sessionPayment.payoutStatus === 'pending');
      const transferred = paid.filter(b => b.sessionPayment.payoutStatus === 'transferred');
      const total = (items, key) => money(items.reduce((sum,b) => sum + b.sessionPayment[key], 0));
      text('p', `Awaiting transfer: ${total(due,'specialistNet')} · Transferred: ${total(transferred,'specialistNet')}` + (admin ? ` · Earned commission: ${total(paid.filter(b => b.status === 'completed'),'commission')}` : ''), section);
      const wrap = document.createElement('div'); wrap.className = 'sf-scroll'; section.append(wrap);
      const table = document.createElement('table'); wrap.append(table);
      const head = document.createElement('tr'); table.append(head);
      ['Booking / specialist','Session','Payment','Total','Commission','Doctor net','Settlement','Action'].forEach(v => text('th',v,head));
      rows.forEach(b => {
        const p = b.sessionPayment;
        const tr = document.createElement('tr'); table.append(tr);
        [b.id + ' / ' + b.specialistName, b.status, p.status.replaceAll('_',' '), money(p.amount), `${money(p.commission)} (${p.commissionRate}%)`, money(p.specialistNet), p.payoutStatus.replaceAll('_',' ')].forEach(v => text('td',v,tr));
        const action = document.createElement('td'); tr.append(action);
        if (admin && b.status === 'completed' && p.status === 'paid' && p.payoutStatus === 'pending') {
          const button = text('button','Record demo transfer',action);
          button.onclick = () => update(b.id, x => { x.payoutStatus = 'transferred'; x.transferredAt = new Date().toISOString(); });
        }
        if (admin && p.status === 'refund_pending') {
          const button = text('button','Record full demo refund',action);
          button.onclick = () => update(b.id, x => { x.status = 'refunded'; x.refundedAt = new Date().toISOString(); x.payoutStatus = 'void'; });
        }
        if (p.status === 'paid' && b.status !== 'completed' && b.status !== 'cancelled') text('span','Held until session completion',action);
        if (b.status === 'cancelled' && p.payoutStatus === 'transferred') text('span','Manual review: already transferred',action);
      });
    }
    function update(id, mutate) {
      const list = reconcile(); const b = list.find(x => x.id === id);
      if (!b) return;
      mutate(b.sessionPayment); save('rafiqBookings',list); render();
    }
    render();
    window.addEventListener('storage', render);
    window.addEventListener('rafiq-finance-change', render);
    window.addEventListener('focus', render);
  }
  document.addEventListener('DOMContentLoaded', panel);
})();
