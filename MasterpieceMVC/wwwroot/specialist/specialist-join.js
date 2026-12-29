/* The first pages of a new specialist (Views/Specialist/SpecialistOnboarding.cshtml): moves between the steps,
   checks each one, keeps a draft and sends the application. */
document.addEventListener('DOMContentLoaded', () => {
'use strict';
const get = id => document.getElementById(id), join = get('join'), form = get('specialistForm'), parts = [...form.querySelectorAll('[data-part]')], rail = [...document.querySelectorAll('#setupProgress button')];
const { profile, user } = window.RafiqSpecialistAccess || {}, updating = profile?.status === 'needs_changes', last = parts.length - 1;
const inputs = [...form.querySelectorAll('input:not([type=file]),textarea,select')], isTick = i => i.type === 'checkbox', key = i => i.id || i.name + ':' + i.value;
const ticked = name => [...form.querySelectorAll(`input[name="${name}"]:checked`)].map(i => i.value), value = id => get(id).value.trim();
const draftKey = user ? 'rafiqSpecialistDraft_' + user.id : null;
let step = -1, reached = 0;

// ---------- what we already know ----------
if (user) { get('fullName').value = user.fullName || ''; get('phone').value = user.phone || ''; get('email').value = user.email || ''; get('email').readOnly = !!user.email; }
if (updating) {
  for (const [id, name] of Object.entries({ fullName: 'fullName', email: 'email', phone: 'phone', specialty: 'specialtyKey', experience: 'experience', licenseNumber: 'licenseNumber', qualification: 'qualification', bio: 'bio', sessionFee: 'price' })) if (profile[name] != null) get(id).value = profile[name];
  for (const [name, list] of [['consultationType', profile.consultationTypes], ['language', profile.languages]]) form.querySelectorAll(`input[name="${name}"]`).forEach(i => { i.checked = !!list?.includes(i.value); });
  get('setupNotice').hidden = false; get('setupNotice').querySelector('p').textContent = profile.changesRequestReason || '';
}
get('notificationEmail').value = profile?.notificationEmail || user?.email || value('email');
if (draftKey && (!profile || updating)) try {
  const draft = JSON.parse(RafiqData.getItem(draftKey) || 'null');
  if (draft) for (const i of inputs) if (!i.readOnly && Object.hasOwn(draft, key(i))) isTick(i) ? i.checked = !!draft[key(i)] : i.value = draft[key(i)];
} catch { }
function saveDraft() { if (draftKey) try { RafiqData.setItem(draftKey, JSON.stringify(Object.fromEntries(inputs.map(i => [key(i), isTick(i) ? i.checked : i.value])))); } catch { } }
const count = () => { get('bioCount').textContent = get('bio').value.length + ' / 600'; };
form.addEventListener('input', () => { saveDraft(); count(); }); form.addEventListener('change', saveDraft); count();

// ---------- checks: [error under, is it right, message] ----------
const mail = id => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value(id));
const rules = [
  ['fullNameError', () => value('fullName').length >= 3, 'Please enter your full name.'],
  ['phoneError', () => value('phone').length >= 7, 'Please enter a valid phone number.'],
  ['emailError', () => mail('email'), 'Please enter a valid email address.'],
  ['specialtyError', () => value('specialty'), 'Please choose your specialty.'],
  ['experienceError', () => value('experience') !== '' && +value('experience') >= 0 && +value('experience') <= 60, 'Enter valid years of experience.'],
  ['bioError', () => value('bio').length >= 30, 'Please add a short professional bio of at least 30 characters.'],
  ['licenseError', () => value('licenseNumber').length >= 3, 'Please enter your professional number.'],
  ['qualificationError', () => value('qualification').length >= 3, 'Please enter your qualification.'],
  ['consultationError', () => ticked('consultationType').length, 'Choose at least one consultation type.'],
  ['languageError', () => ticked('language').length, 'Choose at least one language.'],
  ['feeError', () => +value('sessionFee') >= 1 && +value('sessionFee') <= 500, 'Please enter a valid session fee.'],
  ['notificationEmailError', () => mail('notificationEmail'), 'Please enter a valid email address.'],
  ['accuracyError', () => get('accuracyCheckbox').checked, 'Please confirm that your information is accurate.'],
];
function check(part) {
  for (const [id, right, message] of rules) if (part.contains(get(id))) get(id).textContent = right() ? '' : message;
  if (part.querySelector('[data-proof]')) window.RafiqValidateCredentialProofs();
  const wrong = [...part.querySelectorAll('.field-error')].find(e => e.textContent);
  if (wrong) { const place = wrong.closest('.jn-field,.jn-doc'); place.querySelector('input:not([hidden]),select,textarea')?.focus({ preventScroll: true }); place.scrollIntoView({ block: 'center', behavior: 'smooth' }); }
  return !wrong;
}

// ---------- the last look ----------
const make = (tag, text, name) => { const e = document.createElement(tag); if (text != null) e.textContent = text; if (name) e.className = name; return e; };
function summary() {
  const mount = get('setupSummary'); mount.replaceChildren();
  for (let i = 0; i < last; i++) {
    const card = make('section', null, 'jn-sum'), top = make('header'), title = make('h2'), edit = make('button', 'Edit'), list = make('dl');
    title.append(...rail[i].querySelector('b').cloneNode(true).childNodes); edit.type = 'button'; edit.addEventListener('click', () => show(i)); top.append(title, edit);
    for (const place of parts[i].querySelectorAll('.jn-field,.jn-doc')) {
      const field = place.querySelector('input[id],select,textarea'), name = make('dt'), said = make('dd');
      name.append(...[...place.querySelector('label[for],legend').cloneNode(true).childNodes]);
      if (field) { said.textContent = field.tagName === 'SELECT' ? field.selectedOptions[0].textContent : field.value; if (field.tagName !== 'SELECT') said.dataset.userContent = ''; if (field.id === 'sessionFee') said.append(' ', ...place.querySelector('.jn-price>span').cloneNode(true).childNodes); }
      else [...place.querySelectorAll('.choice-card:has(:checked) strong')].forEach((s, n) => said.append(...(n ? [' · '] : []), ...s.cloneNode(true).childNodes));
      const file = place.dataset.proof && window.RafiqCredentialProofs[place.dataset.proof];
      if (file) said.append(make('span', '✓ ' + file.name, 'jn-attached'));
      const row = make('div'); if (field?.id === 'bio') row.className = 'is-wide'; row.append(name, said); list.append(row);
    }
    card.append(top, list); mount.append(card);
  }
}

// ---------- moving ----------
function view(name) { join.dataset.view = name; get('setupWelcome').hidden = name !== 'welcome'; form.hidden = name !== 'form'; get('successView').hidden = name !== 'status'; }
function show(index) {
  step = index; reached = Math.max(reached, index); view('form');
  parts.forEach((p, i) => { p.hidden = i !== index; });
  rail.forEach((b, i) => { b.disabled = i > reached; b.parentElement.className = i === index ? 'is-now' : i < reached ? 'is-done' : ''; i === index ? b.setAttribute('aria-current', 'step') : b.removeAttribute('aria-current'); });
  get('setupNext').hidden = index === last; get('submitButton').hidden = index !== last;
  if (index === last) summary();
  parts[index].querySelector('h1').focus({ preventScroll: true }); scrollTo({ top: 0 });
}
get('setupBegin').addEventListener('click', () => show(0));
get('setupNext').addEventListener('click', () => { if (check(parts[step])) { saveDraft(); show(step + 1); } });
get('setupBack').addEventListener('click', () => { saveDraft(); step > 0 ? show(step - 1) : view('welcome'); });
// Going back is always possible; going forward only past steps that are right.
rail.forEach((b, i) => b.addEventListener('click', () => { for (let n = step; n >= 0 && n < i; n++) if (!check(parts[n])) { if (n !== step) { show(n); check(parts[n]); } return; } show(i); }));
get('setupLogout').addEventListener('click', () => window.RafiqLogout());

// ---------- sending ----------
form.addEventListener('submit', event => {
  event.preventDefault();
  if (step !== last) return get('setupNext').click();
  const bad = parts.findIndex(p => !check(p)); if (bad >= 0) { if (bad !== last) { show(bad); check(parts[bad]); } return; }
  const types = ticked('consultationType'), now = new Date().toISOString();
  const sent = {
    id: updating ? profile.id : 'specialist_' + Date.now(), fullName: value('fullName'), email: value('email'), phone: value('phone'), notificationEmail: value('notificationEmail'),
    registrationUserId: user?.id || profile?.registrationUserId || null, reviewHistory: profile?.reviewHistory || [], resubmittedAt: updating ? now : null,
    specialtyKey: value('specialty'), specialty: [...get('specialty').options].find(o => o.selected).dataset.name, experience: +value('experience'), licenseNumber: value('licenseNumber'), qualification: value('qualification'), bio: value('bio'),
    consultationTypes: types, consultationLabel: types.length === 2 ? 'Online & In-person' : types[0] === 'online' ? 'Online' : 'In-person', languages: ticked('language'), price: +value('sessionFee'), currency: 'JOD',
    credentialProofs: window.RafiqCredentialProofs || {}, status: 'pending', verificationStatus: 'pending', rating: null, reviews: 0, createdAt: profile?.createdAt || now, approvedAt: null
  };
  try {
    RafiqData.setItem('rafiqSpecialistProfile', JSON.stringify(sent)); RafiqData.setItem('rafiqCurrentSpecialistId', sent.id); RafiqData.setItem('rafiqSpecialistOnboardingComplete', 'true');
    let all = []; try { all = JSON.parse(RafiqData.getItem('rafiqSpecialists')) || []; } catch { }
    RafiqData.setItem('rafiqSpecialists', JSON.stringify([...all.filter(s => s.id !== sent.id && s.email?.toLowerCase() !== sent.email.toLowerCase()), sent]));
    sessionStorage.setItem('rafiqSpecialistId', sent.id); status(sent);
  } catch { get('notificationEmailError').textContent = 'We couldn’t save your application. Check browser storage and try again.'; }
});

// ---------- after sending ----------
function status(current) {
  const state = current.status || 'pending'; view('status'); get('successView').dataset.status = state;
  rail.forEach(b => { b.disabled = true; b.removeAttribute('aria-current'); b.parentElement.className = 'is-done'; });
  const [title, copy] = state === 'rejected' ? ['Your application was not approved', 'Thank you for your interest in joining Rafiq. Your application was not approved. Contact Help Center for clarification about the decision.']
    : state === 'suspended' ? ['Your workspace access is paused', 'Contact Help Center for assistance with your account status.']
    : ['Your application is under review', 'Thank you. Nothing else is needed from you now.'];
  get('applicationStatusTitle').textContent = title; get('applicationStatusCopy').textContent = copy; get('applicationEmail').textContent = current.notificationEmail || current.email || '';
  if (state === 'rejected' && current.rejectionReason) { const why = make('p', current.rejectionReason, 'jn-note'); why.dataset.userContent = ''; get('applicationStatusCopy').after(why); }
  if (draftKey) try { RafiqData.removeItem(draftKey); } catch { }
  scrollTo({ top: 0 });
}
addEventListener('storage', event => { if (event.key === 'rafiqSpecialists') location.reload(); });
profile && ['pending', 'rejected', 'suspended'].includes(profile.status) ? status(profile) : view('welcome');
});
