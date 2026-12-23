/* Register in steps: one small page at a time with Back / Next, so nothing needs scrolling.
   The fields, their checks (register.js, run on blur) and the POST to AccountController stay the same;
   this file only shows one group of fields at a time and checks that group before moving on. */
(() => {
'use strict';
const card = document.getElementById('registerCard'), form = document.getElementById('registerForm');
if (!card || !form) return;
const ar = () => document.documentElement.lang === 'ar';
const $ = id => document.getElementById(id);
const groups = [
  { key: 'role', en: 'Who are you?', ar: 'مين أنت؟', els: [card.querySelector('.role-section')], inputs: [] },
  { key: 'about', en: 'About you', ar: 'معلوماتك', els: [$('fullNameField'), $('emailField'), $('phoneField')], inputs: ['fullName', 'email', 'phone'] },
  { key: 'password', en: 'Your password', ar: 'كلمة المرور', els: [$('passwordField'), $('confirmPasswordField'), $('passwordStrength')], inputs: ['password', 'confirmPassword'] },
  { key: 'finish', en: 'Almost there', ar: 'آخر خطوة', els: [$('termsField'), $('verificationNote'), $('formStatus'), $('submitButton')], inputs: [] }
];
groups.forEach((g, i) => g.els.forEach(el => el && el.setAttribute('data-reg-step', i)));

// progress dots + Back/Next, placed under the card header
const bar = document.createElement('div');
bar.className = 'rg-progress';
bar.innerHTML = '<ol>' + groups.map((g, i) => `<li data-i="${i}"><span>${i + 1}</span><b data-en="${g.en}" data-ar="${g.ar}">${g.en}</b></li>`).join('') + '</ol>';
card.querySelector('.register-header').after(bar);
const nav = document.createElement('div');
nav.className = 'rg-nav';
nav.innerHTML = '<button type="button" class="rg-back"><span aria-hidden="true">‹</span> <b>Back</b></button><button type="button" class="rg-next"><b>Next</b> <span aria-hidden="true">›</span></button>';
form.after(nav);
const back = nav.querySelector('.rg-back'), next = nav.querySelector('.rg-next');

let step = 0;
function show(i, focus) {
  step = i;
  card.dataset.regStep = i;
  groups.forEach((g, k) => g.els.forEach(el => el && el.classList.toggle('rg-on', k === i)));
  bar.querySelectorAll('li').forEach((li, k) => { li.classList.toggle('is-done', k < i); li.classList.toggle('is-now', k === i); });
  const last = i === groups.length - 1;
  next.hidden = last;
  back.style.visibility = firstUsable() === i ? 'hidden' : 'visible';
  nav.classList.toggle('is-last', last);
  if (focus) {
    const first = groups[i].inputs.map($).find(Boolean) || groups[i].els.find(el => el)?.querySelector('button,input');
    first && setTimeout(() => first.focus({ preventScroll: true }), 60);
  }
  labels();
}
// the role step is skipped when it is hidden (an invited parent)
const firstUsable = () => groups.findIndex((g, i) => g.els.some(el => el) && (i > 0 || !card.querySelector('.role-section')?.hidden));
function okay(i) {
  let good = true;
  groups[i].inputs.forEach(id => {
    const input = $(id); if (!input) return;
    input.dispatchEvent(new FocusEvent('blur'));          // register.js checks the field on blur
    if (input.closest('.form-field')?.classList.contains('has-error')) good = false;
  });
  if (!good) groups[i].inputs.map($).find(x => x && x.closest('.form-field')?.classList.contains('has-error'))?.focus();
  return good;
}
next.addEventListener('click', () => { if (okay(step)) show(Math.min(groups.length - 1, step + 1), true); });
back.addEventListener('click', () => { let i = step - 1; if (i < firstUsable()) i = firstUsable(); show(Math.max(0, i), true); });
bar.addEventListener('click', e => {           // jump back to a finished step
  const li = e.target.closest('li'); if (!li) return; const i = +li.dataset.i;
  if (i < step && i >= firstUsable()) show(i, true);
});
// Enter moves to the next step instead of submitting early
form.addEventListener('keydown', e => {
  if (e.key === 'Enter' && e.target.tagName === 'INPUT' && step < groups.length - 1) { e.preventDefault(); next.click(); }
});
// if register.js stops the submit because of an earlier field, open that field's step
form.addEventListener('submit', () => setTimeout(() => {
  const bad = form.querySelector('.form-field.has-error');
  if (bad) { const i = +bad.getAttribute('data-reg-step'); if (!isNaN(i) && i !== step) show(i, false); }
}, 0));

function labels() {
  bar.querySelectorAll('b[data-en]').forEach(b => b.textContent = ar() ? b.dataset.ar : b.dataset.en);
  back.querySelector('b').textContent = ar() ? 'رجوع' : 'Back';
  next.querySelector('b').textContent = ar() ? 'التالي' : 'Next';
}
new MutationObserver(labels).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });

// Start: after the server sent the page back with errors, open the first step that has one.
const serverError = groups.findIndex(g => g.els.some(el => el && (el.querySelector?.('.field-error, .terms-error')?.textContent.trim())));
const statusText = $('formStatus')?.textContent.trim();
show(serverError >= 0 ? serverError : statusText ? groups.length - 1 : Math.max(0, firstUsable()), false);
})();
