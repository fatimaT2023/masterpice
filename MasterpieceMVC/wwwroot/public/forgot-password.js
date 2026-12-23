/* Forgot password: asks for the reset link by e-mail and sets the new password (AccountController).
   Texts are written in English; shared/site-language.js shows them in Arabic. The baby is login-baby.js. */
(() => {
  'use strict';
  const $ = id => document.getElementById(id);
  const card = $('recoveryCard'), baby = $('baby'), email = $('email'), first = $('newPassword'), again = $('confirmNewPassword');
  const steps = { requestState: 1, successState: 2, resetState: 3, resetSuccessState: 4 };
  const link = new URLSearchParams(location.search);          // opened from the e-mail: ?uid=...&token=...
  let current = 'requestState', address = '', busy = false, waitTimer = 0;

  // ---------- which part is showing ----------
  function show(id, focus = true) {
    current = id;
    Object.keys(steps).forEach(key => { $(key).hidden = key !== id; });
    card.dataset.step = steps[id];
    if (focus) { $(id).querySelector('h2').focus({ preventScroll: true }); if (innerWidth <= 900) card.scrollIntoView({ block: 'nearest' }); }
    react();
  }
  // Looks at the email box, covers his eyes for the password, peeks when it is shown, laughs when it is done.
  function react() {
    const active = document.activeElement, field = active?.dataset?.shows ? $(active.dataset.shows) : active;
    const state = current === 'resetSuccessState' ? 'success'
      : field === first || field === again ? (field.type === 'password' ? 'cover-eyes' : 'peek')
      : field === email ? 'watching' : 'idle';
    if (baby.dataset.state !== state) baby.dataset.state = state;
  }
  document.addEventListener('focusin', react);
  document.addEventListener('focusout', () => queueMicrotask(react));

  // ---------- helpers ----------
  function problem(input, message = '') {
    $(input.id + 'Error').textContent = message;
    if (message) input.setAttribute('aria-invalid', 'true'); else input.removeAttribute('aria-invalid');
    return !message;
  }
  function status(id, message = '', good = false) { $(id).textContent = message; $(id).classList.toggle('is-good', good); }
  async function post(path, fields) {
    try {
      const r = await fetch(path, { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: window.RafiqServerData.token, ...fields }) });
      return { status: r.status, text: await r.text() };
    } catch { return { status: 0, text: '' }; }
  }
  // One request at a time; the button says what is happening.
  async function working(button, label, job) {
    if (busy) return;
    const text = button.firstElementChild, before = text.textContent;
    busy = true; button.disabled = true; text.textContent = label;
    try { return await job(); } finally { busy = false; button.disabled = false; text.textContent = before; }
  }
  const sendProblem = code => code === 429 ? 'A link was just requested. Wait a minute and try again.'
    : code === 400 ? 'Please enter a valid email address.' : "We couldn't send the email right now. Please try again later.";

  // ---------- 1 and 2: the link ----------
  const checkEmail = () => problem(email, /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.value.trim()) ? '' : 'Please enter a valid email address.');
  email.addEventListener('input', () => problem(email));
  $('forgotPasswordForm').addEventListener('submit', async event => {
    event.preventDefault();
    if (!checkEmail()) return email.focus();
    address = email.value.trim();
    const answer = await working($('sendResetButton'), 'Sending…', () => post('/public/forgot-password.html', { address }));
    if (!answer) return;
    if (answer.status !== 200) return void problem(email, sendProblem(answer.status));
    $('submittedEmail').textContent = address; status('resendStatus');
    show('successState'); wait();
  });
  // The server allows one link a minute for an address, so the button waits with it.
  function wait() {
    clearInterval(waitTimer);
    const end = Date.now() + 60000, button = $('resendButton'), clock = $('resendWait');
    const tick = () => { const left = Math.ceil((end - Date.now()) / 1000); button.disabled = left > 0; clock.textContent = left > 0 ? '0:' + String(Math.min(left, 59)).padStart(2, '0') : '↗'; if (left <= 0) clearInterval(waitTimer); };
    tick(); waitTimer = setInterval(tick, 500);
  }
  $('resendButton').addEventListener('click', async event => {
    const answer = await working(event.currentTarget, 'Sending…', () => post('/public/forgot-password.html', { address }));
    if (!answer) return;
    const sent = answer.status === 200;
    status('resendStatus', sent ? 'Sent again. Check your inbox.' : sendProblem(answer.status), sent);
    if (sent || answer.status === 429) wait();
  });
  document.querySelectorAll('[data-ask-again]').forEach(b => b.addEventListener('click', () => { clearInterval(waitTimer); show('requestState', false); email.focus(); }));

  // ---------- 3: the new password ----------
  const rules = { length: v => v.length >= 8, upper: v => /[A-Z]/.test(v), number: v => /\d/.test(v) };
  const strong = () => Object.values(rules).every(ok => ok(first.value));
  first.addEventListener('input', () => {
    document.querySelectorAll('[data-rule]').forEach(li => li.classList.toggle('is-met', rules[li.dataset.rule](first.value)));
    problem(first); status('resetStatus');
  });
  again.addEventListener('input', () => { problem(again); status('resetStatus'); });
  document.querySelectorAll('[data-shows]').forEach(button => button.addEventListener('click', () => {
    const input = $(button.dataset.shows), visible = input.type === 'password';
    input.type = visible ? 'text' : 'password';
    button.setAttribute('aria-pressed', String(visible));
    button.setAttribute('aria-label', visible ? 'Hide password' : 'Show password');
    react();
  }));
  $('resetPasswordForm').addEventListener('submit', async event => {
    event.preventDefault();
    const a = problem(first, strong() ? '' : 'Use 8 characters or more, with a capital letter and a number.');
    const b = problem(again, !again.value ? 'Please repeat the password.' : again.value === first.value ? '' : 'Passwords do not match.');
    if (!a) return first.focus();
    if (!b) return again.focus();
    const answer = await working($('resetPasswordButton'), 'Saving…', () => post('/public/reset-password', { uid: link.get('uid') || '', token: link.get('token') || '', password: first.value }));
    if (!answer) return;
    if (answer.status !== 200) return status('resetStatus', answer.text === 'link' ? 'This link has expired or was already used. Get a new one below.'
      : answer.text === 'password' ? 'Use 8 characters or more, with a capital letter and a number.' : "We couldn't save the password right now. Please try again later.");
    $('resetPasswordForm').reset();
    history.replaceState(null, '', location.pathname);          // the used link leaves the address bar
    show('resetSuccessState');
  });

  show(link.get('token') ? 'resetState' : 'requestState', false);
})();
