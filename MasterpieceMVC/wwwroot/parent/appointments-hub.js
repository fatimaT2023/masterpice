/* Bookings: the child's appointments. The list is on one side; the chosen appointment is on the other with its one next step
   (answer a new time, pay with CliQ, enter the video room, read the report). ?booking= opens one appointment.
   Every change goes through RafiqAppointments and waits for the server (RafiqSpecialists.commit). */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const A = window.RafiqAppointments, K = window.RafiqServicesKit, S = window.RafiqSpecialists, T = window.RafiqAiTools, M = window.RafiqMeetingRoom, { el, svg } = K, { say, link, button } = S;
  const root = document.getElementById('appointmentsHub'), params = new URLSearchParams(location.search), FEW = 5, written = new Map();
  let child, chosen = params.get('booking'), earlier = null, all = false, said = '', doorOpen = false;
  const id = encodeURIComponent, childName = () => child.name || say('your child', 'طفلكم');
  const rows = () => A.read().filter(b => b.childId === child.id);

  // ---------- where each appointment stands ----------
  const KINDS = {
    ready: ['Confirmed', 'مؤكد', 'good'], answer: ['New time suggested', 'وقت جديد مقترح', 'todo'], pay: ['Waiting for payment', 'بانتظار الدفع', 'todo'], wait: ['Waiting for a reply', 'بانتظار الرد', 'calm'],
    late: ['No reply in time', 'ما وصل رد بالوقت', 'off'], unpaid: ['Not paid in time', 'ما اندفع بالوقت', 'off'], closing: ['Session time passed', 'خلص وقت الجلسة', 'calm'], done: ['Completed', 'خلصت', 'good'], rejected: ['Not accepted', 'ما انقبل', 'off'], cancelled: ['Cancelled', 'ملغي', 'off']
  };
  function kindOf(b) {
    const state = A.stateOf(b), over = A.over(b);
    if (state === 'completed') return 'done'; if (state === 'rejected' || state === 'cancelled') return state;
    if (state === 'accepted') return A.paymentDue(b) ? over ? 'unpaid' : 'pay' : over ? 'closing' : 'ready';
    return over ? 'late' : state === 'pending' ? 'wait' : 'answer';
  }
  const shownTime = b => kindOf(b) === 'answer' ? { ...b, ...b.proposal } : b, at = b => A.startOf(shownTime(b).date, shownTime(b).time)?.getTime() || 0;
  const today = b => new Date(at(b)).toDateString() === new Date().toDateString();
  const rank = b => { const k = kindOf(b); return k === 'ready' ? today(b) ? 0 : 3 : { answer: 1, pay: 2, wait: 4 }[k]; };
  const pill = b => { const [en, ar, tone] = KINDS[kindOf(b)]; return el('span', 'ap-pill is-' + tone, say(en, ar)); };
  const online = b => b.consultationType === 'online', canEnter = b => kindOf(b) === 'ready' && online(b) && M.availability(b).allowed;
  const money = b => say(Number(b.price) + ' JOD', Number(b.price) + ' دينار');

  // ---------- changing an appointment ----------
  const children = () => window.RafiqSetup.readChildren().map(c => c.id);
  const change = (b, action, extra = {}) => S.commit(store => A.act(b.id, action, { actor: 'parent', childIds: children(), ...extra }, store));
  const line = () => { const p = el('p', 'ap-line'); p.setAttribute('role', 'status'); return p; };
  const actionsBox = (...items) => { const box = el('div', 'ap-actions'); box.append(...items.filter(Boolean)); return box; };
  async function quick(b, action, message, press) {
    press.disabled = true; try { await change(b, action); said = message; } catch (error) { said = error.message; } draw(); root.querySelector('.ap-said')?.focus();
  }
  function askCancel(b) {
    let busy = false; const paid = A.isPaid(b), waiting = A.stateOf(b) === 'pending', status = line();
    const yes = button('screen-flow-primary ap-danger', say('Yes, cancel', 'نعم، الغوه'), async () => {
      busy = yes.disabled = no.disabled = true; status.textContent = say('Cancelling…', 'عم ينلغي…');
      try { await change(b, 'cancel'); busy = false; said = say('Cancelled. The specialist will see it.', 'انلغى، والمختص بيشوف هالشي.'); d.close(); draw(); root.querySelector('.ap-said')?.focus(); } catch (error) { busy = yes.disabled = no.disabled = false; status.textContent = error.message; }
    }), no = button('screen-flow-secondary', say('Keep it', 'خلّوه'), () => d.close());
    const d = S.dialog(waiting ? say('Cancel this request?', 'نلغي هالطلب؟') : say('Cancel this appointment?', 'نلغي هالموعد؟'), [el('p', '', S.nameOf(S.of(b)) + say(', ', '، ') + S.when(b).text), el('p', '', paid ? say('You paid ' + money(b) + '. It will be returned in full.', 'دفعتوا ' + money(b) + '. برجعلكم كامل.') : say('You have not paid anything.', 'ما دفعتوا إشي.')), actionsBox(yes, no), status], () => busy);
  }
  // ---------- CliQ ----------
  function askPay(b) {
    let busy = false; const status = line(), sum = el('strong', 'ap-sum', money(b)); status.classList.add('ap-paying');
    const info = facts([[say('For', 'لمين'), childName()], [say('With', 'مع مين'), S.nameOf(S.of(b))], [say('When', 'إمتى'), S.when(b).text]]), go = button('screen-flow-primary', say('Pay ' + money(b), 'ادفعوا ' + money(b)), async () => {
      busy = go.disabled = true; back.hidden = true; if (other) other.hidden = true;
      try {
        const paid = await window.RafiqCliQ.pay('session', b.id, step => { status.textContent = step === 'sending' ? say('Sending the request to CliQ…', 'عم نبعت الطلب لكليك…') : say('Waiting for CliQ to confirm…', 'بنستنى تأكيد كليك…'); });
        // The server already recorded the payment; this only brings the page's own copy up to date.
        try { await change(b, 'pay', { payment: { payerId: paid.payerId, payerName: window.RafiqFamily?.actor().name || '', refundTo: 'original_payment_method', provider: 'cliq', status: 'paid', amount: Number(paid.amount), commissionRate: Number(paid.commissionRate), commission: Number(paid.commission), specialistNet: Number(paid.specialistNet), payoutStatus: paid.payoutStatus || 'held', reference: paid.reference, paidAt: paid.paidAt, isSandbox: true } }); }
        catch { location.replace('Bookings?booking=' + id(b.id)); return; }
        busy = false; const mark = el('span', 'bk-mark'); mark.innerHTML = svg('check', 34); d.querySelector('h2').textContent = say('Paid. Your appointment is confirmed', 'اندفع، وموعدكم تأكد');
        const ref = el('p', '', say('Reference: ', 'رقم الدفع: ')); ref.append(el('bdi', '', paid.reference)); body.replaceChildren(mark, el('p', 'ap-strong', S.when(b).text), ref, actionsBox(button('screen-flow-primary', say('Done', 'تمام'), () => d.close()))); d.addEventListener('close', () => root.querySelector('.ap-one h2')?.focus()); draw(); body.querySelector('button').focus();
      } catch (error) { busy = go.disabled = false; back.hidden = false; if (other) other.hidden = false; status.textContent = payError(error.message); }
    }), back = button('screen-flow-secondary', say('Not now', 'مش هلأ'), () => d.close()), body = el('div', 'ap-pay'), other = window.RafiqCliQ.payPal('session', b.id, Number(b.price), say);
    if (other) go.textContent = say('Pay with CliQ', 'ادفعوا بكليك');
    body.append(sum, info, el('p', '', other ? say('This is a trial payment: no real money is taken.', 'هاد دفع تجريبي: ما بتنسحب مصاري حقيقية.') : say('Payment goes through CliQ. This is a trial payment: no real money is taken.', 'الدفع عن طريق كليك. هاد دفع تجريبي: ما بتنسحب مصاري حقيقية.')), actionsBox(go, other, back), status);
    const d = S.dialog(say('Pay for the session', 'ادفعوا للجلسة'), [body], () => busy);
  }
  function payError(text) {
    if (!S.ar()) return text;
    return [[/already paid/, 'هالجلسة مدفوعة. حدّثوا الصفحة.'], [/has passed/, 'فات وقت هالجلسة. اطلبوا وقت ثاني.'], [/Too many/, 'محاولات كثيرة. استنّوا شوي وجرّبوا مرة ثانية.'], [/fee changed/, 'تغيّر السعر. حدّثوا الصفحة وشوفوه.'], [/session ended/, 'خلصت جلستكم. سجّلوا الدخول مرة ثانية.']].find(([r]) => r.test(text))?.[1] || 'ما زبط الدفع، وما انسحب إشي. جرّبوا مرة ثانية.';
  }
  // ---------- questions for the specialist (Rafiq's AI suggests, the family edits) ----------
  const questionsOf = b => written.has(b.id) ? written.get(b.id) : b.familyQuestions || '';
  function askQuestions(b) {
    let busy = false; const area = el('textarea'), status = line(), hint = el('p', '', say('Write what you want to ask, or let Rafiq suggest. The specialist sees them before the session.', 'اكتبوا شو بدكم تسألوا، أو خلّوا رفيق يقترح. المختص بيشوفهم قبل الجلسة.'));
    area.rows = 8; area.maxLength = 1500; area.dir = 'auto'; area.value = questionsOf(b); area.setAttribute('aria-label', say('Your questions', 'أسئلتكم')); area.placeholder = say('For example: how can we help at home?', 'مثلًا: كيف بنقدر نساعد بالبيت؟');
    const lock = on => { busy = suggest.disabled = save.disabled = on; };
    const suggest = button('screen-flow-secondary', say('✨ Rafiq, suggest questions', '✨ رفيق، اقترح أسئلة'), async () => {
      const old = area.value.trim(); lock(true); const stop = T.working(status, say('Rafiq is preparing questions…', 'رفيق عم يجهّز الأسئلة…'));
      try {
        const answer = await T.post('/parent/ai/session-questions', { bookingId: b.id }); stop(); const lines = (answer.questions || []).map((q, i) => (i + 1) + '. ' + q); if (answer.bring?.length) lines.push('', say('To bring:', 'شو نجيب معنا:'), ...answer.bring.map(x => '- ' + x));
        area.value = ((old ? old + '\n\n' : '') + lines.join('\n')).slice(0, 1500); status.textContent = answer.source === 'ai' ? say('Edit them as you like, then save.', 'عدّلوا عليهم زي ما بدكم، واحفظوا.') : say('Rafiq is busy now, so these are general questions. Edit them, then save.', 'رفيق مشغول هلأ، فهاي أسئلة عامة. عدّلوها واحفظوا.');
      } catch (error) { stop(); status.textContent = error.message; } lock(false); area.focus();
    }), save = button('screen-flow-primary', say('Save', 'احفظوا'), async () => {
      lock(true); status.textContent = say('Saving…', 'عم ينحفظ…'); const text = area.value.trim();
      try { await T.post('/parent/ai/save-questions', { bookingId: b.id, text }); written.set(b.id, text); busy = false; said = text ? say('Saved. The specialist will see your questions.', 'انحفظت، والمختص بيشوف أسئلتكم.') : say('Your questions were removed.', 'انشالت الأسئلة.'); d.close(); draw(); root.querySelector('.ap-said')?.focus(); } catch (error) { lock(false); status.textContent = error.message; }
    });
    const d = S.dialog(say('Your questions for the session', 'أسئلتكم للجلسة'), [hint, area, actionsBox(save, suggest), status], () => busy);
  }
  // ---------- rating ----------
  function askRating(b) {
    let stars = 0, busy = false; const status = line(), row = el('div', 'ap-stars'), area = el('textarea'); area.rows = 3; area.maxLength = 1000; area.dir = 'auto'; area.placeholder = say('A few words, if you like', 'كم كلمة، إذا حابين'); area.setAttribute('aria-label', area.placeholder); row.setAttribute('role', 'group'); row.setAttribute('aria-label', say('Stars', 'النجوم'));
    const paint = () => [...row.children].forEach((x, i) => { x.classList.toggle('is-on', i < stars); x.setAttribute('aria-pressed', String(i + 1 === stars)); });
    for (let i = 1; i <= 5; i++) { const x = button('ap-star', '★', () => { stars = i; paint(); }); x.setAttribute('aria-label', say(i + ' out of 5', i + ' من 5')); row.append(x); } paint();
    const named = el('input'), nameBox = el('label', 'ap-named'); named.type = 'checkbox'; nameBox.append(named, say(' Show my name (otherwise it is anonymous)', ' اظهروا اسمي (بدونها بيكون مجهول)'));
    const send = button('screen-flow-primary', say('Send', 'ابعتوا'), async () => {
      if (!stars) { status.textContent = say('Choose the stars first.', 'اختاروا النجوم أول.'); row.firstChild.focus(); return; } busy = send.disabled = true; status.textContent = say('Sending…', 'عم ينبعت…');
      try { await change(b, 'review', { rating: stars, comment: area.value, showName: named.checked }); busy = false; said = say('Thank you. Your rating was sent.', 'شكرًا، وصل تقييمكم.'); d.close(); draw(); root.querySelector('.ap-said')?.focus(); } catch (error) { busy = send.disabled = false; status.textContent = error.message; }
    });
    const d = S.dialog(say('How was the session?', 'كيف كانت الجلسة؟'), [row, area, el('p', '', say('Families see it on the specialist’s page. Please leave children’s names out.', 'بيشوفوه الأهل على صفحة المختص. ما تكتبوا أسماء أطفال.')), nameBox, actionsBox(send), status], () => busy);
  }
  function calendar(b) {
    const start = A.startOf(b.date, b.time), end = new Date(start.getTime() + (Number(b.durationMinutes) || 60) * 60000), stamp = d => d.toISOString().replace(/[-:]/g, '').replace(/\.\d{3}/, ''), clean = x => String(x).replace(/([\\;,])/g, '\\$1');
    const text = ['BEGIN:VCALENDAR', 'VERSION:2.0', 'PRODID:-//RAFIQ//Appointments//EN', 'BEGIN:VEVENT', 'UID:' + b.id.replace(/[^\w-]/g, '') + '@rafiq.local', 'DTSTAMP:' + stamp(new Date()), 'DTSTART:' + stamp(start), 'DTEND:' + stamp(end), 'SUMMARY:' + clean(say('Rafiq: ', 'رفيق: ') + S.nameOf(S.of(b))), 'BEGIN:VALARM', 'TRIGGER:-PT15M', 'ACTION:DISPLAY', 'DESCRIPTION:Rafiq', 'END:VALARM', 'END:VEVENT', 'END:VCALENDAR', ''].join('\r\n');
    const url = URL.createObjectURL(new Blob([text], { type: 'text/calendar;charset=utf-8' })), a = link('', '', url); a.download = 'rafiq-appointment.ics'; document.body.append(a); a.click(); a.remove(); setTimeout(() => URL.revokeObjectURL(url), 1000);
    said = say('Open the downloaded file to add it to your calendar, with a reminder 15 minutes before.', 'افتحوا الملف اللي نزل عشان ينضاف لتقويمكم، مع تذكير قبل بربع ساعة.'); draw(); root.querySelector('.ap-said')?.focus();
  }

  // ---------- the chosen appointment ----------
  function facts(list) { const dl = el('dl', 'bk-rows'); for (const [k, v] of list) { const d = el('div'), dd = el('dd', '', v); dd.dir = 'auto'; d.append(el('dt', '', k), dd); dl.append(d); } return dl; }
  const reportLink = (cls, b) => { const a = link(cls, say('Read the report', 'اقرأوا التقرير'), 'SpecialistReport?booking=' + id(b.id)); a.onclick = () => window.RafiqCareJourney?.openReport(b); return a; };
  function steps(b, kind, report) {
    const now = { wait: 1, answer: 1, pay: 2, ready: 3, closing: 4, done: report ? 5 : 4 }[kind]; if (now === undefined) return null; const ol = el('ol', 'ap-steps');
    [say('Request', 'الطلب'), say('Reply', 'الرد'), say('Payment', 'الدفع'), say('Session', 'الجلسة'), say('Report', 'التقرير')].forEach((name, i) => { const li = el('li', i < now ? 'is-done' : i === now ? 'is-now' : '', name); if (i === now) li.setAttribute('aria-current', 'step'); ol.append(li); }); return ol;
  }
  function advice(b, kind, report) {
    const refund = b.sessionPayment?.status, opens = online(b) ? M.availability(b).opens : null;
    if (kind === 'wait') return say('The specialist has your request. You will get a notification with the reply.', 'طلبكم عند المختص. بيوصلكم إشعار أول ما يرد.');
    if (kind === 'answer') return say('The time you asked for does not suit. This time is suggested instead of ' + S.when(b).text + '.', 'الوقت اللي طلبتوه ما بناسب. هاد الوقت المقترح بدل ' + S.when(b).text + '.');
    if (kind === 'pay') return say('Your request was accepted. Pay to confirm the appointment.', 'انقبل طلبكم. ادفعوا عشان يتأكد الموعد.');
    if (kind === 'ready') return !online(b) ? say('Everything is ready. You meet in the clinic.', 'كل إشي جاهز. اللقاء بالعيادة.') : opens && opens > new Date() ? say('Everything is ready. The video room opens here 15 minutes before.', 'كل إشي جاهز. غرفة الفيديو بتنفتح من هون قبل بربع ساعة.') : say('The video room is open now.', 'غرفة الفيديو مفتوحة هلأ.');
    if (kind === 'late') return say('The time passed before a reply came. Nothing was paid. You can choose another time.', 'فات الوقت قبل ما يوصل رد. ما اندفع إشي، وبتقدروا تختاروا وقت ثاني.');
    if (kind === 'unpaid') return say('The time passed before the payment, so the session was not confirmed.', 'فات الوقت قبل الدفع، فالجلسة ما تأكدت.');
    if (kind === 'closing') return say('The report comes here after the specialist closes the session.', 'التقرير بيوصل هون بعد ما المختص ينهي الجلسة.');
    if (kind === 'done') return report ? say('The report is ready.', 'التقرير جاهز.') : say('The session is done. You will get a notification when the report is ready.', 'خلصت الجلسة. بيوصلكم إشعار لما يجهز التقرير.');
    if (kind === 'rejected') return say('The specialist could not take this request. Nothing was paid.', 'ما زبط هالطلب عند المختص. ما اندفع إشي.');
    return refund === 'refund_pending' ? say('Your ' + money(b) + ' will be returned.', 'رح يرجعلكم ' + money(b) + '.') : refund === 'refunded' ? say('Your ' + money(b) + ' was returned.', 'رجعلكم ' + money(b) + '.') : say('This appointment was cancelled. Nothing was paid.', 'هالموعد انلغى، وما اندفع إشي.');
  }
  function one(b) {
    const kind = kindOf(b), s = S.of(b), report = kind === 'done' ? A.reportFor(b) : null, when = S.when(shownTime(b)), box = el('section', 'cr-card ap-one'); box.dataset.state = kind;
    const top = el('div', 'sp-top'), who = el('div', 'sp-who'), h = el('h2'); h.append(el('bdi', '', S.nameOf(s))); h.tabIndex = -1; who.append(h, el('p', 'sp-job', S.specialtyName(s))); top.append(S.face(s), who, pill(b));
    const time = el('div', 'ap-when'), icon = el('span', 'ap-icon'), words = el('div'); icon.innerHTML = svg('calendar', 26); words.append(el('strong', '', when.day), el('span', '', when.time + say(', ', '، ') + (online(b) ? say('online', 'أونلاين') : say('in the clinic', 'بالعيادة')))); time.append(icon, words);
    box.append(top, time); if (!online(b) && ['wait', 'answer', 'pay', 'ready'].includes(kind)) box.append(S.place(s, child.id)); const track = steps(b, kind, report); if (track) box.append(track); box.append(el('p', 'ap-advice', advice(b, kind, report)));
    const words2 = kind === 'answer' ? b.proposal?.note : kind === 'rejected' ? b.declineReason : ''; if (words2) { const q = el('blockquote', 'ap-quote', words2); q.dir = 'auto'; q.dataset.userContent = ''; box.append(q); }
    const main = [], more = [], again = () => link('screen-flow-primary', say('Choose another time', 'اختاروا وقت ثاني'), 'Booking?specialist=' + id(b.specialistId)), others = () => link('screen-flow-secondary', say('Other specialists', 'مختصين ثانيين'), 'Specialists'), questions = cls => button(cls, questionsOf(b) ? say('Your questions', 'أسئلتكم') : say('Prepare your questions', 'جهّزوا أسئلتكم'), () => askQuestions(b));
    if (kind === 'answer') { const yes = button('screen-flow-primary', say('Accept this time', 'بناسبنا'), () => { no.disabled = true; quick(b, 'acceptProposal', say('Great. Now pay to confirm the appointment.', 'تمام. هلأ ادفعوا عشان يتأكد الموعد.'), yes); }), no = button('screen-flow-secondary', say('It does not suit us', 'ما بناسبنا'), () => { yes.disabled = true; quick(b, 'declineProposal', say('The request is closed. You can choose another time.', 'انسكّر الطلب. بتقدروا تختاروا وقت ثاني.'), no); }); main.push(yes, no); }
    if (kind === 'pay') main.push(button('screen-flow-primary', (document.getElementById('payPalForm') ? say('Pay ' + money(b), 'ادفعوا ' + money(b)) : say('Pay with CliQ: ' + money(b), 'ادفعوا بكليك: ' + money(b))), () => askPay(b)), questions('screen-flow-secondary'));
    if (kind === 'ready') { if (canEnter(b)) main.push(link('screen-flow-primary', say('Enter the video room', 'ادخلوا غرفة الفيديو'), M.url(b.id))); main.push(questions(canEnter(b) ? 'screen-flow-secondary' : 'screen-flow-primary')); }
    if (kind === 'wait') main.push(questions('screen-flow-primary'));
    if (kind === 'done') { if (report) main.push(reportLink('screen-flow-primary', b)); if (!b.review) main.push(button(report ? 'screen-flow-secondary' : 'screen-flow-primary', say('Rate the session', 'قيّموا الجلسة'), () => askRating(b))); more.push(link('sp-link', say('Book again', 'احجزوا كمان مرة'), 'Booking?specialist=' + id(b.specialistId)), link('sp-link', say('Ask for ongoing follow-up', 'اطلبوا متابعة مستمرة'), 'FollowUpRequest?specialist=' + id(b.specialistId) + '&child=' + id(child.id))); }
    if (['late', 'unpaid', 'rejected', 'cancelled'].includes(kind)) main.push(again(), others());
    if (['wait', 'pay', 'ready'].includes(kind) && window.RafiqSupportStart?.enabled(child)) more.push(link('sp-link', say('Prepare for the visit', 'جهّزوا للزيارة'), 'SupportVisit?child=' + id(child.id)));
    if (['pay', 'ready'].includes(kind)) more.push(button('sp-link', say('Add to my calendar', 'ضيفوه للتقويم'), () => calendar(b)));
    if (['wait', 'pay', 'ready'].includes(kind)) more.push(button('sp-link ap-cancel', kind === 'wait' ? say('Cancel the request', 'الغوا الطلب') : say('Cancel the appointment', 'الغوا الموعد'), () => askCancel(b)));
    if (['late', 'unpaid'].includes(kind)) more.push(button('sp-link ap-cancel', say('Close this request', 'سكّروا هالطلب'), () => askCancel(b)));
    if (main.length) box.append(actionsBox(...main));
    const pay = b.sessionPayment, list = ['late', 'unpaid', 'rejected', 'cancelled'].includes(kind) ? [] : [[say('Session', 'الجلسة'), money(b) + (A.isPaid(b) ? say(', paid', '، مدفوعة') : '')]]; if (pay?.reference) list.push([say('Payment reference', 'رقم الدفع'), pay.reference]); if (b.reason) list.push([say('Your note', 'ملاحظتكم'), b.reason]); if (questionsOf(b)) list.push([say('Your questions', 'أسئلتكم'), questionsOf(b)]);
    if (b.review) list.push([say('Your rating', 'تقييمكم'), '★'.repeat(b.review.rating) + (b.review.comment ? ' ' + b.review.comment : '')]); if (list.length) box.append(facts(list));
    if (more.length) { const foot = el('div', 'ap-more'); foot.append(...more); box.append(foot); } return box;
  }

  // ---------- the page ----------
  function row(b, current) {
    const when = S.when(shownTime(b)), x = button('ap-row', '', () => { chosen = b.id; said = ''; draw(); if (innerWidth <= 1000) root.querySelector('.ap-one').scrollIntoView({ block: 'start' }); root.querySelector('.ap-one h2').focus({ preventScroll: true }); }); x.setAttribute('aria-pressed', String(current)); x.dataset.booking = b.id;
    const words = el('span', 'ap-words'), name = el('strong'); name.append(el('bdi', '', S.nameOf(S.of(b)))); words.append(name, el('small', '', when.day + say(', ', '، ') + when.time)); x.append(S.face(S.of(b)), words, pill(b)); return x;
  }
  function draw() {
    document.title = say('Appointments | RAFIQ', 'المواعيد | رفيق'); const tabs = root.querySelector(':scope>.parent-records-tabs'), list = rows(), open = list.filter(b => !A.over(b)).sort((a, b) => rank(a) - rank(b) || at(a) - at(b)), past = list.filter(b => A.over(b)).sort((a, b) => at(b) - at(a));
    const current = list.find(b => b.id === chosen) || open[0] || past[0] || null, head = el('div', 'ap-head'), h = el('h1', '', say(childName() + '’s appointments', 'مواعيد ' + childName())), view = [head]; head.append(h);
    if (list.length) head.append(link('screen-flow-secondary', say('Book a session', 'احجزوا جلسة'), 'Specialists'));
    if (said) { const p = el('p', 'ap-said', said); p.setAttribute('role', 'status'); p.tabIndex = -1; view.push(p); }
    if (!current) { const box = el('section', 'cr-card pf-missing'), a = el('div', 'bk-actions'); a.append(link('screen-flow-primary', say('Find a specialist', 'لاقوا مختص'), 'Specialists'), link('screen-flow-secondary', say('Tell Rafiq what worries you', 'احكوا لرفيق شو مقلقكم'), 'Screening')); box.append(el('h2', '', say('No appointments yet', 'لسا ما في مواعيد')), el('p', '', say('When you book a session, you will follow it here: the reply, the payment, the video room and the report.', 'لما تحجزوا جلسة بتتابعوها من هون: الرد، والدفع، وغرفة الفيديو، والتقرير.')), a); view.push(box); }
    else {
      if (earlier === null || !open.length || !past.length) earlier = !open.length; if (chosen && list.some(b => b.id === chosen)) earlier = past.includes(current); const grid = el('div', 'ap-top'), side = el('aside', 'cr-card ap-side'), shown = earlier ? past : open, many = all ? shown : shown.slice(0, FEW);
      if (open.length && past.length) { const pick = el('div', 'ap-pick'); for (const [is, label] of [[false, say('Coming up', 'الجاي')], [true, say('Earlier', 'السابق')]]) { const x = button('', label + ' (' + (is ? past : open).length + ')', () => { chosen = null; earlier = is; all = false; said = ''; chosen = (is ? past : open)[0].id; draw(); root.querySelectorAll('.ap-pick button')[Number(is)].focus(); }); x.setAttribute('aria-pressed', String(is === earlier)); pick.append(x); } side.append(pick); }
      else side.append(el('h2', '', earlier ? say('Earlier', 'السابق') : say('Coming up', 'الجاي'))); const ul = el('div', 'ap-list'); if (!many.includes(current)) many.push(current); ul.append(...many.map(b => row(b, b === current))); side.append(ul);
      if (shown.length > many.length) side.append(button('sp-link', say('Show all', 'شوفوا الكل'), () => { all = true; draw(); })); grid.append(one(current), side); if (list.length === 1) grid.classList.add('is-single'); view.push(grid); doorOpen = canEnter(current);
    }
    root.replaceChildren(...(tabs ? [tabs] : []), ...view);
  }

  root.dataset.noTranslate = '';
  try {
    const kids = window.RafiqSetup.readChildren(), asked = A.read().find(b => b.id === chosen), wanted = asked?.childId || params.get('child') || window.RafiqFamily.selected(); child = kids.find(c => c.id === wanted) || kids[0]; if (!child) { location.replace('Onboarding'); return; }
    if (window.RafiqFamily.selected() !== child.id) window.RafiqFamily.select(child.id);
    draw(); K.onLang(draw);
    // The video room button appears by itself when its time comes.
    setInterval(() => { const b = rows().find(x => x.id === root.querySelector('.ap-row[aria-pressed=true]')?.dataset.booking); if (b && canEnter(b) !== doorOpen && !document.querySelector('dialog[open]')) draw(); }, 20000);
  } catch { root.replaceChildren(el('p', 'cr-card', say('The page could not load. Please reload it; your records are safe.', 'ما قدرنا نفتح الصفحة. حدّثوها، وسجلاتكم محفوظة.'))); }
});
