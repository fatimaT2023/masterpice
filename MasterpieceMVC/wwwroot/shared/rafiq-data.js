/* RafiqData — the page scripts' data store.
   Business data (children, families, invitations, plans, profiles ...) comes from the database: the server
   writes it into the page (Views/Shared/_SessionBridge.cshtml → window.RafiqServerData). Every change is sent
   back as a normal form POST to an MVC action (/parent|specialist|admin/data/...), with the anti-forgery token.
   Only interface preferences (language, collapsed sidebar, drafts, "seen" flags) stay in the browser.
   It has the same methods as window.localStorage, so the page scripts did not need to be rewritten. */
(function () {
  'use strict';
  var cfg = window.RafiqServerData || { keys: [], prefixes: [], values: {}, token: '', me: null };
  var browser = null;
  try { browser = window.localStorage; } catch (e) { browser = null; }
  var values = Object.assign({}, cfg.values);

  function isServerKey(key) {
    key = String(key);
    if (cfg.keys.indexOf(key) >= 0) return true;
    for (var i = 0; i < cfg.prefixes.length; i++) if (key.indexOf(cfg.prefixes[i]) === 0) return true;
    return false;
  }

  function parse(text, fallback) {
    if (text === null || text === undefined) return fallback;
    try { var v = JSON.parse(text); return v === null ? fallback : v; } catch (e) { return fallback; }
  }

  // ---- sending changes to the server ----
  function notifyError(message) {
    try {
      console.error('RAFIQ: ' + message);
      var box = document.getElementById('rafiqSaveError');
      if (!box) {
        box = document.createElement('div');
        box.id = 'rafiqSaveError';
        box.setAttribute('role', 'alert');
        box.style.cssText = 'position:fixed;inset:auto 16px 16px 16px;z-index:2147483600;max-width:520px;margin:auto;padding:12px 16px;border-radius:12px;background:#7a1f2b;color:#fff;font:600 14px/1.5 Tahoma,Arial,sans-serif;box-shadow:0 8px 24px rgba(0,0,0,.2)';
        (document.body || document.documentElement).appendChild(box);
      }
      box.textContent = message + ' — ' + (document.documentElement.lang === 'ar' ? 'لم يُحفظ التغيير. حدّثوا الصفحة.' : 'The change was not saved. Reload the page.');
      clearTimeout(box._t);
      box._t = setTimeout(function () { box.remove(); }, 8000);
    } catch (e) { /* nothing else to do */ }
  }

  // Saves go out one after another, in the order the page made them (a new conversation must exist on the
  // server before its first message; a follow-up request before its introduction).
  var queue = Promise.resolve(), writes = 0, version = '';
  function post(action, fields) {
    writes++;
    var next = queue.then(function () { return send(action, fields); });
    queue = next.catch(function () { return false; });
    return next;
  }

  function send(action, fields) {
    var body = new URLSearchParams();
    body.append('__RequestVerificationToken', cfg.token);
    Object.keys(fields).forEach(function (k) { if (fields[k] !== null && fields[k] !== undefined) body.append(k, fields[k]); });
    var text = body.toString();
    // keepalive lets the save finish when the page moves on right after saving (bodies under 60 KB).
    return fetch('/' + (cfg.role || 'parent') + '/data/' + action, {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
      body: text,
      keepalive: text.length < 60000
    }).then(function (response) {
      // A redirect means the sign-in ended (login page): the save did not happen.
      if (response.ok && !response.redirected) return true;
      if (response.redirected) { notifyError('Please sign in again'); return false; }
      return response.text().then(function (message) {
        notifyError(response.status === 401 || response.status === 403 ? 'Not allowed' : (message || 'Save failed'));
        return false;
      });
    }).catch(function () { notifyError('Connection problem'); return false; });
  }

  // Send each record of a list that is new or changed.
  function changedRecords(oldText, newText, idField) {
    var before = parse(oldText, []), after = parse(newText, []);
    if (!Array.isArray(after)) return [];
    var old = {};
    if (Array.isArray(before)) before.forEach(function (r) { if (r && r[idField] !== undefined) old[r[idField]] = JSON.stringify(r); });
    return after.filter(function (r) { return r && r[idField] !== undefined && old[r[idField]] !== JSON.stringify(r); });
  }

  var childLists = {
    rafiqHealthNotes_: 'note',
    rafiqGrowth_: 'growth',
    rafiqVaccinations_: 'vaccine',
    rafiqAgeObservations_: 'observation'
  };
  var childExtras = {
    rafiqActivityProfile_: 'activityProfile',
    rafiqPlayPreferences_: 'playPreferences',
    rafiqDailyAssignments_: 'dailyAssignments'
  };

  // Conversations: a new thread, each new message, and "read up to here" markers.
  function syncThreads(oldText, newText) {
    var before = parse(oldText, []), after = parse(newText, []);
    if (!Array.isArray(after)) return;
    var old = {};
    if (Array.isArray(before)) before.forEach(function (t) { if (t && t.id) old[t.id] = t; });
    after.forEach(function (thread) {
      if (!thread || !thread.id) return;
      var previous = old[thread.id];
      if (!previous && cfg.role === 'parent')
        post('thread', { json: JSON.stringify({ id: thread.id, childId: thread.childId, specialistId: thread.specialistId }) });
      var known = {};
      ((previous && previous.messages) || []).forEach(function (m) { if (m && m.id) known[m.id] = true; });
      var sent = false;
      (thread.messages || []).forEach(function (m) {
        if (!m || !m.id || known[m.id]) return;
        sent = true;
        post('message', { threadId: thread.id, json: JSON.stringify({ id: m.id, text: m.text, introRequestId: m.introRequestId || null }) });
      });
      if (!sent && previous && JSON.stringify(previous.readCounts || {}) !== JSON.stringify(thread.readCounts || {}))
        post('thread-read', { threadId: thread.id });
    });
  }

  function syncCare(oldText, newText) {
    changedRecords(oldText, newText, 'threadId').forEach(function (r) { post('care', { json: JSON.stringify(r) }); });
  }

  var listActions = {
    rafiqChildren: 'child',
    rafiqCaregiverInvitationsPreview: 'invitation',
    rafiqFamilies: 'family',
    rafiqFamilyBillingTransfers: 'billing-transfer',
    rafiqBookings: 'booking'
  };

  function sync(key, oldText, newText) {
    if (cfg.role === 'specialist') return syncSpecialist(key, oldText, newText);
    if (cfg.role === 'admin') return syncAdmin(key, oldText, newText);
    if (key === 'rafiqDirectConversations') return syncThreads(oldText, newText);
    if (key === 'rafiqCareConnections') return syncCare(oldText, newText);
    if (key === 'rafiqNotifications') {
      changedRecords(oldText, newText, 'id').forEach(function (r) { post('notification', { json: JSON.stringify(r) }); });
      return;
    }
    if (key.indexOf('rafiqNotificationPreferences_') === 0) {
      if (cfg.me && key === 'rafiqNotificationPreferences_' + cfg.me) post('notification-preferences', { json: newText });
      return;
    }
    // rafiqChat_*: the assistant page saves its messages itself (parent/chat-hub.js); rafiqAIUsage is counted
    // by the server; rafiqCareReviews are written by specialists only.
    if (listActions[key]) {
      changedRecords(oldText, newText, 'id').forEach(function (record) {
        post(listActions[key], { json: JSON.stringify(record) });
      });
      return;
    }
    if (key === 'rafiqFamilyMemberships') {
      var before = parse(oldText, {}), after = parse(newText, {});
      Object.keys(after).forEach(function (familyId) {
        if (JSON.stringify(before[familyId]) !== JSON.stringify(after[familyId]))
          post('membership', { json: JSON.stringify(Object.assign({}, after[familyId], { familyId: familyId })) });
      });
      return;
    }
    if (key === 'rafiqUsers') {
      var mine = changedRecords(oldText, newText, 'id').filter(function (u) { return cfg.me && u.id === cfg.me; });
      mine.forEach(function (u) { post('account', { json: JSON.stringify(u) }); });
      return;
    }
    if (key.indexOf('rafiqParentProfile_') === 0) {
      if (cfg.me && key === 'rafiqParentProfile_' + cfg.me) post('parent-profile', { json: newText });
      return;
    }
    if (key.indexOf('rafiqConcernJourney_') === 0) {
      post('concern', { childId: key.slice('rafiqConcernJourney_'.length), json: newText });
      return;
    }
    if (key.indexOf('rafiqScreeningJourney_') === 0) {
      post('child-extra', { childId: key.slice('rafiqScreeningJourney_'.length), key: 'screeningJourney', value: newText });
      return;
    }
    if (key.indexOf('rafiqConcernArea_') === 0) {
      post('child-extra', { childId: key.slice('rafiqConcernArea_'.length), key: 'concernArea', value: newText });
      return;
    }
    // Health notes, growth, vaccinations and observations: one list per child, each changed record is sent.
    for (var prefix in childLists) {
      if (key.indexOf(prefix) === 0) {
        var childId = key.slice(prefix.length);
        changedRecords(oldText, newText, 'id').forEach(function (record) {
          post('child-record', { kind: childLists[prefix], childId: childId, json: JSON.stringify(record) });
        });
        return;
      }
    }
    for (var extraPrefix in childExtras) {
      if (key.indexOf(extraPrefix) === 0) {
        post('child-extra', { childId: key.slice(extraPrefix.length), key: childExtras[extraPrefix], value: newText });
        return;
      }
    }
    if (key.indexOf('rafiqMilestoneChecks_') === 0) {
      post('milestones', { childId: key.slice('rafiqMilestoneChecks_'.length), json: newText || '{}' });
      return;
    }
    if (key.indexOf('rafiqReportFollowup_') === 0) {
      if (newText) post('report-followup', { json: newText });
      return;
    }
    // The album sends its photos itself (parent/album.js); specialist reports are read-only here.
    // rafiqSubscriptions and rafiqParentMemberships are worked out by the server from the plan record.
  }

  // Shared by the page scripts that need to call the server directly (the album uploads files).
  window.RafiqServerPost = post;

  // Specialist pages: their own profile (the directory copy is the same record, so it is not sent twice),
  // decisions on their appointments, session notes and working hours.
  function syncSpecialist(key, oldText, newText) {
    if (key === 'rafiqSpecialistProfile' && newText) post('profile', { json: newText });
    else if (key === 'rafiqBookings') changedRecords(oldText, newText, 'id').forEach(function (r) { post('booking', { json: JSON.stringify(r) }); });
    else if (key === 'rafiqSpecialistReports') changedRecords(oldText, newText, 'id').forEach(function (r) { if (r.status === 'submitted') post('report', { json: JSON.stringify(r) }); });
    else if (key === 'rafiqConsultations') changedRecords(oldText, newText, 'id').forEach(function (r) { post('consultation', { json: JSON.stringify(r) }); });
    else if (key.indexOf('rafiqAvailability_') === 0 && newText) post('availability', { json: newText });
    else if (key === 'rafiqDirectConversations') syncThreads(oldText, newText);
    else if (key === 'rafiqCareConnections') syncCare(oldText, newText);
    else if (key === 'rafiqCareReviews') changedRecords(oldText, newText, 'id').forEach(function (r) { post('care-review', { json: JSON.stringify(r) }); });
  }

  var contentKeys = ['rafiqContentAgeGroups', 'rafiqContentMilestones', 'rafiqContentScreening', 'rafiqContentChallenges', 'rafiqEducationalContent'];

  // Admin pages: approval decisions, account activation, settings and the audit log.
  // Also the AI knowledge base / safety rules and content lists (whole lists) and a child's primary caregiver.
  // Everything else the admin pages read is display-only; the server ignores it.
  function syncAdmin(key, oldText, newText) {
    if (key === 'rafiqSpecialists') {
      changedRecords(oldText, newText, 'id').forEach(function (r) { post('specialist-status', { json: JSON.stringify(r) }); });
    } else if (key === 'rafiqAccountRestrictions') {
      changedRecords(oldText, newText, 'accountId').forEach(function (r) { post('account-status', { json: JSON.stringify(r) }); });
    } else if (key === 'rafiqAccountActionAudit') {
      changedRecords(oldText, newText, 'id').forEach(function (r) { post('audit', { json: JSON.stringify(r) }); });
    } else if (key === 'rafiqCommissionRate') {
      post('setting', { key: 'commissionRate', value: newText });
    } else if (key === 'rafiqAdminSettings') {
      post('setting', { key: 'adminSettings', value: newText });
    } else if (key === 'rafiqFamilies') {
      changedRecords(oldText, newText, 'id').forEach(function (r) { post('family', { json: JSON.stringify(r) }); });
    } else if (key === 'rafiqBookings') {
      changedRecords(oldText, newText, 'id').forEach(function (r) { post('booking', { json: JSON.stringify(r) }); });
    } else if (key === 'rafiqFamilyBillingTransfers') {
      changedRecords(oldText, newText, 'id').forEach(function (r) { post('billing-transfer', { json: JSON.stringify(r) }); });
    } else if (key === 'rafiqChildren') {
      // Only the primary caregiver and the responsibility hold are the admin's to change.
      var pick = function (r) { return { id: r.id, primaryManagerId: r.primaryManagerId || null, responsibilityHold: !!r.responsibilityHold }; };
      var was = {};
      (parse(oldText, []) || []).forEach(function (r) { if (r && r.id) was[r.id] = JSON.stringify(pick(r)); });
      (parse(newText, []) || []).forEach(function (r) {
        if (r && r.id && was[r.id] !== undefined && was[r.id] !== JSON.stringify(pick(r))) post('child-primary', { json: JSON.stringify(pick(r)) });
      });
    } else if (key === 'rafiqAIKnowledgeBase') {
      post('ai-knowledge', { json: newText || '[]' });
    } else if (key === 'rafiqAISafetyRules') {
      post('ai-safety', { json: newText || '[]' });
    } else if (contentKeys.indexOf(key) >= 0) {
      post('content', { key: key, json: newText || '' });
    }
  }

  // ---- the localStorage-shaped interface ----
  function getItem(key) {
    key = String(key);
    if (isServerKey(key)) return Object.prototype.hasOwnProperty.call(values, key) ? values[key] : null;
    return browser ? browser.getItem(key) : null;
  }
  // The server writes JSON with its own escaping (e.g. \u0627 for Arabic letters); a page that reads a value and
  // writes the same data back must not cause a save, so equal content counts as unchanged.
  function sameJson(a, b) {
    if (a === null || b === null) return false;
    try { return JSON.stringify(JSON.parse(a)) === JSON.stringify(JSON.parse(b)); } catch (e) { return false; }
  }
  function setItem(key, value) {
    key = String(key); value = String(value);
    if (isServerKey(key)) {
      var old = getItem(key);
      values[key] = value;
      if (old !== value && !sameJson(old, value)) sync(key, old, value);
      return;
    }
    if (browser) browser.setItem(key, value);
  }
  function removeItem(key) {
    key = String(key);
    if (isServerKey(key)) {
      var old = getItem(key);
      values[key] = null;
      if (old !== null) sync(key, old, null);
      return;
    }
    if (browser) browser.removeItem(key);
  }
  function keys() {
    var list = [];
    if (browser) for (var i = 0; i < browser.length; i++) { var k = browser.key(i); if (!isServerKey(k)) list.push(k); }
    Object.keys(values).forEach(function (k) { if (values[k] !== null) list.push(k); });
    return list;
  }

  // The signed-in account, as the older page scripts name it (they used to read these from sessionStorage).
  function identity(key) {
    var role = cfg.role || null, me = cfg.me || null;
    switch (key) {
      case 'rafiqRole': return role;
      case 'rafiqParentUserId': return role === 'parent' ? me : null;
      case 'rafiqSpecialistRegistrationUserId': return role === 'specialist' ? me : null;
      case 'rafiqAdminEmail': return role === 'admin' ? (cfg.email || null) : null;
      case 'rafiqUserEmail': return cfg.email || null;
      case 'rafiqUserName': return cfg.name || null;
      case 'rafiqAdminName': return role === 'admin' ? (cfg.name || null) : null;
      default: return null;
    }
  }

  // Reads the conversations again from the server, without a reload. True when something is different.
  // Waits for this page's own saves first; an answer that crossed a newer save is dropped (the next one has it).
  async function pullMessages() {
    await queue;
    var before = writes, response = await fetch('/' + cfg.role + '/data/messages?version=' + version, { credentials: 'same-origin' });
    if (response.redirected || response.status === 401 || response.status === 403) throw Object.assign(new Error('signed out'), { stop: true });
    if (response.status === 204 || !response.ok) return false;
    var answer = await response.json(), changed = false;
    if (before !== writes) return false;
    version = answer.version;
    Object.keys(answer.values).forEach(function (key) {
      if (!sameJson(getItem(key), answer.values[key])) changed = true;
      values[key] = answer.values[key];
    });
    return changed;
  }
  // Keeps an open messages page current: asks every few seconds while the page is on screen, and at once when it comes back.
  function watchMessages(changed, busy) {
    var timer, asking = false, stopped = false;
    async function look() {
      clearTimeout(timer);
      if (stopped || asking || document.hidden) return;
      asking = true;
      try { if (!busy || !busy()) { if (await pullMessages()) changed(); } } catch (e) { if (e.stop) stopped = true; /* offline: try again later */ }
      asking = false;
      if (!stopped) timer = setTimeout(look, 5000);
    }
    document.addEventListener('visibilitychange', look);
    timer = setTimeout(look, 5000);
  }

  window.RafiqData = {
    watchMessages: watchMessages,
    identity: identity,
    getItem: getItem,
    setItem: setItem,
    removeItem: removeItem,
    key: function (i) { var k = keys(); return i >= 0 && i < k.length ? k[i] : null; },
    get length() { return keys().length; },
    // Clears interface preferences only; server data is never wiped from a page.
    clear: function () { if (browser) browser.clear(); },
    isServerKey: isServerKey,
    // Resolves when every change made so far has been sent.
    saved: function () { return queue; }
  };
})();
