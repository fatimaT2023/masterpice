/* Support space: the next step for this child, their First-then board, and the way to each tool. */
(() => {
  'use strict';
  const X = window.RafiqSpace, S = window.RafiqSpecialists, { el } = window.RafiqServicesKit, { say, link } = S, J = window.RafiqSupportJourney;
  const NEXT = {
    about: ['Introduce {n}', 'عرّفوا على {n}', 'Write what {n} loves and what helps, so others know too.', 'اكتبوا شو بيفرّح {n} وشو بيساعد، عشان غيركم يعرف كمان.', 'Open the card', 'افتحوا البطاقة'],
    start: ['Choose a small first step', 'اختاروا أول خطوة صغيرة', 'A calm list for the first week. One thing at a time.', 'قائمة هادية لأول أسبوع. شغلة وحدة كل مرة.', 'See the steps', 'شوفوا الخطوات'],
    find: ['Meet a first specialist', 'اختاروا أول مختص', 'See who can help, their times and the price.', 'شوفوا مين بيقدر يساعد، ومواعيده وسعره.', 'Find a specialist', 'لاقوا مختص'],
    visit: ['Get ready for the visit', 'جهّزوا للزيارة', 'Write your questions in one place.', 'اكتبوا أسئلتكم بمكان واحد.', 'Prepare the visit', 'جهّزوا الزيارة'],
    report: ['A new report is here', 'وصل تقرير جديد', 'Read what the specialist wrote after the session.', 'اقرأوا شو كتب المختص بعد الجلسة.', 'Read the report', 'اقرأوا التقرير'],
    practice: ['Try something at home', 'جرّبوا إشي بالبيت', 'Try one idea from your specialist and note how it went.', 'جرّبوا فكرة من مختصكم وسجّلوا كيف مشيت.', 'See the ideas', 'شوفوا الأفكار'],
    review: ['You have a saved question', 'في سؤال محفوظ عندكم', 'Add it to your next visit so you do not forget it.', 'ضيفوه لزيارتكم الجاية عشان ما تنسوه.', 'Prepare the visit', 'جهّزوا الزيارة']
  };
  const TOOLS = [
    ['child', 'AboutMe', 'My child’s card', 'بطاقة طفلي', 'What helps, to share with others', 'شو بيساعد، لتشاركوه مع غيركم'],
    ['check', 'StartGuide', 'First steps', 'أول الخطوات', 'Small steps and who can help', 'خطوات صغيرة ومين بيساعد'],
    ['blocks', 'SupportTools', 'Everyday tools', 'أدوات اليوم', 'First-then board and small notes', 'لوحة «أول، بعدين» وملاحظات'],
    ['steth', 'SupportVisit', 'Before and after a visit', 'قبل الزيارة وبعدها', 'Your questions and what you agreed', 'أسئلتكم وعلى شو اتفقتوا'],
    ['home', 'SupportPractice', 'Practise at home', 'نطبّق بالبيت', 'Ideas from your specialist', 'أفكار من مختصكم'],
    ['note', 'Bookings', 'Appointments and reports', 'المواعيد والتقارير', 'Your sessions and reports', 'جلساتكم وتقاريركم']
  ];
  const fill = text => text.replaceAll('{n}', X.nm());
  function next(child) {
    const model = J.build(child), step = J.next(child), t = NEXT[model.stage], box = el('section', 'cr-card wl-first'), foot = el('div', 'st-foot'), go = link('screen-flow-primary', say(t[4], t[5]), step.destination);
    if (model.stage === 'report') go.onclick = () => sessionStorage.setItem('rafiqSelectedReportBooking', model.unseen.bookingId);
    foot.append(go); box.append(el('small', 'wl-tag', say('Your next step', 'خطوتكم الجاية')), el('h2', '', fill(say(t[0], t[1]))), el('p', '', fill(say(t[2], t[3]))), foot); return box;
  }
  function board(child) {
    const last = J.state(child).boards.at(-1), box = el('section', 'cr-card sx-boardcard'), foot = el('div', 'st-foot'); foot.append(link(last ? 'sp-link' : 'screen-flow-secondary', last ? say('Change it or see the others', 'غيّروها أو شوفوا الباقي') : say('Make your own', 'اعملوا لوحتكم'), X.at('SupportTools?tool=boards')));
    box.append(el('h2', '', last ? say('Your First-then board', 'لوحتكم: أول، بعدين') : say('First, then', 'أول، بعدين')));
    box.append(window.RafiqBoard(last || { firstIcon: 'meal', first: say('Lunch', 'الغدا'), thenIcon: 'play', then: say('Play', 'اللعب') })); if (!last) box.append(el('p', '', say('An example. Two pictures make the day easier to follow.', 'هاد مثال. صورتين بيسهّلوا اليوم.'))); box.append(foot); return box;
  }
  X.start('spaceHub', ['Support space', 'مساحة الدعم'], child => {
    const top = el('div', 'wl-top'), more = el('section', 'cr-card'), tiles = el('div', 'wl-tiles'); top.append(next(child), board(child));
    for (const [icon, page, en, ar, enText, arText] of TOOLS) { const a = link('gd-tile sx-tile', '', X.at(page)), words = el('span'); words.append(el('strong', '', say(en, ar)), el('small', '', say(enText, arText))); a.append(X.icon(icon), words); tiles.append(a); } more.append(tiles);
    return [X.head(say(X.nm() + '’s support space', 'مساحة دعم ' + X.nm()), say('Use what you need today. The rest can wait.', 'استعملوا اللي بتحتاجوه اليوم، والباقي بيستنى.'), link('sp-link', say('Change the support choices', 'غيّروا اختيارات الدعم'), 'SupportDiscovery?child=' + encodeURIComponent(child.id) + '&return=home')), top, more, el('p', 'sx-foot', say('Rafiq is learning support. It does not diagnose or replace your specialists.', 'رفيق دعم تعليمي، ما بشخّص وما بحلّ محل مختصّيكم.'))];
  });
})();
