/* Settings: the account, the children (with their archive), notifications and privacy. ?tab=account|children|notifications|privacy opens one. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const K = window.RafiqServicesKit, S = window.RafiqSpecialists, F = window.RafiqFamily, { el, svg } = K, { say, link, button } = S;
  const root = document.getElementById('settingsHub'), params = new URLSearchParams(location.search), me = F.owner(), id = encodeURIComponent;
  const tabs = () => [['account', 'child', say('My account', 'حسابي')], ['children', 'people', say('Children', 'الأطفال')], ['notifications', 'info', say('Notifications', 'الإشعارات')], ['privacy', 'lock', say('Privacy', 'الخصوصية')]];
  let tab = tabs().some(t => t[0] === params.get('tab')) ? params.get('tab') : 'account', said = '', bad = false, typed = null, busy = false;
  if (!window.RafiqSetup.readChildren().length) { location.href = 'Onboarding'; return; }

  // Runs a change, waits for the server, and puts the page's copy back if it was not kept.
  async function keep(keys, change) {
    const old = keys.map(k => RafiqData.getItem(k)); document.getElementById('rafiqSaveError')?.remove(); busy = true;
    try {
      change(); if (await RafiqData.saved() === false || document.getElementById('rafiqSaveError')) throw Error((document.getElementById('rafiqSaveError')?.textContent || '').split(' — ')[0]); bad = false; return true;
    } catch (error) {
      document.getElementById('rafiqSaveError')?.remove(); keys.forEach((k, i) => { try { old[i] === null ? RafiqData.removeItem(k) : RafiqData.setItem(k, old[i]); } catch { /* Reloading shows what is saved. */ } });
      said = /already used/.test(error.message) ? say('Another account uses this email.', 'هالإيميل مستخدم بحساب ثاني.') : say('This was not saved. Check your connection and try again.', 'ما انحفظ. تأكدوا من الإنترنت وجرّبوا مرة ثانية.'); bad = true; return false;
    } finally { busy = false; }
  }
  const line = () => { const p = el('p', 'ac-line' + (bad ? ' is-bad' : ''), said); p.setAttribute('role', 'status'); return p; };
  const title = (h, p) => [el('h2', '', h), el('p', '', p)];

  function account() {
    const profileKey = window.RafiqSetup.parentProfileKey(), saved = S.stored(profileKey) || {}, user = F.user() || {}, form = el('form', 'st-form'), now = typed || { name: user.fullName || saved.name || '', email: user.email || saved.email || '', phone: user.phone || saved.phone || '' };
    const field = (key, text, type, extra, more) => { const l = el('label', '', text), i = el('input'); if (more) l.append(el('small', '', more)); i.type = type; i.id = 'account-' + key; i.name = key; i.value = now[key]; Object.assign(i, extra); if (type !== 'text') i.dir = 'ltr'; l.append(i); form.append(l); return i; };
    const name = field('name', say('Your name', 'الاسم'), 'text', { maxLength: 100, autocomplete: 'name', required: true }), email = field('email', say('Email', 'الإيميل'), 'email', { maxLength: 254, autocomplete: 'email', required: true }), phone = field('phone', say('Phone (optional)', 'الهاتف (اختياري)'), 'tel', { maxLength: 30, autocomplete: 'tel', placeholder: '07…' });
    const foot = el('div', 'st-foot'), send = el('button', 'screen-flow-primary', say('Save', 'احفظوا')); send.type = 'submit'; foot.style.gridColumn = '1/-1'; foot.append(send, line()); form.append(foot); form.noValidate = true;
    form.oninput = () => { typed = { name: name.value, email: email.value, phone: phone.value }; };
    form.onsubmit = async e => {
      e.preventDefault(); if (busy) return; const v = { name: name.value.trim(), email: email.value.trim().toLowerCase(), phone: phone.value.trim() }, wrong = !v.name ? 'name' : !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(v.email) ? 'email' : '';
      typed = v; if (wrong) { said = wrong === 'name' ? say('Write your name first.', 'اكتبوا الاسم أول.') : say('This email does not look right.', 'في غلط بالإيميل.'); bad = true; draw(); document.getElementById('account-' + wrong).focus(); return; }
      send.disabled = true;
      if (await keep(['rafiqUsers', profileKey], () => { const users = F.array('rafiqUsers'), mine = users.find(u => u.id === me && u.role === 'parent'); if (mine) { mine.fullName = v.name; mine.email = v.email; mine.phone = v.phone; RafiqData.setItem('rafiqUsers', JSON.stringify(users)); } RafiqData.setItem(profileKey, JSON.stringify({ ...saved, ...v })); })) { typed = null; said = say('Saved.', 'انحفظ.'); }
      draw();
    };
    return [...title(say('My account', 'حسابي'), say('Your email is also what you log in with.', 'الإيميل هو نفسه اللي بتدخلوا فيه.')), form];
  }

  // ---------- children ----------
  function face(c) { const f = el('span', 'child-menu-face'); if (!c.photo && !c.avatar && ['male', 'female'].includes(c.gender)) f.classList.add(c.gender === 'male' ? 'is-boy' : 'is-girl'); else if (window.RafiqChildAvatar) window.RafiqChildAvatar.render(f, c); else f.textContent = (c.name || '?').charAt(0).toUpperCase(); return f; }
  const nameOf = c => { const b = el('bdi', '', c.name); return b; };
  async function archive(c, restore) {
    if (busy) return;
    if (await keep(['rafiqChildren'], () => F.archive(c.id, restore))) { const next = window.RafiqSetup.readChildren()[0]; if (!restore && next && (!F.selected() || F.selected() === c.id)) F.select(next.id); await RafiqData.saved(); location.assign('Settings?tab=children'); } else draw();
  }
  function ask(c) {
    const plan = window.RafiqMembership.state(new Date(), F.familyId(c)), full = F.familyChildren(F.familyId(c)).length - 1 >= plan.children; // no room left to bring the child back
    const last = window.RafiqSetup.readChildren().length < 2, actions = el('div', 'ap-actions'), close = button('screen-flow-secondary', last ? say('OK', 'تمام') : say('Keep it', 'خلّوه'), () => d.close());
    if (!last) actions.append(button('screen-flow-primary', say('Archive', 'أرشفوه'), () => { d.close(); archive(c); })); actions.append(close);
    const d = S.dialog(last ? say(c.name + ' is your only child here', c.name + ' هو الملف الوحيد عندكم') : say('Archive ' + c.name + '’s page?', 'نأرشف صفحة ' + c.name + '؟'), [el('p', '', last ? say('Add another child first, then you can archive this one.', 'ضيفوا طفل ثاني بالأول، وبعدها بتقدروا تأرشفوا هالملف.') : say('It is hidden from your pages, and nothing is deleted. You can bring it back from here any time.', 'بيختفي من صفحاتكم وما بينحذف إشي. وبتقدروا ترجّعوه من هون بأي وقت.')), ...(full && !last ? [el('p', '', say('On the Free plan there is no room to bring it back unless you move to Plus.', 'على الخطة المجانية ما في مكان لترجّعوه إلا إذا رقّيتوا لـPlus.'))] : []), actions]);
  }
  function children() {
    const list = window.RafiqSetup.readChildren(), now = F.selected() || list[0].id, rows = el('div', 'st-rows'), out = title(say('Children', 'الأطفال'), say('Choose whose page is open, or change their details.', 'اختاروا صفحة مين المفتوحة، أو عدّلوا معلوماتهم.'));
    for (const c of list) {
      const row = el('div', 'st-row'), text = el('div'), n = el('strong'), age = window.RafiqSetup.childContext(c).chronological; n.append(nameOf(c)); text.append(n, el('small', '', age ? window.RafiqChildAge ? window.RafiqChildAge(age, S.ar()) : K.ageLabel(age) : '')); row.append(face(c), text);
      row.append(c.id === now ? el('span', 'ap-pill is-good', say('Open now', 'المفتوح هلأ')) : button('sp-link', say('Switch to this child', 'افتحوا هالصفحة'), () => { F.select(c.id); document.dispatchEvent(new CustomEvent('rafiq-child-change')); RafiqData.saved().then(() => location.assign('Settings?tab=children')); }));
      if (F.canManage(c)) { const edit = link('sp-link', say('Edit', 'تعديل'), 'Onboarding?edit=' + id(c.id)), put = button('sp-link', say('Archive', 'أرشفة'), () => ask(c)); edit.setAttribute('aria-label', say('Edit ', 'تعديل ') + c.name); put.setAttribute('aria-label', say('Archive ', 'أرشفة ') + c.name); row.append(edit, put); }
      rows.append(row);
    }
    out.push(rows); const foot = el('div', 'st-foot'); foot.append(link('screen-flow-secondary', say('Add a child', 'ضيفوا طفل'), 'Onboarding')); if (said) foot.append(line()); out.push(foot);
    const old = F.array('rafiqChildren').filter(c => c.archivedAt && F.canManage(c));
    if (old.length) {
      const box = el('div', 'st-rows');
      for (const c of old) { const row = el('div', 'st-row'), text = el('div'), n = el('strong'); n.append(nameOf(c)); text.append(n); row.append(face(c), text, button('sp-link', say('Bring back', 'رجّعوه'), () => { if (!window.RafiqMembership.canAdd([], F.familyId(c))) { said = say('Your plan has no room for another child. Plus covers up to 5.', 'خطتكم ما فيها مكان لطفل ثاني. Plus لحد 5 أطفال.'); bad = true; draw(); return; } archive(c, true); })); box.append(row); }
      out.push(el('h3', '', say('Archived', 'المؤرشفين')), box);
    }
    return out;
  }

  function notifications() {
    const key = 'rafiqNotificationPreferences_' + me, now = S.stored(key) || {}, box = el('div', 'st-rows');
    for (const [k, a, b] of [['appointments', say('Appointments', 'المواعيد'), say('Accepted, changed or cancelled, and new reports', 'القبول والتغيير والإلغاء، والتقارير الجديدة')], ['childUpdates', say('My child’s records', 'سجلات طفلي'), say('When someone in the family adds something', 'لما حدا من العيلة يضيف إشي')], ['messages', say('Messages', 'الرسائل'), say('From specialists and family', 'من المختصين والعيلة')], ['familyPlan', say('Plan and payments', 'الخطة والمدفوعات'), say('Changes to the family’s plan', 'أي تغيير على خطة العيلة')]]) {
      const row = el('label', 'st-switch'), text = el('span'), i = el('input'); i.type = 'checkbox'; i.name = k; i.setAttribute('role', 'switch'); i.checked = now[k] !== false; text.append(el('strong', '', a), el('small', '', b)); row.append(text, i); box.append(row);
      i.onchange = async () => { const all = Object.fromEntries([...box.querySelectorAll('input')].map(x => [x.name, x.checked])); const ok = await keep([key], () => RafiqData.setItem(key, JSON.stringify(all))); if (ok) { said = say('Saved.', 'انحفظ.'); window.dispatchEvent(new Event('rafiqNotificationsChanged')); } draw(); root.querySelector('input[name=' + k + ']')?.focus(); };
    }
    return [...title(say('Notifications', 'الإشعارات'), say('What appears under the bell. This is for your account only.', 'شو بيظهر عند الجرس. هاد لحسابكم بس.')), box, line()];
  }

  function privacy() {
    const box = el('div', 'ac-questions is-one');
    for (const [q, a] of [
      [say('Where is our information kept?', 'وين محفوظة معلوماتنا؟'), say('In Rafiq’s database, linked to your account. Your family sees it, and a specialist sees only what you choose to share. You can stop sharing any time.', 'بقاعدة بيانات رفيق، ومربوطة بحسابكم. بتشوفها عيلتكم، والمختص بيشوف بس اللي بتختاروا تشاركوه. وبتقدروا توقفوا المشاركة بأي وقت.')],
      [say('What can the site team see?', 'فريق الموقع شو بيقدر يشوف؟'), say('Account and appointment details, to run the site. Not your child’s health records.', 'معلومات الحساب والمواعيد لتشغيل الموقع. مش السجلات الصحية لطفلكم.')],
      [say('Is Rafiq medical advice?', 'رفيق نصيحة طبية؟'), say('No. Rafiq gives educational ideas and keeps your notes. It does not diagnose. For any health worry, speak to a doctor.', 'لا. رفيق بيعطيكم أفكار تثقيفية وبيحفظ ملاحظاتكم، وما بيشخّص. لأي قلق صحي احكوا مع طبيب.')],
      [say('Terms of use', 'شروط الاستخدام'), say('Rafiq is a graduation project. Accounts, appointments and records are saved for real; payments go through a test system, so no money is charged.', 'رفيق مشروع تخرّج. الحسابات والمواعيد والسجلات بتنحفظ فعلاً، والدفع على نظام تجريبي فما بينخصم مصاري.')]
    ]) { const d = el('details'); d.append(el('summary', '', q), el('p', '', a)); box.append(d); }
    const foot = el('div', 'st-foot'); foot.append(button('screen-flow-secondary', say('Log out', 'تسجيل الخروج'), () => window.RafiqLogout())); return [...title(say('Privacy', 'الخصوصية'), say('Who sees your information, in short.', 'مين بيشوف معلوماتكم، باختصار.')), box, foot];
  }

  function draw() {
    document.title = say('Settings | RAFIQ', 'الإعدادات | رفيق');
    const head = el('header', 'ac-head'), words = el('div'); words.append(el('h1', '', say('Settings', 'الإعدادات'))); head.append(words);
    const grid = el('div', 'st-grid'), side = el('nav', 'cr-card st-tabs'), panel = el('section', 'cr-card st-panel'); side.setAttribute('aria-label', say('Settings', 'الإعدادات'));
    const inside = (icon, text) => { const i = el('span', 'ac-icon'); i.innerHTML = svg(icon, 21); return [i, el('span', '', text)]; };
    for (const [key, icon, text] of tabs()) { const b = button('', '', () => { tab = key; said = ''; bad = false; typed = null; history.replaceState(null, '', 'Settings?tab=' + key); draw(); root.querySelector('[data-tab=' + key + ']').focus(); }); b.dataset.tab = key; b.setAttribute('aria-pressed', String(key === tab)); b.append(...inside(icon, text)); side.append(b); }
    const plan = link('', '', 'Subscription'); plan.append(...inside('star', say('My plan and payments', 'خطتي والمدفوعات'))); side.append(plan);
    panel.append(...{ account, children, notifications, privacy }[tab]()); grid.append(side, panel); root.replaceChildren(head, grid);
  }
  root.dataset.noTranslate = '';
  try { draw(); } catch { root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); return; }
  K.onLang(() => { said = ''; bad = false; draw(); });
});
