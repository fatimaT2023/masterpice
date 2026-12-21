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
  window.RafiqCliQ = { pay };
})();
