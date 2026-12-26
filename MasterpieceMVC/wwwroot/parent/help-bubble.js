/* "Ask Rafiq" — the one helper on every parent page.
   Questions about the site are answered at once with ready answers for the page (and its steps, from
   parent-step-guide.js). Anything else typed here goes to the AI through /parent/data/ai-ask, the same action
   as the full conversation page: the server checks safety rules, the child's records and the daily allowance,
   and keeps the question and the answer in that conversation. */
(() => {
  'use strict';
  if (window.top !== window && window.parent?.document?.getElementById('rafiqHelp')) { /* nested frames: fine */ }
  const page = location.pathname.split('/').pop() || 'ParentDashboard';
  // The cards of something Rafiq prepared (Views/Parent/_RafiqCard.cshtml), in this helper and on the full conversation page.
  window.RafiqActs = {
    show(a, kept) {
      const box = document.createElement('div'); box.className = 'ra'; box.innerHTML = a.cards || '';
      const link = (label, href) => { const x = document.createElement('a'); x.className = 'ra-link'; x.textContent = label; x.href = href; return x; };
      if (a.href) box.append(link(a.label, a.href));
      box.addEventListener('click', e => { if (e.target.closest('[data-ra-no]')) e.target.closest('form').remove(); });
      box.addEventListener('submit', async e => {
        e.preventDefault(); const f = e.target, go = f.querySelector('.primary'), problem = f.querySelector('.ra-problem'); if (go.disabled) return;
        go.disabled = true; problem.textContent = '';
        const sorry = f.lang === 'ar' ? 'ما زبطت. تأكدوا من الإنترنت وجرّبوا مرة ثانية.' : 'This did not work. Check your connection and try again.';
        try {
          const r = await fetch(f.action, { method: 'POST', credentials: 'same-origin', body: new URLSearchParams(new FormData(f)) }), text = await r.text();
          if (!r.ok || r.redirected) throw Error(r.status < 500 && !r.redirected && text.length < 200 ? text : sorry);
          const d = JSON.parse(text), done = document.createElement('p'); done.className = 'ra-done'; done.dir = f.dir; done.textContent = '✓ ' + d.text; done.setAttribute('role', 'status');
          box.replaceChildren(done, link(d.label, d.href)); kept?.('✓ ' + d.text);
        } catch (x) { problem.textContent = x instanceof TypeError || x instanceof SyntaxError ? sorry : x.message; go.disabled = false; }
      });
      return box;
    }
  };
  if (page === 'AiAssistant' || page === 'Onboarding') return;
  const p = (en, ar) => ({ en, ar });
  const ar = () => (document.documentElement.lang || 'ar') !== 'en';
  const t = v => (v && typeof v === 'object' ? v[ar() ? 'ar' : 'en'] : v);
  const childName = () => { try { const id = window.RafiqFamily?.selected?.(); return window.RafiqSetup?.readChildren?.().find(c => c.id === id)?.name || ''; } catch { return ''; } };
  const N = () => childName() || (ar() ? 'طفلكم' : 'your child');
  const qa = (q, a, link, kw) => ({ q, a, link, kw: kw || [] });
  const L = (href, en, arText) => ({ href, label: p(en, arText) });

  // Page content: what it is, what you get, quick questions
  const PAGES = {
    'ParentDashboard': { name: p('Home', 'الرئيسية'),
      what: () => p('Your starting point every day: where ' + N() + ' is in the journey, one clear next step, and what happened this week.', 'نقطة البداية كل يوم: وين ' + N() + ' بالرحلة، خطوة وحدة واضحة، وشو صار هالأسبوع.'),
      benefit: p('You don’t need to visit every page — just follow “Your next step”.', 'مش لازم تفوتوا كل الصفحات — بس امشوا ورا «خطوتكم الجاية».'),
      qs: [
        qa(p('What are the 4 stations?', 'شو هي المحطات الأربع؟'), p('Get to know → Play and observe → Ask for support → Follow up. “You are here” moves with your child’s situation, so you always know where you are.', 'نتعرّف ← نلعب ونلاحظ ← نطلب دعم ← نتابع. «أنتم هون» بتتحرك حسب وضع طفلكم، فدايمًا بتعرفوا وين إنتو.'), null, ['محطات', 'رحلة', 'station', 'journey']),
        qa(p('How do I switch child?', 'كيف أبدّل بين الأطفال؟'), p('Tap the child’s name on the card at the top, or the child picker in the top bar. Every page then shows that child.', 'اضغطوا على اسم الطفل بالكرت فوق، أو على اسم الطفل بالشريط العلوي. كل الصفحات بتصير عن هالطفل.'), null, ['ابدل', 'طفل', 'اولاد', 'switch', 'child']),
        qa(p('What is “This week”?', 'شو يعني «هالأسبوع»؟'), p('A quick count of activities, notes from home and specialist reports in the last 7 days — small steps that add up.', 'عدّ سريع للأنشطة وملاحظات البيت وتقارير المختص بآخر ٧ أيام — خطوات صغيرة بتتجمّع.'), L('Milestones', 'Add a note', 'أضيفوا ملاحظة'), ['اسبوع', 'week', 'ملاحظات'])
      ] },
    'ChildProfile': { name: p('Child profile', 'ملف الطفل'),
      what: () => p(N() + '’s basic details and story in one place.', 'بيانات ' + N() + ' وحكايته بمكان واحد.'),
      benefit: p('The more of the story you fill in, the better the suggested activities and next steps.', 'كل ما كمّلتوا الحكاية، بتصير الأنشطة والخطوات المقترحة أدق.'),
      qs: [
        qa(p('How do I edit the details?', 'كيف أعدّل البيانات؟'), p('Use “Edit” at the top for the name and birth date, or tap any card in the story.', 'من زر «تعديل» فوق للاسم وتاريخ الميلاد، أو اكبسوا على أي كرت بالحكاية.'), null, ['عدل', 'تعديل', 'edit', 'بيانات']),
        qa(p('How do I switch child?', 'كيف أبدّل بين أطفالي؟'), p('Tap the child’s name at the top of any page, then pick the child. You can add another child from the same menu.', 'اكبسوا على اسم الطفل فوق بأي صفحة، واختاروا الطفل. ومن نفس القائمة بتضيفوا طفل تاني.'), null, ['بدل', 'تبديل', 'طفل تاني', 'switch', 'another child']),
        qa(p('Who are caregivers?', 'مين مقدمو الرعاية؟'), p('Open “Family” at the top. You can invite the other parent or a grandparent to follow ' + N() + ' with you. You choose what they can do.', 'من زر «العيلة» فوق بتقدروا تعزموا الأب أو الجدّة يتابعوا معكم. وإنتو بتختاروا شو بيقدروا يعملوا.'), null, ['رعاية', 'اب', 'جدة', 'caregiver', 'invite']),
        qa(p('Why fill in the story?', 'ليش أعبّي الحكاية؟'), p('It helps Rafiq suggest activities at the right level and gives a specialist a quick picture before a session.', 'بتساعد رفيق يقترح أنشطة على المستوى الصح، وبتعطي المختص صورة سريعة قبل الجلسة.'), null, ['حكاية', 'story', 'ليش'])
      ] },
    'Health': { name: p('Health and vaccines', 'الصحة والمطاعيم'),
      what: () => p(N() + '’s vaccines on the Jordan schedule, height and weight, and doctor-visit notes.', 'مطاعيم ' + N() + ' حسب جدول الأردن، الطول والوزن، وملاحظات زيارات الطبيب.'),
      benefit: p('You always know which vaccine is next, and you have everything ready for the doctor.', 'بتعرفوا دايمًا شو المطعوم الجاي، وكل إشي جاهز للطبيب.'),
      qs: [
        qa(p('How do I record a vaccine?', 'كيف أسجّل مطعوم؟'), p('Choose the visit on the vaccine line, then press “Record the whole visit” or “Record” next to one dose. The date is filled in for you; change it if needed and save.', 'اختاروا الزيارة من خط المطاعيم، واضغطوا «سجّلوا الزيارة كلها» أو «سجّلوا» جنب جرعة وحدة. التاريخ بيطلع جاهز، عدّلوه إذا لازم واحفظوا.'), null, ['مطعوم', 'لقاح', 'سجل', 'vaccine', 'record']),
        qa(p('What does “Not recorded” mean?', 'شو يعني «مش مسجّل»؟'), p('The usual date for that visit has passed and no dose is recorded. If it was given, record the date; if not, check with your health centre.', 'موعد الزيارة المعتاد مرّ وما في جرعة مسجّلة. إذا أخذها سجّلوا التاريخ، وإذا لا راجعوا المركز الصحي.'), null, ['متاخر', 'overdue', 'late']),
        qa(p('Is this the official schedule?', 'هل هاد الجدول الرسمي؟'), p('It follows the Jordan Ministry of Health programme as a guide. Always confirm with the vaccination card or your health centre.', 'هو دليل حسب برنامج وزارة الصحة الأردنية. تأكدوا دايمًا من بطاقة التطعيم أو المركز الصحي.'), null, ['رسمي', 'وزارة', 'official']),
        qa(p('How do I add height or weight?', 'كيف أضيف طول أو وزن؟'), p('Press “Add a measurement” on the Height and weight card beside the vaccines.', 'من زر «أضيفوا قياس» على كرت الطول والوزن جنب المطاعيم.'), null, ['طول', 'وزن', 'height', 'weight'])
      ] },
    'Album': { name: p('Memories', 'الذكريات'),
      what: () => p(N() + '’s photos and sweet moments, sorted by date.', 'صور ' + N() + ' ولحظاته الحلوة، مرتّبة حسب التاريخ.'),
      benefit: p('A private album saved to your account.', 'ألبوم خاص محفوظ بحسابكم.'),
      qs: [qa(p('How do I add photos?', 'كيف أضيف صور؟'), p('Press “Add photos”, pick from your phone or computer, then save.', 'اضغطوا «إضافة صور»، اختاروا من جوالكم أو جهازكم، واحفظوا.'), null, ['صور', 'اضيف', 'photo']), qa(p('Who can see them?', 'مين بيشوفهم؟'), p('Only your family. Nothing is shared automatically.', 'بس عيلتكم. ما في إشي بينشارك لحاله.'), null, ['مين', 'خصوصية', 'privacy'])] },
    'Activities': { name: p('Play and observe', 'نلعب ونلاحظ'),
      what: () => p('Short activities matched to ' + N() + '’s age.', 'أنشطة قصيرة على قد عمر ' + N() + '.'),
      benefit: p('Ten minutes of play a day builds skills — and you learn what your child enjoys.', 'عشر دقايق لعب باليوم بتبني مهارات — وبتعرفوا شو بيحب طفلكم.'),
      qs: [qa(p('Where do I start?', 'من وين أبلّش؟'), p('Press “Start playing”. It takes about 10 minutes, one step per screen.', 'اضغطوا «يلا نلعب». بياخد حوالي ١٠ دقايق، خطوة بكل شاشة.'), L('DailyActivity', 'Today’s activity', 'نشاط اليوم'), ['ابلش', 'نشاط', 'start', 'activity']), qa(p('Why save the reaction?', 'ليش أسجّل ردة فعله؟'), p('It goes into the growth journal, so you (and a specialist) can see progress over time.', 'بتروح على سجل النمو، فبتشوفوا (والمختص كمان) التقدّم مع الوقت.'), null, ['سجل', 'ردة', 'save'])] },
    'DailyActivity': { name: p('Today’s activity', 'نشاط اليوم'),
      what: () => p('One activity for today, step by step.', 'نشاط واحد لليوم، خطوة خطوة.'), benefit: p('Simple play that fits ' + N() + '’s age, then a quick note on how it went.', 'لعب بسيط على قد عمر ' + N() + '، وبعدها ملاحظة سريعة كيف مشي.'),
      qs: [qa(p('What if my child is not interested?', 'إذا طفلي ما تفاعل؟'), p('That is fine — stop and choose “Not for us”. Try again another day; it still tells you something useful.', 'عادي — وقّفوا واختاروا «مش مناسب إلنا». جرّبوا يوم ثاني؛ وهاد كمان معلومة مفيدة.'), null, ['ما تفاعل', 'رفض', 'not interested'])] },
    'Milestones': { name: p('Growth journal', 'سجل النمو'),
      what: () => p('What most children do at ' + N() + '’s age, plus your notes from home.', 'شو بيعملوا أغلب الأطفال بعمر ' + N() + '، وملاحظاتكم من البيت.'),
      benefit: p('Tick what you have seen. If several skills are “not yet”, Rafiq suggests a next step early.', 'علّموا اللي شفتوه. إذا كذا مهارة «لسا»، رفيق بيقترح خطوة بدري.'),
      qs: [qa(p('Is this a test?', 'هل هاد اختبار؟'), p('No. It is a checklist from the CDC to help you notice. Every child has their own pace.', 'لا. هاي قائمة من CDC بتساعدكم تلاحظوا. كل طفل إله وتيرته.'), null, ['اختبار', 'تشخيص', 'test']), qa(p('What if a skill is “not yet”?', 'إذا مهارة «لسا»؟'), p('Keep watching and try a related activity. If two or more are “not yet”, it is worth talking to a doctor or specialist.', 'ضلّوا راقبوا وجرّبوا نشاط إله علاقة. إذا مهارتين أو أكثر «لسا»، بيستاهل تحكوا مع طبيب أو مختص.'), L('Screening', 'I have a concern', 'عندي قلق'), ['لسا', 'not yet', 'متاخر']), qa(p('How do I write a note?', 'كيف أكتب ملاحظة؟'), p('Use “What did you notice today?” beside your notes. One sentence about a real moment is enough.', 'من «شو لاحظتوا اليوم؟» جنب الملاحظات. جملة وحدة عن موقف حقيقي بتكفّي.'), null, ['ملاحظة', 'اكتب', 'note'])] },
    'SupportAreas': { name: p('Support areas', 'مجالات الدعم'),
      what: () => p('Two doors (a worry or a diagnosis) and 11 areas of support.', 'بابين (قلق أو تشخيص) و١١ مجال دعم.'), benefit: p('Find the right topic, the services for it, and the right specialist.', 'بتلاقوا الموضوع الصح، والخدمات إله، والمختص المناسب.'),
      qs: [qa(p('Which door should I choose?', 'أي باب أختار؟'), p('“Something worries me” if there is no diagnosis yet; “My child has a diagnosis” if a professional already diagnosed your child.', '«في إشي مقلقني» إذا لسا ما في تشخيص؛ «طفلي عنده تشخيص» إذا مختص شخّصه قبل.'), null, ['باب', 'اختار', 'door']), qa(p('Does browsing change anything?', 'التصفّح بيغيّر إشي؟'), p('No — browsing never changes your child’s profile.', 'لا — التصفّح ما بيغيّر ملف طفلكم أبدًا.'), null, ['يغير', 'ملف'])] },
    'Screening': { name: p('I have a concern', 'عندي قلق'),
      what: () => p('Tell Rafiq what worries you, and get two or three clear steps.', 'احكوا لرفيق شو مقلقكم، وبيقترح عليكم خطوتين أو 3 واضحين.'), benefit: p('You get a summary you can share with a specialist — not a diagnosis.', 'بتطلعوا بملخص بتقدروا تشاركوه مع مختص — مش تشخيص.'),
      qs: [qa(p('How long does it take?', 'قديش بياخد وقت؟'), p('A few minutes: write what worries you, answer short questions, and see your steps.', 'كم دقيقة: اكتبوا شو مقلقكم، جاوبوا أسئلة قصيرة، وشوفوا خطواتكم.'), null, ['قديش', 'وقت', 'long']), qa(p('What does the result mean?', 'شو بتعني النتيجة؟'), p('It is a suggestion from your own answers: keep watching, a consultation may help, or talk to someone soon. It always explains why.', 'هي اقتراح من إجاباتكم: راقبوا، أو استشارة ممكن تفيد، أو احكوا مع حدا قريبًا. ودايمًا بتشرح ليش.'), null, ['نتيجة', 'result']), qa(p('Will the specialist see my answers?', 'المختص رح يشوف إجاباتي؟'), p('Only if you choose to attach the summary to a booking — and you can edit it first.', 'بس إذا اخترتوا تضيفوا الملخص للحجز — وبتقدروا تعدّلوه قبل.'), null, ['مختص', 'يشوف', 'share'])] },
    'Specialists': { name: p('Find a specialist', 'البحث عن مختص'),
      what: () => p('Verified specialists, their ratings and fees.', 'مختصين موثّقين، تقييماتهم وأسعارهم.'), benefit: p('Open a profile to see experience, qualifications and free times before you book.', 'افتحوا الملف وشوفوا الخبرة والمؤهل والمواعيد الفاضية قبل ما تحجزوا.'),
      qs: [qa(p('How do I choose?', 'كيف أختار مختص؟'), p('Start with the specialty that matches your concern, then compare reviews, experience and session type (online or clinic).', 'ابدأوا بالتخصص اللي بيناسب قلقكم، وبعدين قارنوا التقييمات والخبرة ونوع الجلسة (أونلاين أو عيادة).'), null, ['اختار', 'مختص', 'choose']), qa(p('What does “Verified by Rafiq” mean?', 'شو يعني «موثّق من رفيق»؟'), p('The Rafiq team checked the specialist’s licence before they could accept bookings.', 'فريق رفيق تحقق من رخصة المختص قبل ما يقدر يستقبل حجوزات.'), null, ['موثق', 'verified'])] },
    'SpecialistProfile': { name: p('Specialist profile', 'ملف المختص'),
      what: () => p('Get to know the specialist, and see the nearest free times.', 'تعرّفوا على المختص، وشوفوا أقرب المواعيد الفاضية.'), benefit: p('Decide with confidence before booking.', 'بتقرّروا وإنتو مرتاحين قبل الحجز.'),
      qs: [qa(p('Where does the star rating come from?', 'من وين التقييم بالنجوم؟'), p('Only families who completed a session through Rafiq can leave one.', 'بس العيلات اللي خلّصت جلسة عن طريق رفيق بتقيّم.'), null, ['تقييم', 'review']), qa(p('How do I book?', 'كيف أحجز؟'), p('Press a free time, or “See all free times”, then send the request.', 'اضغطوا على موعد فاضي، أو «كل المواعيد الفاضية»، وابعتوا الطلب.'), null, ['احجز', 'book'])] },
    'Booking': { name: p('Booking', 'الحجز'), what: () => p('Choose a time and send a request to the specialist.', 'اختاروا وقت وابعتوا طلب للمختص.'), benefit: p('Nothing to pay now. You pay with CliQ after the request is accepted (a trial payment).', 'ما في دفع هلأ. بتدفعوا بكليك بعد ما ينقبل الطلب (دفع تجريبي).'), qs: [qa(p('Can I change the time later?', 'بقدر أغيّر الموعد بعدين؟'), p('Yes — usually for free up to 24 hours before. Check the specialist’s cancellation note.', 'آه — عادة مجانًا لحد ٢٤ ساعة قبل. شوفوا سياسة الإلغاء عند المختص.'), null, ['غير', 'الغاء', 'cancel'])] },
    'Bookings': { name: p('Appointments and reports', 'المواعيد والتقارير'), what: () => p('All of ' + N() + '’s sessions and the specialists’ reports.', 'كل جلسات ' + N() + ' وتقارير المختصين.'), benefit: p('Open a report, then use “Practise at home” to turn it into small steps.', 'افتحوا التقرير، وبعدين «نطبّق بالبيت» عشان يصير خطوات صغيرة.'), qs: [qa(p('Where is the video link?', 'وين رابط الجلسة؟'), p('Open the appointment. “Enter the video room” appears 15 minutes before an online session that is paid.', 'افتحوا الموعد. زر «ادخلوا غرفة الفيديو» بيظهر قبل الجلسة الأونلاين المدفوعة بربع ساعة.'), null, ['رابط', 'فيديو', 'video']), qa(p('When do I pay?', 'إمتى بدفع؟'), p('Only after the specialist accepts. “Pay with CliQ” then appears on the appointment.', 'بس بعد ما المختص يقبل. وقتها بيظهر زر «ادفعوا بكليك» على الموعد.'), null, ['دفع', 'ادفع', 'كليك', 'pay', 'cliq']), qa(p('When does the report arrive?', 'إمتى بيوصل التقرير؟'), p('After the specialist writes it — waiting for a report is normal. You will get a notification.', 'بعد ما المختص يكتبه — الانتظار طبيعي. ورح يوصلكم إشعار.'), null, ['تقرير', 'report'])] },
    'SpecialistReport': { name: p('Specialist report', 'تقرير المختص'), what: () => p('What the specialist observed and recommends for ' + N() + '.', 'شو لاحظ المختص وشو بيقترح لـ ' + N() + '.'), benefit: p('Pick one recommendation to try this week, then note how it went.', 'اختاروا اقتراح واحد تجرّبوه هالأسبوع، وسجّلوا كيف مشي.'), qs: [qa(p('What do I do now?', 'شو أعمل هلّق؟'), p('Choose one idea from the report, try it at home this week, press “We tried it” next to it, and write a short note.', 'اختاروا فكرة وحدة من التقرير، جرّبوها بالبيت هالأسبوع، واكبسوا «جرّبناها» جنبها، واكتبوا ملاحظة قصيرة.'), L('SupportPractice', 'Practise at home', 'نطبّق بالبيت'), ['هلق', 'بعدين', 'now'])] },
    'Messages': { name: p('Messages', 'الرسائل'), what: () => p('Conversations with specialists who accepted a follow-up.', 'محادثات مع المختصين اللي قبلوا متابعة.'), benefit: p('Ask quick questions between sessions and share notes you choose.', 'اسألوا أسئلة سريعة بين الجلسات وشاركوا الملاحظات اللي بتختاروها.'), qs: [qa(p('Why can’t I message a specialist?', 'ليش ما بقدر أراسل مختص؟'), p('Messaging opens after the specialist accepts a follow-up request.', 'المراسلة بتنفتح بعد ما المختص يقبل طلب المتابعة.'), null, ['راسل', 'رسالة', 'message'])] },
    'FollowUpRequest': { name: p('Ask for follow-up', 'طلب متابعة'), what: () => p('Ask a specialist to keep following ' + N() + ' between sessions.', 'اطلبوا من المختص يتابع ' + N() + ' بين الجلسات.'), benefit: p('When it is accepted, you can write to each other in Messages.', 'لما ينقبل الطلب، بتقدروا تراسلوا بعض من الرسائل.'), qs: [qa(p('Can I stop sharing later?', 'بقدر أوقف المشاركة بعدين؟'), p('Yes, at any time, from the conversation in Messages.', 'نعم، بأي وقت، من المحادثة بالرسائل.'), L('Messages', 'Messages', 'الرسائل'), ['وقف', 'مشاركة', 'stop'])] },
    'SupportPractice': { name: p('Practise at home', 'نطبّق بالبيت'), what: () => p('Turn the specialist’s advice into small steps at home.', 'حوّلوا نصايح المختص لخطوات صغيرة بالبيت.'), benefit: p('Your notes show the specialist what worked at the next visit.', 'ملاحظاتكم بتورجي المختص شو زبط بالزيارة الجاية.'), qs: [] },
    'Settings': { name: p('Settings', 'الإعدادات'), what: () => p('Your account, language and privacy.', 'حسابكم، اللغة والخصوصية.'), benefit: p('Change language anytime from here or from My account.', 'غيّروا اللغة بأي وقت من هون أو من «حسابي».'), qs: [] },
    'Subscription': { name: p('My plan', 'خطتي'), what: () => p('Free or Plus plan for your family.', 'الخطة المجانية أو Plus لعيلتكم.'), benefit: p('Plus adds extra activities each day.', 'Plus بيضيف أنشطة زيادة كل يوم.'), qs: [] }
  };
  const GLOBAL = [
    qa(p('How do I change the language?', 'كيف أغيّر اللغة؟'), p('Open My account (the person icon at the top) and choose العربية or English.', 'افتحوا «حسابي» (أيقونة الشخص فوق) واختاروا العربية أو English.'), null, ['لغة', 'انجليزي', 'عربي', 'language']),
    qa(p('Where are my appointments?', 'وين مواعيدي؟'), p('In Appointments at the top. Reports appear there too after the session.', 'بـ«المواعيد» فوق. والتقارير بتطلع هناك كمان بعد الجلسة.'), L('Bookings', 'Appointments', 'المواعيد'), ['موعد', 'مواعيد', 'appointment']),
    qa(p('How do I book a specialist?', 'كيف أحجز مختص؟'), p('Support → Find a specialist, open a profile, then “Book a session”.', 'الدعم ← البحث عن مختص، افتحوا الملف، وبعدين «احجزوا جلسة».'), L('Specialists', 'Find a specialist', 'لاقوا مختص'), ['احجز', 'مختص', 'book', 'specialist']),
    qa(p('Does Rafiq diagnose?', 'هل رفيق بيشخّص؟'), p('No. Rafiq helps you organise what you notice and reach the right specialist. Diagnosis is for professionals.', 'لا. رفيق بيساعدكم ترتّبوا اللي بتلاحظوه وتوصلوا للمختص الصح. التشخيص للمختصين.'), null, ['تشخيص', 'يشخص', 'diagnos']),
    qa(p('I am worried about my child', 'أنا قلقانة على طفلي'), p('Start “I have a concern”: 3 short steps and you get a clear next step.', 'ابدأوا «عندي قلق»: ٣ خطوات قصيرة وبتطلعوا بخطوة واضحة.'), L('Screening', 'I have a concern', 'عندي قلق'), ['قلق', 'قلقان', 'خايف', 'worried', 'concern'])
  ];

  const DO = qa(p('What can you do for me?', 'شو بتقدر تعمل إلنا؟'), p('Write it in one sentence and I prepare it. You confirm:\n• “Today she said mama”: I keep a note\n• “I want an appointment with a speech specialist on Sunday”\n• “Tell the doctor that the exercise worked”\n• “He had the 4-month vaccines today”', 'اكتبوها بجملة وحدة، وأنا بجهّزها وإنتو بتأكدوا:\n• «اليوم حكت كلمة ماما»: بسجّل ملاحظة\n• «بدي موعد مع أخصائي نطق يوم الأحد»\n• «احكي للدكتورة إنه التمرين زبط»\n• «أخد مطاعيم الـ4 أشهر اليوم»'), null, ['تعمل', 'بتقدر', 'do for']);
  const norm = s => String(s || '').toLowerCase().replace(/[ً-ْ]/g, '').replace(/[أإآ]/g, 'ا').replace(/ة/g, 'ه').replace(/ى/g, 'ي').replace(/[؟?!.,،]/g, ' ');
  function match(text, list) {
    const q = norm(text); if (!q.trim()) return null;
    let best = null, score = 0;
    for (const item of list) {
      let s = 0;
      for (const k of item.kw) if (q.includes(norm(k))) s += 2;
      for (const w of norm(t(item.q)).split(/\s+/)) if (w.length > 2 && q.includes(w)) s += 1;
      if (s > score) { score = s; best = item; }
    }
    return score >= 2 ? best : null;
  }

  const make = (tag, cls, text) => { const el = document.createElement(tag); if (cls) el.className = cls; if (text !== undefined) el.textContent = text; return el; };
  let panel, log, open = false;

  function say(role, text, link) {
    const b = make('div', 'rh-msg is-' + role); const words = make('p', '', text); words.dir = 'auto'; b.append(words);
    if (link) { const a = make('a', 'rh-link', t(link.label) + (ar() ? ' ←' : ' →')); a.href = link.href; b.append(a); }
    log.append(b); log.scrollTop = log.scrollHeight;
  }
  // Something to do ("I want an appointment", "save a note") goes to Rafiq, not to the ready answers about the site.
  const TASK = /^(بدي|بدنا|i want|we want|i need).*(موعد|جلسه|اخصاءي|اخصائي|مختص|appointment|session|specialist)|^(احجز|سجل|احفظ|اكتب|ابع[تث]|ارسل|احك|خبر|اليوم|مبارح|امبارح|اخ[ذد]|book|save|note|tell|send|write|record|today|yesterday)/;
  // ---------- the AI ----------
  let waiting = false;
  const childId = () => { try { return window.RafiqFamily?.selected?.() || ''; } catch { return ''; } };
  const post = (action, fields) => fetch('/parent/data/' + action, { method: 'POST', credentials: 'same-origin', body: new URLSearchParams({ __RequestVerificationToken: window.RafiqServerData.token, childId: childId(), ...fields }) });
  function offerAI(text) {
    const b = make('button', 'rh-chip rh-more', t(p('Not what I meant — ask the AI', 'مش هاد قصدي — اسألوا الذكاء الاصطناعي'))); b.type = 'button';
    b.onclick = () => { if (waiting) return; b.remove(); askAI(text); };
    log.append(b); log.scrollTop = log.scrollHeight;
  }
  // The built-in answers used when no AI model replies, loaded only when needed.
  const builtIn = () => window.RafiqParentAIDemo ? Promise.resolve() : new Promise((ok, no) => { const s = document.createElement('script'); s.src = '/parent/ai-demo-content.js'; s.onload = ok; s.onerror = no; document.head.append(s); });
  async function askAI(question) {
    const box = log, id = crypto.randomUUID(), replyId = crypto.randomUUID();
    const dots = make('div', 'rh-msg is-bot rh-dots'); dots.setAttribute('aria-label', t(p('Rafiq is writing', 'رفيق عم يكتب'))); dots.append(make('i'), make('i'), make('i'));
    waiting = true; box.append(dots); box.scrollTop = box.scrollHeight;
    try {
      const r = await post('ai-ask', { id, replyId, question });
      if (r.redirected || r.status === 401) return say('bot', t(p('Please log in again, then ask.', 'سجّلوا الدخول مرة ثانية، وبعدها اسألوا.')));
      if (r.status === 429) return say('bot', t(p('You used today’s questions. They come back tomorrow, and Plus includes up to 30 a day.', 'خلصت أسئلة اليوم. بترجع بكرا، وبخطة Plus إلكم لحد ٣٠ سؤال باليوم.')), L('Subscription', 'See my plan', 'شوفوا خطتي'));
      if (!r.ok) throw Error(String(r.status));
      const a = await r.json();
      if (!['record', 'safety', 'action'].includes(a.source)) { try { window.RafiqMembership?.consumeAI(); } catch {} }   // keeps the counter on the full page right
      if (a.answer) {
        say('bot', a.answer);
        if (a.emergency) log.lastElementChild.classList.add('is-urgent');
        if (a.source === 'action') { const last = log.lastElementChild; log.append(window.RafiqActs.show(a)); log.scrollTop = last.offsetTop - log.offsetTop - 8; }
        return;
      }
      await builtIn();
      const text = window.RafiqParentAIDemo.build(question).text[ar() ? 'ar' : 'en'];
      say('bot', text);
      post('ai-chat', { json: JSON.stringify({ id: replyId, sender: 'ai', text }) }).catch(() => {});
    } catch { say('bot', t(p('The question could not be sent. Check your connection and try again.', 'ما قدرنا نرسل السؤال. تأكدوا من الاتصال وجرّبوا كمان مرة.'))); }
    finally { dots.remove(); waiting = false; }
  }
  function answer(item) { say('me', t(item.q)); setTimeout(() => say('bot', t(item.a), item.link), 180); }

  function build() {
    const info = PAGES[page] || { name: p('This page', 'هالصفحة'), what: () => p('Part of your child’s journey on Rafiq.', 'جزء من رحلة طفلكم على رفيق.'), benefit: p('Use the menu at the top to move between stations.', 'استعملوا القائمة فوق عشان تتنقّلوا بين المحطات.'), qs: [] };
    const root = make('div', 'rh'); root.id = 'rafiqHelp'; root.dataset.noTranslate = '';
    const fab = make('button', 'rh-fab'); fab.type = 'button'; fab.setAttribute('aria-expanded', 'false'); fab.setAttribute('aria-controls', 'rafiqHelpPanel');
    fab.append(make('span', 'rh-fab-ic', '✦'), make('span', 'rh-fab-text', t(p('Ask Rafiq', 'اسألوا رفيق'))));
    panel = make('section', 'rh-panel'); panel.id = 'rafiqHelpPanel'; panel.hidden = true; panel.setAttribute('role', 'dialog'); panel.setAttribute('aria-label', t(p('Ask Rafiq', 'اسألوا رفيق')));
    const head = make('div', 'rh-head');
    const title = make('div'); title.append(make('strong', '', t(p('Ask Rafiq', 'اسألوا رفيق'))), make('small', '', t(info.name)));
    const close = make('button', 'rh-close', '×'); close.type = 'button'; close.setAttribute('aria-label', t(p('Close', 'سكّروا'))); close.onclick = () => toggle(false);
    head.append(make('span', 'rh-avatar', '✦'), title, close);
    log = make('div', 'rh-log'); log.setAttribute('aria-live', 'polite');
    say('bot', t(info.what()) + ' ' + t(info.benefit));
    const quick = make('div', 'rh-quick');
    const items = [DO, ...info.qs, ...GLOBAL.filter(g => !info.qs.some(q => t(q.q) === t(g.q)))].slice(0, Math.max(4, info.qs.length));
    for (const item of items.slice(0, 5)) { const b = make('button', 'rh-chip', t(item.q)); b.type = 'button'; b.onclick = () => answer(item); quick.append(b); }
    const guide = window.RafiqParentStepGuide?.guides?.[page];
    if (Array.isArray(guide) && guide.length) {
      const b = make('button', 'rh-chip is-steps', t(p('Show me the steps', 'ورجوني الخطوات'))); b.type = 'button';
      b.onclick = () => { say('me', t(p('Show me the steps', 'ورجوني الخطوات'))); const tr = v => (ar() ? (window.RafiqHomeArabic?.[v] || v) : v); const lines = guide.map((s, i) => (i + 1) + '. ' + tr(s.title || '') + (s.help ? ' — ' + tr(s.help) : '')); setTimeout(() => say('bot', lines.join('\n')), 180); };
      quick.prepend(b);
    }
    const form = make('form', 'rh-form');
    const input = make('input'); input.type = 'text'; input.maxLength = 500; input.placeholder = t(p('Ask, or tell me what to do…', 'اسألوا، أو احكولي شو أعمل…')); input.setAttribute('aria-label', input.placeholder);
    const send = make('button', 'rh-send', ar() ? '←' : '→'); send.type = 'submit'; send.setAttribute('aria-label', t(p('Send', 'إرسال')));
    form.append(input, send);
    form.onsubmit = e => {
      e.preventDefault(); const text = input.value.trim(); if (!text || waiting) return; input.value = ''; quick.hidden = true;   // room for the conversation
      say('me', text);
      // A short question about using the site has a ready answer; a worry or anything longer goes to the AI.
      const hit = text.split(/\s+/).length <= 8 && !TASK.test(norm(text).trim()) ? match(text, [DO, ...info.qs, ...GLOBAL.filter(g => g.link?.href !== 'Screening')]) : null;
      if (hit) setTimeout(() => { say('bot', t(hit.a), hit.link); offerAI(text); }, 220); else askAI(text);
    };
    const full = make('a', 'rh-full', t(p('Open the full conversation', 'افتحوا المحادثة كاملة'))); full.href = 'AiAssistant';
    const note = make('p', 'rh-note', t(p('Educational help, not a diagnosis. ', 'مساعدة تثقيفية، مش تشخيص. '))); note.append(full);
    panel.append(head, log, quick, form, note);
    fab.onclick = () => toggle(!open);
    root.append(panel, fab);
    document.body.append(root);
    document.addEventListener('keydown', e => { if (e.key === 'Escape' && open) { toggle(false); fab.focus(); } });
    function toggle(v) { open = v; panel.hidden = !v; fab.setAttribute('aria-expanded', String(v)); root.classList.toggle('is-open', v); if (v) setTimeout(() => input.focus(), 50); }
  }

  function start() { if (document.getElementById('rafiqHelp')) return; try { build(); } catch { /* help is optional */ } }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', () => setTimeout(start, 300)); else setTimeout(start, 300);
  new MutationObserver(() => { const el = document.getElementById('rafiqHelp'); if (!el) return; const wasOpen = el.classList.contains('is-open'); el.remove(); start(); if (wasOpen) document.querySelector('#rafiqHelp .rh-fab')?.click(); }).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
})();
