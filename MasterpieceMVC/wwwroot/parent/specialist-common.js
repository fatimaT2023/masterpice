/* What the specialist pages share (list, profile, booking): names in both languages, free times and the choice passed to booking. */
(() => {
  'use strict';
  const K = window.RafiqServicesKit, { el } = K, ar = () => K.lang() === 'ar', say = (en, arabic) => ar() ? arabic : en;
  const button = (cls, label, click) => { const b = el('button', cls, label); b.type = 'button'; b.onclick = click; return b; };
  const link = (cls, label, href) => { const a = el('a', cls, label); a.href = href; return a; };
  const names = { speech: ['Speech and language', 'النطق واللغة'], development: ['Child development', 'نمو الطفل'], psychology: ['Child psychology', 'علم نفس الطفل'], pediatrician: ['Paediatrician', 'طب الأطفال'], occupational: ['Occupational therapy', 'العلاج الوظيفي'], behavior: ['Behaviour', 'السلوك'], learning: ['Learning', 'التعلّم'], nutrition: ['Nutrition', 'التغذية'], family: ['Family support', 'دعم العيلة'], developmental_pediatrician: ['Developmental paediatrician', 'طبيب أطفال نمائي'], special_education: ['Special education', 'التربية الخاصة'] };
  const languages = { arabic: ['Arabic', 'العربية'], english: ['English', 'الإنجليزية'], french: ['French', 'الفرنسية'] };
  const kinds = { online: ['online', 'أونلاين'], 'in-person': ['in the clinic', 'بالعيادة'], inperson: ['in the clinic', 'بالعيادة'] };
  const label = (map, key) => { const k = String(key).toLowerCase(); return Object.hasOwn(map, k) ? say(...map[k]) : String(key); };
  const stored = key => { try { return JSON.parse(RafiqData.getItem(key) || 'null'); } catch { return null; } };
  const asList = value => Array.isArray(value) ? value : String(value || '').split(',').map(x => x.trim()).filter(Boolean);
  const keyOf = s => String(s.specialtyKey || '').toLowerCase();
  const specialtyName = s => (ar() ? s.specialtyAr : s.specialty) || s.specialty || label(names, keyOf(s));
  const nameOf = s => s.fullName || s.name || say('Specialist', 'مختص');
  const types = s => [...new Set(asList(s.consultationTypes).map(x => String(x).toLowerCase().replace(/^inperson$/, 'in-person')))];

  function face(s) {
    const box = el('span', 'sp-face'), photo = window.RafiqSpecialistPublic?.normalize?.(s.publicProfile)?.photo; box.setAttribute('aria-hidden', 'true');
    const letters = () => { box.textContent = nameOf(s).replace(/^(Dr\.?|Mr\.?|Mrs\.?|Ms\.?|د\.?)\s+/i, '').split(/\s+/).slice(0, 2).map(x => x[0]).join('').toUpperCase(); };
    if (photo) { const img = el('img'); img.alt = ''; img.onerror = letters; img.src = photo; box.append(img); } else letters(); return box;
  }
  function stars(s) {
    const value = Number(s.rating); if (!(value > 0)) return null;
    const count = Number(s.reviews), r = el('span', 'sp-stars', '★ ' + value.toFixed(1) + (count ? ' (' + count + ')' : '')); r.setAttribute('role', 'img'); r.setAttribute('aria-label', say(value.toFixed(1) + ' out of 5', value.toFixed(1) + ' من 5')); return r;
  }
  function years(s) { const n = Number(s.experience); return n > 0 ? say(n + (n === 1 ? ' year' : ' years') + ' of experience', n === 1 ? 'سنة خبرة' : n === 2 ? 'سنتين خبرة' : n + (n <= 10 ? ' سنوات خبرة' : ' سنة خبرة')) : ''; }
  const typesText = s => types(s).map(x => label(kinds, x)).join(say(' or ', ' أو ')).replace(/^./, x => x.toUpperCase());
  const languagesText = s => asList(s.languages).map(x => label(languages, x)).join(say(', ', '، '));
  function price(s) { const v = s.price ?? s.sessionFee; return v === null || v === undefined || String(v).trim() === '' || !(Number(v) >= 0) ? null : Number(v); }
  const priceText = s => { const v = price(s); return v === null ? say('Ask about the fee', 'اسألوا عن السعر') : say(v + ' JOD', v + ' دينار'); };

  // Free start times in the published week for the next 45 days: not booked, and at least two hours from now.
  const minutes = x => { const m = String(x || '').trim().match(/^(\d{1,2}):(\d{2})\s*(AM|PM)?$/i); return m ? (m[3] ? Number(m[1]) % 12 + (/pm/i.test(m[3]) ? 12 : 0) : Number(m[1])) * 60 + Number(m[2]) : NaN; };
  function days(id, max = 45) {
    const plan = stored('rafiqAvailability_' + id), week = plan?.weeklySchedule, found = []; if (!week || typeof week !== 'object') return found;
    const order = ['sunday', 'monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday'], length = Number(plan.slotDuration) || 60, now = new Date(), soonest = now.getTime() + 7200000;
    const mine = (stored('rafiqBookings') || []).filter(b => b?.specialistId === id && !['cancelled', 'canceled'].includes(b.status)), taken = new Set([...(plan.bookedSlots || []), ...mine].map(x => x.date + ' ' + minutes(x.time)));
    for (let add = 0; add < 45 && found.length < max; add++) {
      const date = new Date(now.getFullYear(), now.getMonth(), now.getDate() + add), day = week[order[date.getDay()]]; if (!day || day.enabled === false) continue;
      const iso = date.getFullYear() + '-' + String(date.getMonth() + 1).padStart(2, '0') + '-' + String(date.getDate()).padStart(2, '0'), end = minutes(day.end), times = [];
      for (let at = minutes(day.start); at + length <= end; at += length) {
        const slot = new Date(date); slot.setHours(0, at); if (slot.getTime() < soonest || taken.has(iso + ' ' + at)) continue;
        const h = Math.floor(at / 60); times.push({ slot, clock: (h % 12 || 12) + ':' + String(at % 60).padStart(2, '0') + (h < 12 ? ' AM' : ' PM') });
      }
      if (times.length) found.push({ iso, date, add, times });
    }
    return found;
  }
  const locale = () => ar() ? 'ar-JO-u-nu-latn' : 'en-GB';
  const timeText = slot => slot.toLocaleTimeString(locale(), { hour: 'numeric', minute: '2-digit', hour12: true });
  const dayText = (day, options = { weekday: 'long', day: 'numeric', month: 'long' }) => day.add === 0 ? say('Today', 'اليوم') : day.add === 1 ? say('Tomorrow', 'بكرا') : day.date.toLocaleDateString(locale(), options);
  const freeText = id => { const first = days(id, 1)[0]; return first ? dayText(first) + say(', ', '، ') + timeText(first.times[0].slot) : say('No free times now', 'ما في مواعيد فاضية هلأ'); };
  function book(s, day, time) {
    try { sessionStorage.setItem('rafiqSelectedSpecialistId', s.id); } catch { /* The address carries the choice too. */ }
    location.assign('Booking?specialist=' + encodeURIComponent(s.id) + (day ? '&date=' + day.iso + '&time=' + encodeURIComponent(time.clock) : ''));
  }
  // An appointment's own specialist; the directory lists approved ones only, so fall back to what the appointment holds.
  const of = b => (stored('rafiqSpecialists') || []).find(s => s?.id === b.specialistId) || { id: b.specialistId, fullName: b.specialistName, specialty: b.specialty };
  function when(b) {
    const at = window.RafiqAppointments.startOf(b.date, b.time); if (!at) return { day: b.date || '', time: b.time || '', text: (b.date || '') + ' ' + (b.time || '') };
    const today = new Date(); today.setHours(0, 0, 0, 0); const start = new Date(at); start.setHours(0, 0, 0, 0); const add = Math.round((start - today) / 864e5), date = at.toLocaleDateString(locale(), { weekday: 'long', day: 'numeric', month: 'long' });
    const near = add === 0 ? say('Today', 'اليوم') : add === 1 ? say('Tomorrow', 'بكرا') : add === -1 ? say('Yesterday', 'مبارح') : '', time = timeText(at); return { at, near, day: (near ? near + say(', ', '، ') : '') + date, time, text: date + say(', ', '، ') + time };
  }
  // Where an in-person session is: the clinic the specialist wrote in the profile, and a plain link that opens it in Google Maps.
  // A Google Maps link written inside the address is used as it is; any other link stays plain text.
  function place(s, childId) {
    const written = String(s.publicProfile?.clinic || '').trim(), own = written.match(/https:\/\/(?:maps\.app\.goo\.gl|goo\.gl\/maps|maps\.google\.com|(?:www\.)?google\.com\/maps)\S*/i)?.[0], address = (own ? written.replace(own, '') : written).replace(/^[\s,،:-]+|[\s,،:-]+$/g, '');
    const box = el('div', 'sp-place'), icon = el('span', 'sp-pin'), words = el('div'); icon.innerHTML = K.svg('pin', 24); words.append(el('span', '', say('Clinic address', 'عنوان العيادة'))); box.append(icon, words);
    if (!written) {
      words.append(el('strong', '', say('Not added yet', 'لسا مش مضاف')), el('span', '', say('Ask the specialist before you go.', 'اسألوا المختص قبل ما تروحوا.')));
      box.append(link('screen-flow-secondary', say('Ask in messages', 'اسألوا بالرسائل'), 'Messages?specialist=' + encodeURIComponent(s.id) + '&child=' + encodeURIComponent(childId))); return box;
    }
    const shown = el('strong', '', address || say('On the map', 'على الخريطة')); shown.dir = 'auto'; if (address) shown.dataset.userContent = ''; words.append(shown);
    const map = link('screen-flow-secondary', say('Open in Google Maps', 'افتحوا الخريطة'), own || 'https://www.google.com/maps/search/?api=1&query=' + encodeURIComponent(address)); map.target = '_blank'; map.rel = 'noopener noreferrer'; box.append(map); return box;
  }
  // Saves a change to the family's appointments and waits for the server. If the server refuses, the page's copy goes back
  // to what it was and the reason is thrown in the page's language; notifications are written only after it agrees.
  const reasons = { 'Choose a time in the future.': 'اختاروا وقت بالمستقبل.', 'The specialist is not available at this time. Choose one of the shown times.': 'هالوقت مش متاح. اختاروا وقت من المواعيد الموجودة.', 'This time was just booked. Please choose another time.': 'هالموعد انحجز هلأ. اختاروا وقت ثاني.', 'This specialist is not available for requests.': 'هالمختص مش متاح للطلبات هلأ.' };
  async function commit(change) {
    const before = RafiqData.getItem('rafiqBookings'), later = [], store = { getItem: k => RafiqData.getItem(k), setItem: (k, v) => { if (k === 'rafiqBookings') RafiqData.setItem(k, v); else later.push([k, v]); } };
    document.getElementById('rafiqSaveError')?.remove(); const result = change(store);
    if (await RafiqData.saved() === false) {
      const box = document.getElementById('rafiqSaveError'), said = (box?.textContent || '').split(' — ')[0]; box?.remove(); RafiqData.setItem('rafiqBookings', before || '[]');
      throw Object.assign(Error(ar() ? reasons[said] || 'ما انحفظ التغيير. تأكدوا من الإنترنت وجرّبوا مرة ثانية.' : /^(Connection problem|Save failed|)$/.test(said) ? 'This was not saved. Check your connection and try again.' : said), { said });
    }
    later.forEach(([k, v]) => RafiqData.setItem(k, v)); return result;
  }
  // One window for a question or a short form. `hold()` true keeps it open (a payment being confirmed).
  function dialog(title, content, hold) {
    const d = el('dialog', 'cr-dialog ap-dialog'), head = el('div', 'cr-dialog-head'), h = el('h2', '', title), x = button('cr-close', '×', () => shut()), from = document.activeElement;
    const shut = () => { if (!hold?.()) d.close(); }; h.id = 'apDialogTitle'; h.tabIndex = -1; d.setAttribute('aria-labelledby', h.id); d.dataset.noTranslate = ''; x.setAttribute('aria-label', say('Close', 'سكّروا'));
    d.addEventListener('cancel', e => { if (hold?.()) e.preventDefault(); }); d.addEventListener('click', e => { if (e.target === d) shut(); }); d.addEventListener('close', () => { d.remove(); if (from?.isConnected) from.focus(); });
    head.append(h, x); d.append(head, ...content); document.body.append(d); d.showModal(); h.focus(); return d;
  }
  window.RafiqSpecialists = { ar, say, button, link, names, kinds, label, stored, asList, keyOf, specialtyName, nameOf, types, face, stars, years, typesText, languagesText, price, priceText, days, locale, timeText, dayText, freeText, book, of, when, place, commit, dialog };
})();
