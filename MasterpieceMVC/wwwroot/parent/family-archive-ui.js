/* Settings > Child profiles: archive a child's profile, and restore an archived one.
   Only the primary caregiver sees these. Archiving hides the profile and keeps every record. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  const family = window.RafiqFamily, panel = document.getElementById('childrenPanel'), list = document.getElementById('childrenList');
  if (!family || !panel || !list) return;
  const say = (en, ar) => document.documentElement.lang === 'ar' ? ar : en;
  const el = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text !== undefined) n.textContent = text; return n; };
  const button = (cls, text, click) => { const b = el('button', cls, text); b.type = 'button'; b.onclick = click; return b; };
  const name = child => { const b = el('bdi', '', child.name); b.dataset.userContent = ''; return b; };
  const mine = () => family.array('rafiqChildren').filter(c => family.canManage(c));

  const dialog = el('dialog', 'parent-logout-dialog child-archive-dialog');
  dialog.dataset.noTranslate = '';
  document.body.append(dialog);
  dialog.addEventListener('click', event => { if (event.target === dialog) dialog.close(); });

  function ask(child) {
    // Settings opens for a family with at least one active child, so the last one stays.
    const last = window.RafiqSetup.readChildren().length < 2;
    const title = el('h2'), text = el('p'), actions = el('div', 'parent-logout-actions');
    title.id = 'archiveTitle'; dialog.setAttribute('aria-labelledby', 'archiveTitle');
    if (last) {
      title.append(name(child), say(' is your only active profile', ' هو الملف الوحيد عندكم'));
      text.textContent = say('Add another child first, then you can archive this one.', 'أضيفوا طفل ثاني بالأول، وبعدها بتقدروا تأرشفوا هالملف.');
      actions.append(button('parent-logout-cancel', say('OK', 'تمام'), () => dialog.close()));
      actions.style.gridTemplateColumns = '1fr';
    } else {
      title.append(say('Archive ', 'أرشفة ملف '), name(child), say('’s profile?', '؟'));
      text.textContent = say('It will be hidden from your pages. Records, photos and appointments are kept, and you can restore it from here any time.', 'رح يختفي من صفحاتكم. السجلات والصور والمواعيد بتضل محفوظة، وبتقدروا ترجّعوه من هون بأي وقت.');
      actions.append(button('parent-logout-cancel', say('Keep it', 'خلّوه'), () => dialog.close()), button('parent-logout-confirm', say('Archive', 'أرشفة'), () => archive(child)));
    }
    dialog.replaceChildren(title, text, actions);
    dialog.showModal();
  }
  function archive(child) {
    try { family.archive(child.id); } catch (error) { dialog.querySelector('p').textContent = error.message; return; }
    const next = window.RafiqSetup.readChildren()[0];
    if (next && family.selected() === child.id) family.select(next.id);
    RafiqData.saved().then(() => location.reload());
  }

  const section = el('section', 'child-archive');
  section.dataset.noTranslate = '';
  panel.append(section);
  function drawArchived(message = '') {
    const archived = mine().filter(c => c.archivedAt);
    section.hidden = !archived.length && !message;
    section.replaceChildren(el('h3', '', say('Archived profiles', 'الملفات المؤرشفة')));
    for (const child of archived) {
      const row = el('div', 'child-archive-row');
      row.append(name(child), button('screen-flow-secondary', say('Restore', 'رجّعوه'), () => {
        if (!window.RafiqMembership.canAdd([], family.familyId(child))) { drawArchived(say('Your plan’s limit of active children is full. Upgrade the plan to restore this profile.', 'وصلتوا لعدد الأطفال المسموح باشتراككم. رقّوا الاشتراك لترجّعوا هالملف.')); return; }
        try { family.archive(child.id, true); RafiqData.saved().then(() => location.reload()); } catch (error) { drawArchived(error.message); }
      }));
      section.append(row);
    }
    const status = el('p', '', message); status.setAttribute('role', 'status'); section.append(status);
  }

  // settings.js redraws the list when another child is chosen, so the links are put back each time.
  function addLinks() {
    const children = window.RafiqSetup.readChildren();
    [...list.children].forEach((row, i) => {
      const child = children[i];
      if (!child || !family.canManage(child) || row.querySelector('.child-archive-link')) return;
      const link = button('child-archive-link', say('Archive', 'أرشفة'), () => ask(child));
      link.dataset.noTranslate = '';
      link.setAttribute('aria-label', say('Archive ' + child.name, 'أرشفة ملف ' + child.name));
      row.append(link);
    });
  }
  const draw = () => { addLinks(); drawArchived(); };
  draw();
  new MutationObserver(addLinks).observe(list, { childList: true });
  new MutationObserver(() => { list.querySelectorAll('.child-archive-link').forEach(n => n.remove()); draw(); }).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
});
