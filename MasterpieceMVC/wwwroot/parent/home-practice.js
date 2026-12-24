/* What the family tried at home from a specialist's report. The report page and "Practice at home" share it.
   Saved per report (rafiqReportFollowup_<child>_<booking>); the specialist sees it at the follow-up and the report itself never changes.
   A written note is also kept in the growth journal, as one entry per report. */
(() => {
  'use strict';
  const S = window.RafiqSpecialists, { el } = window.RafiqServicesKit, { say, button, stored } = S;
  const key = (child, report) => 'rafiqReportFollowup_' + child.id + '_' + report.bookingId, texts = v => (Array.isArray(v) ? v : []).filter(x => typeof x === 'string' && x.trim());
  const sent = r => String(r.submittedAt || r.createdAt || r.reportDate || '');
  const reports = child => (stored('rafiqSpecialistReports') || []).filter(r => r?.childId === child.id && r.bookingId && r.status === 'submitted').sort((a, b) => sent(b).localeCompare(sent(a)));
  const state = (child, report) => { const v = stored(key(child, report)); return v?.childId === child.id && v.bookingId === report.bookingId ? v : {}; };
  function ideas(child, report) { const old = state(child, report).responses; return texts(report.recommendations).map((text, index) => ({ text, index, status: (Array.isArray(old) ? old : []).find(r => r.index === index)?.status || 'planned' })); }
  async function save(child, report, patch) {
    const old = state(child, report), now = new Date().toISOString(), next = { childId: child.id, bookingId: report.bookingId, reportId: report.id || null, note: old.note || '', reminderDate: old.reminderDate || '', responses: ideas(child, report).map(x => ({ index: x.index, recommendation: x.text, status: x.status })), ...patch, updatedAt: now };
    document.getElementById('rafiqSaveError')?.remove(); RafiqData.setItem(key(child, report), JSON.stringify(next));
    if ('note' in patch && next.note !== (old.note || '')) {
      const k = 'rafiqAgeObservations_' + child.id, notes = stored(k) || [], id = 'followup_' + child.id + '_' + report.bookingId, at = notes.findIndex(n => n?.id === id), age = window.RafiqSetup.childContext(child);
      if (next.note || at >= 0) { const entry = { id, type: 'follow-up', childId: child.id, reportBookingId: report.bookingId, text: say('At home, after the visit with ', 'بالبيت، بعد زيارة ') + S.nameOf(S.of(report)) + (next.note ? '\n' + next.note : ''), createdAt: notes[at]?.createdAt || now, updatedAt: now, chronologicalAgeMonths: age.chronological?.totalMonths ?? null, ageDays: age.chronological?.days ?? null, ageBandId: age.band?.id || null, ageBasis: age.basis }; Object.assign(entry, window.RafiqFamily.stamp(entry, notes[at] || null)); if (at >= 0) notes[at] = entry; else notes.push(entry); RafiqData.setItem(k, JSON.stringify(notes)); }
    }
    if (await RafiqData.saved() === false) { document.getElementById('rafiqSaveError')?.remove(); throw Error(say('This was not saved. Check your connection and try again.', 'ما انحفظ. تأكدوا من الإنترنت وجرّبوا مرة ثانية.')); }
  }
  // The recommendations, each with one quick answer that is saved as soon as it is pressed.
  function list(child, report, status) {
    const box = el('ol', 'hp-list'), options = [['planned', say('Not yet', 'لسا')], ['tried', say('We tried it', 'جرّبناها')], ['question', say('We have a question', 'عنا سؤال')]];
    for (const idea of ideas(child, report)) {
      const li = el('li'), text = el('p', 'hp-text', idea.text), row = el('div', 'hp-chips'); text.dir = 'auto'; text.dataset.userContent = ''; row.setAttribute('role', 'group'); row.setAttribute('aria-label', idea.text);
      const paint = value => { li.dataset.status = value; [...row.children].forEach((b, i) => b.setAttribute('aria-pressed', String(options[i][0] === value))); };
      for (const [value, label] of options) row.append(button('hp-chip', label, async () => {
        const old = idea.status; if (value === old) return; idea.status = value; paint(value); status.textContent = '';
        try { await save(child, report, { responses: ideas(child, report).map(x => ({ index: x.index, recommendation: x.text, status: x.index === idea.index ? value : x.status })) }); status.textContent = value === 'question' ? say('Saved. Write your question below so you remember it.', 'انحفظ. اكتبوا سؤالكم تحت عشان ما تنسوه.') : say('Saved.', 'انحفظ.'); } catch (error) { idea.status = old; paint(old); status.textContent = error.message; }
      })); paint(idea.status); li.append(text, row); box.append(li);
    }
    return box;
  }
  function note(child, report, status) {
    const form = el('form', 'hp-note'), label = el('label', '', say('How did it go? What do you want to ask next time?', 'كيف مشيت؟ وشو بدكم تسألوا المرة الجاية؟')), area = el('textarea'), go = el('button', 'screen-flow-primary', say('Save the note', 'احفظوا الملاحظة')); area.id = 'hpNote_' + report.bookingId; label.htmlFor = area.id; area.rows = 3; area.maxLength = 2000; area.dir = 'auto'; area.value = state(child, report).note || ''; go.type = 'submit';
    form.onsubmit = async e => { e.preventDefault(); go.disabled = true; try { await save(child, report, { note: area.value.trim() }); status.textContent = say('Saved. The specialist sees it at the follow-up, and it is in the growth journal.', 'انحفظت. المختص بيشوفها بالمتابعة، وهي كمان بسجل النمو.'); } catch (error) { status.textContent = error.message; } go.disabled = false; };
    form.append(label, area, go); return form;
  }
  const line = () => { const p = el('p', 'ap-line'); p.setAttribute('role', 'status'); return p; };
  const dateText = report => { const d = new Date(String((stored('rafiqBookings') || []).find(b => b?.id === report.bookingId)?.date || sent(report)).slice(0, 10) + 'T12:00:00'); return Number.isNaN(d.getTime()) ? '' : d.toLocaleDateString(S.locale(), { day: 'numeric', month: 'long', year: 'numeric' }); };
  window.RafiqHomePractice = { reports, state, ideas, save, list, note, line, texts, dateText };
})();
