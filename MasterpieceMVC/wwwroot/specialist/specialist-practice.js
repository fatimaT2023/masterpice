/* The numbers beside the specialist's menu links. */
(() => {
  'use strict';
  const access = window.RafiqSpecialistAccess;
  const profile = access?.profile;
  if (!access?.approved || !profile?.id) return;
  const sid = profile.id;

  const read = (key, fallback = []) => { try { const v = JSON.parse(RafiqData.getItem(key) || 'null'); return v ?? fallback; } catch { return fallback; } };
  const write = (key, value) => RafiqData.setItem(key, JSON.stringify(value));
  const isRequest = b => ['requested', 'pending'].includes(b?.status);
  const mine = b => b?.specialistId === sid;

  /* Older demo bookings miss settlement fields that the finance panel expects. Fill gaps only. */
  function normalizePayments() {
    const all = read('rafiqBookings'); if (!Array.isArray(all)) return; let changed = false;
    for (const b of all) {
      if (!mine(b) || !b.sessionPayment || typeof b.sessionPayment !== 'object') continue;
      const p = b.sessionPayment, amount = Number(p.amount ?? b.price) || 0;
      const fill = { status: 'paid', amount, commissionRate: 10, commission: Math.round(amount * 10) / 100, specialistNet: Math.round(amount * 90) / 100, payoutStatus: b.status === 'completed' ? 'pending' : 'held' };
      for (const [k, v] of Object.entries(fill)) if (p[k] == null) { p[k] = v; changed = true; }
    }
    if (changed) write('rafiqBookings', all);
  }

  /* ---------- Counts ---------- */
  function viewer() { try { return window.RafiqDirectMessages?.identity('specialist'); } catch { return null; } }
  function counts() {
    const bookings = read('rafiqBookings').filter(mine);
    const v = viewer(), threads = v ? window.RafiqDirectMessages.list(v) : [];
    const care = read('rafiqCareConnections').filter(c => c.specialistId === sid);
    const reports = read('rafiqSpecialistReports').filter(r => r.specialistId === sid);
    return {
      requests: bookings.filter(isRequest).length,
      followUps: care.filter(c => c.status === 'pending' && threads.some(t => t.id === c.threadId)).length,
      unread: v ? threads.reduce((n, t) => n + window.RafiqDirectMessages.unread(t, v), 0) : 0,
      reportsDue: bookings.filter(b => b.status === 'completed' && !reports.some(r => r.bookingId === b.id && r.status !== 'draft')).length
    };
  }

  function badges() {
    const c = counts();
    const map = { 'SpecialistBookings': [c.requests, 'New booking requests'], 'FollowUp': [c.followUps, 'Follow-up requests'], 'Messages': [c.unread, 'Unread messages'], 'Clients': [c.reportsDue, 'Reports due'] };
    for (const [page, [n, label]] of Object.entries(map)) window.RafiqStaffNav?.count(page, n, label);
  }

  normalizePayments();

  document.addEventListener('DOMContentLoaded', badges);
  window.addEventListener('storage', e => { if (/^rafiq(Bookings|DirectConversations|CareConnections)$/.test(e.key || '')) badges(); });
})();
