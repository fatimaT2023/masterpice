/* Help-center requests, saved in the database through SupportController (/support/tickets).
   The server sets the owner, the requester's role, every author and every time from the signed-in account.
   Visitors who are not signed in cannot send a request here; the page offers sign-in or WhatsApp instead. */
(() => {
  'use strict';
  const server = window.RafiqServerData || { token: '', me: null };
  const states = ['new', 'in_progress', 'resolved'];
  const signInMessage = 'Please log in to send a support request, or contact us on WhatsApp.';
  function text(value, max) {
    if (typeof value !== 'string' || !value.trim() || value.trim().length > max) throw Error('Please complete all fields within their limits.');
    return value.trim();
  }
  async function fail(response) {
    if (response.status === 401) return Error(signInMessage);
    if (response.status === 403) return Error('You do not have access to this request.');
    const message = await response.text().catch(() => '');
    return Error(message && message.length < 300 ? message : 'Unable to save or load support requests. Please try again.');
  }
  async function get(admin) {
    const response = await fetch('/support/tickets' + (admin ? '?admin=true' : ''), { credentials: 'same-origin' });
    if (response.redirected || !response.ok) throw await fail(response.redirected ? { status: 401 } : response);
    return response.json();
  }
  async function post(action, fields) {
    const body = new URLSearchParams({ __RequestVerificationToken: server.token || '', ...fields });
    const response = await fetch('/support/tickets/' + action, {
      method: 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, body
    });
    if (response.redirected || !response.ok) throw await fail(response.redirected ? { status: 401 } : response);
    return response.json();
  }
  window.RafiqSupport = {
    remote: true,
    signedIn: Boolean(server.me),
    async list(admin = false) {
      if (!server.me) return [];
      return get(admin);
    },
    async create(input) {
      if (!server.me) throw Error(signInMessage);
      const payload = { name: text(input.name, 100), email: text(input.email, 254), subject: text(input.subject, 150), message: text(input.message, 4000), category: String(input.category || '') };
      if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(payload.email)) throw Error('Please enter a valid email address.');
      if (!['account', 'booking', 'profile', 'technical', 'other'].includes(payload.category)) throw Error('Choose a category.');
      return post('create', payload);
    },
    async reply(id, body, admin = false) {
      return post('reply', { id: String(id), body: text(body, 4000), admin: String(Boolean(admin)) });
    },
    async status(id, status) {
      if (!states.includes(status)) throw Error('Invalid request status.');
      return post('status', { id: String(id), status });
    }
  };
})();
