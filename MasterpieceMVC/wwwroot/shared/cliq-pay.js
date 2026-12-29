/* Pay through CliQ (JoPACC sandbox).
   The server decides the amount and talks to JoPACC (CheckoutController); this file only calls its two MVC actions
   with the anti-forgery token: start (send the request to CliQ), then confirm (JoPACC status → payment recorded).
   onStep receives "sending", "confirming", then "paid". */
(function () {
  'use strict';
  async function post(path, fields) {
    const server = window.RafiqServerData || {};
    const response = await fetch(path, {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
      body: new URLSearchParams({ __RequestVerificationToken: server.token || '', ...fields })
    });
    const text = await response.text();
    if (!response.ok) throw new Error(text && text.length < 300 ? text : 'The payment could not be completed. No money was taken.');
    try { return JSON.parse(text); } catch (e) { throw new Error('Your session ended. Sign in again, then pay.'); }
  }
  async function pay(kind, target, onStep) {
    onStep && onStep('sending');
    const started = await post('/parent/checkout/start', { kind, target: target || '' });
    onStep && onStep('confirming', started);
    const paid = await post('/parent/checkout/confirm', { messageId: started.messageId });
    onStep && onStep('paid', paid);
    return { ...paid, messageId: started.messageId, instructionId: started.instructionId, environment: started.environment };
  }
  // The second way to pay: a copy of the form in Views/Parent/_PayPalForm.cshtml, or null when the site has no PayPal keys.
  // The server prices it again; the dollars here are only shown. exact: a price that is already in dollars.
  function payPal(kind, target, dinars, say, exact) {
    const made = document.getElementById('payPalForm'); if (!made) return null;
    const form = made.content.firstElementChild.cloneNode(true), button = form.querySelector('button'), dollars = '$' + (exact ?? Math.round(dinars * made.dataset.rate / 10 + 1e-6) / 100).toFixed(2);
    form.elements.kind.value = kind; form.elements.target.value = target || '';
    button.textContent = say('Pay with PayPal', 'ادفعوا بـ PayPal');
    form.querySelector('small').textContent = say('PayPal takes dollars: ' + dollars, 'PayPal بياخذ بالدولار: ' + dollars);
    form.addEventListener('submit', () => { button.disabled = true; button.textContent = say('Opening PayPal…', 'عم نفتح PayPal…'); });
    window.addEventListener('pageshow', e => { if (e.persisted) location.reload(); }, { once: true });
    return form;
  }
  window.RafiqCliQ = { pay, payPal };
})();
