/* Rafiq's AI tools around a session (AiToolsController, local Ollama models on the server).
   Shared helpers: POST a form with the anti-forgery token and read the JSON answer,
   plus the current language and a small "AI is working" note. */
(function () {
  'use strict';
  const lang = () => (document.documentElement.lang === 'ar' ? 'ar' : 'en');
  const t = (en, ar) => (lang() === 'ar' ? ar : en);
  async function post(path, fields) {
    const server = window.RafiqServerData || {};
    const response = await fetch(path, {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
      body: new URLSearchParams({ __RequestVerificationToken: server.token || '', lang: lang(), ...fields })
    });
    const text = await response.text();
    if (!response.ok) throw new Error(text && text.length < 300 ? text : t('Rafiq could not finish this. Please try again.', 'رفيق ما قدر يكمّل. جرّبوا مرة ثانية.'));
    try { return JSON.parse(text); } catch (e) { throw new Error(t('Your session ended. Sign in again.', 'انتهت الجلسة. سجّلوا الدخول مرة ثانية.')); }
  }
  function el(tag, className, text) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text != null) node.textContent = text;
    return node;
  }
  // A status line that counts the seconds while the local model works.
  function working(status, message) {
    const started = Date.now();
    const tick = () => { status.textContent = message + ' (' + Math.round((Date.now() - started) / 1000) + 's)'; };
    tick();
    const timer = setInterval(tick, 1000);
    return () => clearInterval(timer);
  }
  window.RafiqAiTools = { post, lang, t, el, working };
})();
