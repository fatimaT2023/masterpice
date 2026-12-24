/* "How to use Rafiq": every service as a tile; the chosen one shows its steps beside the list (under the tile on a phone). ?topic= opens one. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const K = window.RafiqServicesKit, S = window.RafiqSpecialists, { el, svg } = K, { say, link, button } = S;
  const root = document.getElementById('guideHub'), phone = matchMedia('(max-width:640px)');
  let child = null; try { child = window.RafiqSetup.readChildren().find(c => c.id === window.RafiqFamily.selected()) || null; } catch { /* The guide reads fine without a child. */ }
  const about = page => child ? page + '?child=' + encodeURIComponent(child.id) : page;
  const pictures = { play: 'blocks', growth: 'ruler', health: 'syringe', memories: 'star', ask: 'talk', specialist: 'steth' };
  // The first six come from rafiq-services.js, which the welcome page shares.
  const topics = () => [
    ...window.RafiqServices.services.map(s => ({ id: s.id, icon: pictures[s.id], title: K.dict(s.title), copy: K.dict(s.copy), steps: s.steps.map(K.dict), href: s.href, go: K.dict(s.button) })),
    { id: 'appointments', icon: 'calendar', title: say('Appointments and reports', 'المواعيد والتقارير'), copy: say('See where each appointment stands, pay for it, join online sessions and read the report afterwards.', 'شوفوا وين وصل كل موعد، وادفعوا، وادخلوا الجلسة الأونلاين، واقرؤوا التقرير بعدها.'), href: 'Bookings', go: say('Open appointments', 'افتحوا المواعيد'),
      steps: [say('Send a request and wait for the specialist to accept.', 'ابعتوا الطلب واستنوا قبول المختص.'), say('Pay with CliQ to confirm the time.', 'ادفعوا بكليك ليتأكد الموعد.'), say('Join from the same page, then read the report.', 'ادخلوا الجلسة من نفس الصفحة، وبعدها اقرؤوا التقرير.')] },
    { id: 'messages', icon: 'note', title: say('Messages with specialists', 'الرسائل مع المختصين'), copy: say('Keep in touch with a specialist between sessions.', 'ضلّوا على تواصل مع المختص بين الجلسات.'), href: 'Messages', go: say('Open messages', 'افتحوا الرسائل'),
      steps: [say('Ask the specialist to follow up with your child.', 'اطلبوا من المختص يتابع طفلكم.'), say('Choose what they are allowed to see.', 'اختاروا شو مسموح يشوف.'), say('Write to each other after they accept.', 'بعد القبول بتقدروا تكتبوا لبعض.')] },
    { id: 'family', icon: 'people', title: say('Sharing with the family', 'المشاركة مع العيلة'), copy: say('Invite the other parent to follow your child with their own account.', 'ادعوا الأب أو الأم ليتابعوا الطفل من حسابهم الخاص.'), href: about('ChildProfile'), go: say('Open the child’s page', 'افتحوا صفحة الطفل'),
      steps: [say('Open your child’s page and choose to invite someone.', 'افتحوا صفحة طفلكم واختاروا دعوة شخص.'), say('Write their email and send the invitation.', 'اكتبوا إيميله وابعتوا الدعوة.'), say('They sign in with their own account and see that child only.', 'بيدخل بحسابه الخاص وبيشوف هالطفل بس.')] },
    { id: 'plan', icon: 'heart', title: say('Free and Plus', 'المجاني وPlus'), copy: say('Free covers one child. Plus covers up to 5 children, with more activities and more questions for Rafiq.', 'المجاني لطفل واحد. وPlus لحد 5 أطفال، مع أنشطة أكتر وأسئلة أكتر لرفيق.'), href: 'Subscription', go: say('See my plan', 'شوفوا خطتي'),
      steps: [say('Compare the two plans.', 'قارنوا بين الخطتين.'), say('Pay for Plus with CliQ.', 'ادفعوا لـPlus بكليك.'), say('Session fees are always separate.', 'رسوم الجلسات دايماً لحالها.')] }
  ];
  const week = () => [say('Check your child’s page', 'راجعوا صفحة طفلكم'), say('Try one activity together', 'جرّبوا نشاط واحد سوا'), say('Save a note or a photo', 'احفظوا ملاحظة أو صورة'), say('Add a vaccine or a measurement', 'ضيفوا مطعوم أو قياس'), say('Look at the specialists, if you need one', 'شوفوا المختصين إذا احتجتوا')];
  const questions = () => [
    [say('Does Rafiq diagnose my child?', 'رفيق بيشخّص طفلي؟'), say('No. Rafiq gives ideas and helps you keep notes. Only a specialist can assess your child. In an emergency, go to the nearest hospital.', 'لا. رفيق بيعطيكم أفكار وبيساعدكم تحفظوا ملاحظاتكم. التقييم بيكون عند المختص بس. وبالحالات الطارئة روحوا لأقرب مستشفى.')],
    [say('Who can see my child’s information?', 'مين بيشوف معلومات طفلي؟'), say('The parents linked to the child. A specialist sees only what you choose to share, and you can stop sharing any time.', 'الأهل المرتبطين بالطفل. والمختص بيشوف بس اللي بتختاروا تشاركوه، وبتقدروا توقفوا المشاركة بأي وقت.')],
    [say('Is any real money charged?', 'في خصم مصاري حقيقي؟'), say('No. Payments go through CliQ on the JoPACC test system, so no real money moves.', 'لا. الدفع بيمشي عن طريق كليك على نظام جوباك التجريبي، فما بينخصم إشي حقيقي.')],
    [say('What happens to our records if we stop Plus?', 'شو بصير بسجلاتنا إذا وقفنا Plus؟'), say('Nothing is deleted. Everything stays saved in your account and you can still read it.', 'ما بينحذف إشي. كل شي بيضل محفوظ بحسابكم وبتقدروا تقرؤوه.')]
  ];
  let chosen = new URLSearchParams(location.search).get('topic') || 'play';

  function detail(t) {
    const box = el('section', 'cr-card gd-show'), h = el('h2', '', t.title), steps = el('ol', 'gd-steps'); box.setAttribute('aria-live', 'polite');
    steps.append(...t.steps.map(x => el('li', '', x))); box.append(h, el('p', '', t.copy), steps, link('screen-flow-primary', t.go, t.href)); return box;
  }
  function draw(focus) {
    document.title = say('How to use Rafiq | RAFIQ', 'كيف تستخدموا رفيق | رفيق');
    const all = topics(), now = all.find(t => t.id === chosen) || all[0];
    const head = el('header', 'ac-head'), words = el('div'); words.append(el('h1', '', say('How to use Rafiq', 'كيف تستخدموا رفيق')), el('p', '', say('Choose anything to see how it works.', 'اختاروا أي شي لتشوفوا كيف بيشتغل.')));
    const go = el('div', 'st-foot'); go.append(link('sp-link', say('See the welcome page', 'شوفوا صفحة الترحيب'), about('GettingStarted')), link('screen-flow-secondary', say('Take the quick tour', 'خذوا الجولة السريعة'), 'ParentDashboard?help=tour')); head.append(words, go);
    const top = el('div', 'gd-top'), list = el('div', 'cr-card gd-list'), show = detail(now);
    for (const t of all) {
      const b = button('gd-tile', '', () => { chosen = t.id; draw(t.id); }), i = el('span', 'ac-icon'); i.innerHTML = svg(t.icon, 22); b.dataset.topic = t.id; b.setAttribute('aria-pressed', String(t === now)); b.append(i, el('span', '', t.title)); list.append(b);
    }
    top.append(list);
    if (phone.matches) { const tiles = [...list.children], at = tiles.findIndex(b => b.dataset.topic === now.id); tiles[Math.min(at + 1 - at % 2, tiles.length - 1)].after(show); } else top.append(show); // under its row on a phone
    const first = el('section', 'cr-card'), days = el('ol', 'gd-week'); week().forEach((text, i) => { const li = el('li'); li.append(el('b', '', say('Day ', 'اليوم ') + (i + 1)), text); days.append(li); });
    first.append(el('h2', 'ac-title', say('An easy first week', 'أول أسبوع على مهلكم')), days);
    const ask = el('section', 'cr-card'), box = el('div', 'ac-questions'); ask.id = 'questions'; ask.append(el('h2', 'ac-title', say('Common questions', 'أسئلة بتتكرر')), box);
    questions().forEach(([q, a]) => { const d = el('details'); d.append(el('summary', '', q), el('p', '', a)); box.append(d); });
    root.replaceChildren(head, top, first, ask);
    if (focus) list.querySelector('[data-topic="' + focus + '"]')?.focus({ preventScroll: true });
  }
  root.dataset.noTranslate = ''; draw(); K.onLang(() => draw()); phone.addEventListener('change', () => draw());
  if (location.hash === '#questions') document.getElementById('questions').scrollIntoView();
});
