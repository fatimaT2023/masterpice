/* The video room of one appointment (?booking=), for the family and the specialist. Before its time it counts down and opens by itself;
   Jitsi (meet.jit.si) is loaded only after pressing "Enter". Who may enter, and when, is decided in shared/meeting-room.js. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const M = window.RafiqMeetingRoom, id = new URLSearchParams(location.search).get('booking'), root = document.getElementById('videoRoom');
  const ar = () => document.documentElement.lang === 'ar', say = (en, arabic) => ar() ? arabic : en, el = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text) n.textContent = text; return n; };
  let current = null, state = 'before', api = null, loader = null, problem = '', external = '', shown = '';
  // The reasons come from shared/meeting-room.js in English.
  const ARABIC = {
    'Appointment not found.': 'ما لقينا هالموعد.', 'This appointment is not available to your account.': 'هالموعد مش لحسابكم.', 'Sign in to open your appointment.': 'سجّلوا الدخول عشان تفتحوا موعدكم.', 'This account is deactivated. Contact support.': 'هالحساب موقوف. تواصلوا مع الدعم.',
    'This is an in-person appointment. No video room is needed.': 'هالموعد بالعيادة، وما بحتاج غرفة فيديو.', 'This appointment was cancelled. The room is closed.': 'هالموعد انلغى، والغرفة مسكّرة.', 'The room opens after the session is paid.': 'الغرفة بتنفتح بعد ما تندفع الجلسة.',
    'This session is completed. Return to your appointment to read or prepare the report.': 'خلصت هالجلسة. التقرير بتلاقوه بصفحة الموعد.', 'The joining window has ended. Contact your specialist if the session needs to be rescheduled.': 'خلص وقت الدخول لهالجلسة.',
    'The video service could not load. Check your connection and retry.': 'ما فتحت خدمة الفيديو. تأكدوا من الإنترنت وجرّبوا مرة ثانية.', 'The video service did not respond. Check your connection and retry.': 'خدمة الفيديو ما ردّت. تأكدوا من الإنترنت وجرّبوا مرة ثانية.'
  };
  const reason = text => ar() ? ARABIC[text] || 'ما قدرنا نفتح هالموعد. ارجعوا لمواعيدكم وجرّبوا مرة ثانية.' : text;
  const parent = () => current?.role !== 'specialist', back = () => !current ? parent() && RafiqData.identity('rafiqRole') === 'specialist' ? '../Specialist/SpecialistBookings' : '../Parent/Bookings' : parent() ? '../Parent/Bookings?booking=' + encodeURIComponent(id) : '../Specialist/BookingDetails?booking=' + encodeURIComponent(id);
  const link = (cls, text, href) => { const a = el('a', cls, text); a.href = href; return a; }, button = (cls, text, click) => { const b = el('button', cls, text); b.type = 'button'; b.onclick = click; return b; };
  const start = () => { const b = current.booking, m = String(b.time).match(/^(\d{1,2}):(\d{2})\s*(AM|PM)?$/i), d = new Date(b.date + 'T00:00:00'); d.setHours(m[3] ? Number(m[1]) % 12 + (/pm/i.test(m[3]) ? 12 : 0) : Number(m[1]), Number(m[2])); return d; };
  function left(to) {
    const all = Math.max(1, Math.ceil((to - Date.now()) / 60000)), d = Math.floor(all / 1440), h = Math.floor(all % 1440 / 60), m = all % 60, n = (v, en, one, two, few) => ar() ? v === 1 ? one : v === 2 ? two : v + ' ' + (v <= 10 ? few : one) : v + ' ' + en + (v === 1 ? '' : 's');
    return [d && n(d, 'day', 'يوم', 'يومين', 'أيام'), h && n(h, 'hour', 'ساعة', 'ساعتين', 'ساعات'), !d && m && n(m, 'minute', 'دقيقة', 'دقيقتين', 'دقايق')].filter(Boolean).join(say(' and ', ' و'));
  }
  function load() {
    if (window.JitsiMeetExternalAPI) return Promise.resolve(); if (loader) return loader;
    return loader = new Promise((resolve, reject) => {
      const script = el('script'), fail = text => { clearTimeout(timer); script.remove(); loader = null; reject(Error(text)); }, timer = setTimeout(() => fail('The video service did not respond. Check your connection and retry.'), 15000);
      script.src = 'https://meet.jit.si/external_api.js'; script.referrerPolicy = 'no-referrer'; script.onload = () => { clearTimeout(timer); resolve(); }; script.onerror = () => fail('The video service could not load. Check your connection and retry.'); document.head.append(script);
    });
  }
  function close(next) { const old = api; api = null; try { old?.dispose(); } catch { /* Already closed. */ } state = next; draw(true); }
  async function enter() {
    if (state === 'opening' || api) return; state = 'opening'; problem = ''; draw(true);
    try {
      let room = M.room(id); external = 'https://meet.jit.si/' + encodeURIComponent(room.roomName); await load(); room = M.room(id); state = 'inside'; draw(true);
      api = new window.JitsiMeetExternalAPI('meet.jit.si', { roomName: room.roomName, width: '100%', height: '100%', parentNode: document.getElementById('meet'), lang: ar() ? 'ar' : 'en', userInfo: { displayName: room.role === 'parent' ? say('Family', 'العيلة') : room.booking.specialistName || 'Specialist' }, configOverwrite: { startWithAudioMuted: true, startWithVideoMuted: true, prejoinConfig: { enabled: true }, subject: say('Rafiq session', 'جلسة رفيق'), disableDeepLinking: true }, interfaceConfigOverwrite: { SHOW_CHROME_EXTENSION_BANNER: false } });
      api.addListener('readyToClose', () => close('left')); api.addListener('errorOccurred', () => { document.getElementById('roomHint').textContent = say('Something went wrong with the video. Try opening it in a new tab.', 'صار خلل بالفيديو. جرّبوا تفتحوه بصفحة جديدة.'); });
    } catch (error) { problem = error.message; close('before'); }
  }
  function draw(focus) {
    document.title = say('Video session | RAFIQ', 'جلسة فيديو | رفيق'); let access = null, fault = '';
    try { current = M.appointment(id); access = M.availability(current.booking); } catch (error) { current = null; fault = error.message; }
    if (state === 'inside' && access?.allowed) { if (root.dataset.state === 'inside') return; } else if (state === 'inside') { const old = api; api = null; try { old?.dispose(); } catch { /* Already closed. */ } state = 'before'; }
    const key = [state, fault, access?.allowed, access?.opens ? left(access.opens) : access?.message, problem, document.documentElement.lang].join('|'); if (key === shown && !focus) return; shown = key;
    const top = el('header'), box = el('section', 'vr-card'), h = el('h1'); h.tabIndex = -1; top.append(link('vr-back', say('Back to the appointment', 'ارجعوا للموعد'), back())); if (current && !parent()) try { sessionStorage.setItem('rafiqSelectedSpecialistBooking', id); } catch { /* The list still opens. */ }
    root.dataset.state = state;
    if (state === 'inside') {
      const hint = el('p', '', say('Press "Join" in the window. If nobody is there yet, wait a little.', 'اكبسوا «انضمام» جوّا الشاشة. وإذا لسا ما حدا دخل، استنّوا شوي.')), out = link('vr-back', say('Open in a new tab', 'افتحوها بصفحة جديدة'), external), meet = el('div'); hint.id = 'roomHint'; meet.id = 'meet'; out.target = '_blank'; out.rel = 'noopener noreferrer'; top.append(hint, out, button('vr-back', say('Leave', 'اطلعوا'), () => close('left'))); root.replaceChildren(top, meet); return;
    }
    const icon = el('span', 'vr-icon'); icon.innerHTML = '<svg viewBox="0 0 24 24" width="34" height="34" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="2.5" y="6" width="13" height="12" rx="3"/><path d="M15.5 10.5l6-3v9l-6-3"/></svg>'; box.append(icon, h);
    const text = value => { const p = el('p', '', value); box.append(p); return p; }, acts = el('div', 'vr-acts');
    if (current) { const b = current.booking, who = el('p', 'vr-who'), date = (() => { try { const d = start(), l = ar() ? 'ar-JO-u-nu-latn' : 'en-GB'; return d.toLocaleDateString(l, { weekday: 'long', day: 'numeric', month: 'long' }) + say(', ', '، ') + d.toLocaleTimeString(l, { hour: 'numeric', minute: '2-digit', hour12: true }); } catch { return b.date + ' ' + b.time; } })(); who.append(el('bdi', '', parent() ? b.specialistName || '' : b.childName || ''), document.createTextNode(say(', ', '، ') + date)); box.append(who); }
    if (fault || !access) { h.textContent = say('This room is not available', 'هالغرفة مش متاحة'); text(reason(fault)); acts.append(link('vr-main', say('Back to the appointments', 'ارجعوا للمواعيد'), back())); }
    else if (state === 'left' && access.allowed) { h.textContent = say('You left the room', 'طلعتوا من الغرفة'); text(parent() ? say('The specialist closes the session and sends the report. You will find it with the appointment.', 'المختص بينهي الجلسة وبيبعت التقرير، وبتلاقوه مع الموعد.') : say('Complete the session, then write the report for the family.', 'أنهوا الجلسة، وبعدها اكتبوا التقرير للعيلة.')); acts.append(link('vr-main', parent() ? say('Back to the appointment', 'ارجعوا للموعد') : say('Complete the session', 'أنهوا الجلسة'), parent() ? back() : '../Specialist/Consultation?booking=' + encodeURIComponent(id)), button('vr-second', say('Enter again', 'ادخلوا مرة ثانية'), enter)); }
    else if (access.allowed) { h.textContent = say('The room is open', 'الغرفة مفتوحة'); text(say('Sit somewhere quiet. Your camera and microphone start off, and you turn them on yourselves.', 'اقعدوا بمكان هادي. الكاميرا والمايك بيبلشوا مسكّرين، وإنتو بتفتحوهم.')); const go = button('vr-main', state === 'opening' ? say('Opening…', 'عم تنفتح…') : say('Enter the room', 'ادخلوا الغرفة'), enter); go.id = 'joinRoom'; go.disabled = state === 'opening'; acts.append(go); }
    else if (access.opens) { h.textContent = say('The room opens in ' + left(access.opens), 'الغرفة بتنفتح بعد ' + left(access.opens)); text(say('It opens 15 minutes before the session. You can leave this page open; the button appears by itself.', 'بتنفتح قبل الجلسة بربع ساعة. بتقدروا تتركوا الصفحة مفتوحة، والزر بيظهر لحاله.')); acts.append(link('vr-second', say('Back to the appointment', 'ارجعوا للموعد'), back())); }
    else { h.textContent = say('The room is closed', 'الغرفة مسكّرة'); text(reason(access.message)); acts.append(link('vr-main', say('Back to the appointment', 'ارجعوا للموعد'), back())); }
    if (problem) { const p = text(reason(problem)); p.className = 'vr-error'; p.setAttribute('role', 'alert'); if (external) { const out = link('vr-second', say('Open in a new tab', 'افتحوها بصفحة جديدة'), external); out.target = '_blank'; out.rel = 'noopener noreferrer'; acts.append(out); } }
    box.append(acts); if (access?.allowed) box.append(el('p', 'vr-small', say('The video runs on Jitsi, an outside service. The first person in may be asked to sign in there.', 'الفيديو بيشتغل على Jitsi، وهي خدمة خارجية. وأول شخص بيدخل ممكن تطلب منه تسجيل دخول.')));
    root.replaceChildren(top, box); if (focus) h.focus();
  }
  draw(); setInterval(draw, 10000); new MutationObserver(() => { shown = ''; draw(); }).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  window.addEventListener('focus', () => draw()); window.addEventListener('pagehide', () => { try { api?.dispose(); } catch { /* Leaving anyway. */ } });
});
