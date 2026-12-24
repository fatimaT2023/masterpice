/* A family invitation that was accepted opens the child's home page. Until then this page says what is missing. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const K = window.RafiqServicesKit, { el } = K, { say, link } = window.RafiqSpecialists, api = window.RafiqCaregiverPreview, root = document.getElementById('invitedChild'); let invite = null, mine = false, state = '';
  try { const id = new URLSearchParams(location.search).get('invite'); invite = api.read().find(r => r.id === id) || null; mine = !!(invite && api.recipient(invite)); state = invite ? api.status(invite) : ''; if (mine && state === 'accepted') { window.RafiqFamily.select(invite.childId); location.replace('ParentDashboard'); return; } } catch { invite = null; }
  root.dataset.noTranslate = '';
  function draw() {
    document.title = say('Family invitation | RAFIQ', 'دعوة العيلة | رفيق'); const box = el('section', 'cr-card bk-done ck-done'), icon = el('span', 'bk-mark'), acts = el('div', 'bk-actions'); icon.innerHTML = K.svg('people', 32);
    const waiting = mine && state === 'pending', ended = mine && !waiting; if (waiting) acts.append(link('screen-flow-primary', say('Open the invitation', 'افتحوا الدعوة'), '../Public/CaregiverInvitation?invite=' + encodeURIComponent(invite.id)));
    acts.append(link(waiting ? 'screen-flow-secondary' : 'screen-flow-primary', say('Go to the home page', 'روحوا للرئيسية'), 'ParentDashboard')); if (!mine) acts.append(link('screen-flow-secondary', say('Help Center', 'مركز المساعدة'), '../Public/HelpCenter'));
    box.append(icon, el('h1', '', waiting ? say('You have an invitation', 'وصلتكم دعوة') : ended ? say('This invitation has ended', 'هالدعوة خلصت') : say('We could not find this invitation', 'ما لقينا هالدعوة')), el('p', '', waiting ? say('Accept it first, then the child’s page opens.', 'اقبلوها أول، وبعدها بتنفتح صفحة الطفل.') : ended ? say('Ask the person who invited you to send a new one.', 'اطلبوا من اللي دعاكم يبعت دعوة جديدة.') : say('Open the link from the email again, and log in with the email that was invited.', 'افتحوا الرابط من الإيميل مرة ثانية، وسجّلوا دخول بنفس الإيميل اللي وصلته الدعوة.')), acts); root.replaceChildren(box);
  }
  draw(); K.onLang(draw);
});
