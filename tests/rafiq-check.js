// RAFIQ end-to-end check (day 8). Run the site first, then from the solution folder:
//   node tests/rafiq-check.js            (default http://localhost:5391)
//   node tests/rafiq-check.js http://localhost:5291
// Needs Node 18+, sqlcmd and the local RafiqDB (Windows authentication).
// It creates throwaway accounts d7b_*@rafiq.test with a test-only password, checks every page per role,
// support requests, the AI knowledge base / safety rules, content lists and the primary caregiver,
// then deletes everything it created.
const { execFileSync } = require('child_process');
const BASE = process.argv[2] || 'http://localhost:5391', PASS = 'Day3Test2026';
let pass = 0, fail = 0;
const check = (name, ok, extra = '') => { ok ? pass++ : fail++; console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + extra)); };
const CLEAN = `set nocount on;
declare @u table(Id nvarchar(450));
insert @u select Id from AspNetUsers where Email like 'd7b[_]%@rafiq.test';
delete TicketMessages where TicketId in (select TicketId from SupportTickets where UserId in (select Id from @u));
delete SupportTickets where UserId in (select Id from @u);
delete Notifications where UserId in (select Id from @u);
delete PaymentAttempts where UserId in (select Id from @u);
delete Payments where UserId in (select Id from @u);
delete ReportRecommendations where ReportId in (select ReportId from Reports where BookingId in (select BookingId from Bookings where ClientId like 'bk%[_]t7b'));
delete Reports where BookingId in (select BookingId from Bookings where ClientId like 'bk%[_]t7b');
delete Bookings where ClientId like 'bk%[_]t7b';
delete ChildMilestones where ChildId in (select ChildId from Children where ClientId='child_t7b');
delete AiChatMessages where ChildId in (select ChildId from Children where ClientId='child_t7b');
delete FamilyInvitations where ChildId in (select ChildId from Children where ClientId='child_t7b');
delete Observations where ChildId in (select ChildId from Children where ClientId like '%[_]t7b');
delete Children where ClientId='child_t7b';
delete AiKnowledgeEntries where ClientId like 'knowledge[_]t7b%' or UserId in (select Id from @u);
delete AiSafetyRules where ClientId like 'safety[_]t7b%' or UserId in (select Id from @u);
delete AppSettings where SettingKey like 'content:%' and UpdatedByUserId in (select Id from @u);
delete AppSettings where SettingKey like 'ai:saved%' and UpdatedByUserId in (select Id from @u);
delete AdminActions where UserId in (select Id from @u) or TargetUserId in (select Id from @u);
delete Subscriptions where FamilyId in (select FamilyId from Families where UserId in (select Id from @u));
delete FamilyMembers where UserId in (select Id from @u) or FamilyId in (select FamilyId from Families where UserId in (select Id from @u));
delete Families where UserId in (select Id from @u);
delete SpecialistLanguages where SpecialistId in (select SpecialistId from Specialists where UserId in (select Id from @u));
delete SpecialistSupportAreas where SpecialistId in (select SpecialistId from Specialists where UserId in (select Id from @u));
delete Specialists where UserId in (select Id from @u);
delete AspNetUserRoles where UserId in (select Id from @u);
delete AspNetUsers where Id in (select Id from @u);
select 'left: users=' + str((select count(*) from AspNetUsers where Email like 'd7b[_]%')) + ' tickets=' + str((select count(*) from SupportTickets)) + ' kb=' + str((select count(*) from AiKnowledgeEntries)) + ' rules=' + str((select count(*) from AiSafetyRules));
`;
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();

function client() {
  const jar = {};
  const cookie = () => Object.entries(jar).map(([k, v]) => k + '=' + v).join('; ');
  async function req(path, opt = {}) {
    const r = await fetch(BASE + path, { ...opt, redirect: 'manual', headers: { ...(opt.headers || {}), cookie: cookie() } });
    for (const c of r.headers.getSetCookie?.() || []) { const [kv] = c.split(';'); const i = kv.indexOf('='); jar[kv.slice(0, i)] = kv.slice(i + 1); }
    return r;
  }
  async function page(path) {
    const r = await req(path); const html = await r.text();
    const token = (html.match(/"token":"([^"]+)"/) || html.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/) || [])[1];
    const m = html.match(/window\.RafiqServerData\s*=\s*(\{.*?\});\s*<\/script>/s);
    let data = null; try { data = m && JSON.parse(m[1]); } catch {}
    return { status: r.status, html, token, data };
  }
  async function form(path, fields, token) {
    return req(path, { method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' },
      body: new URLSearchParams({ __RequestVerificationToken: token, ...fields }) });
  }
  return { req, page, form, jar };
}

async function register(c, name, email, role) {
  const p = await c.page('/Account/Register');
  const r = await c.form('/Account/Register', { FullName: name, Email: email, Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: role, Terms: 'true' }, p.token);
  return r.status;
}
async function login(c, email) {
  const p = await c.page('/Account/Login');
  return (await c.form('/Account/Login', { Email: email, Password: PASS }, p.token)).status;
}

(async () => {
  sql(CLEAN);
  const p1 = client(), p2 = client(), sp = client(), ad0 = client(), ad = client(), guest = client();
  check('register parent 1', (await register(p1, 'D7b Parent One', 'd7b_p1@rafiq.test', 'parent')) === 302);
  check('register parent 2', (await register(p2, 'D7b Parent Two', 'd7b_p2@rafiq.test', 'parent')) === 302);
  check('register specialist', (await register(sp, 'D7b Specialist', 'd7b_s@rafiq.test', 'specialist')) === 302);
  check('register admin-to-be', (await register(ad0, 'D7b Admin', 'd7b_a@rafiq.test', 'parent')) === 302);
  const id = e => sql(`select Id from AspNetUsers where Email='${e}'`);
  const P1 = id('d7b_p1@rafiq.test'), P2 = id('d7b_p2@rafiq.test'), A = id('d7b_a@rafiq.test');
  sql(`delete AspNetUserRoles where UserId='${A}'; insert AspNetUserRoles(UserId,RoleId) select '${A}', Id from AspNetRoles where Name='Admin'`);
  // A family and child for parent 1; parent 2 linked to the child by an accepted invitation.
  sql(`if not exists(select 1 from Families where UserId='${P1}') insert Families(Name,CreatedAt,UserId,BillingPaused) values('D7b family',sysutcdatetime(),'${P1}',0);
       insert Children(Name,DateOfBirth,Gender,BornEarly,CreatedAt,FamilyId,ClientId,UpdatedAt,ResponsibilityHold)
         select 'Sami Test','2023-03-01','male',0,sysutcdatetime(),FamilyId,'child_t7b',sysutcdatetime(),0 from Families where UserId='${P1}';
       insert FamilyInvitations(Token,Email,Relationship,Permission,Status,CreatedAt,ExpiresAt,FamilyId,ChildId,InvitedByUserId,AcceptedUserId)
         select 'inv_t7b','d7b_p2@rafiq.test','other','contribute','accepted',sysutcdatetime(),dateadd(day,7,sysutcdatetime()),FamilyId,ChildId,'${P1}','${P2}' from Children where ClientId='child_t7b'`);
  check('admin login (new cookie with role)', (await login(ad, 'd7b_a@rafiq.test')) === 302);

  // ---------- support ----------
  const g = await guest.req('/support/tickets');
  check('guest list -> 401', g.status === 401, g.status);
  const hp1 = await p1.page('/Public/HelpCenter?from=parent');
  check('help center opens for parent', hp1.status === 200 && !!hp1.token, hp1.status);
  let r = await p1.form('/support/tickets/create', { name: 'Parent One', email: 'd7b_p1@rafiq.test', category: 'booking', subject: 'Cannot see my booking', message: 'I booked yesterday and it is not listed.' }, hp1.token);
  const t1 = r.status === 200 ? await r.json() : null;
  check('parent creates ticket', !!t1 && t1.status === 'new' && t1.ownerId === P1 && t1.requesterRole === 'parent' && t1.messages.length === 1, r.status);
  r = await p1.form('/support/tickets/create', { name: 'x', email: 'bad', category: 'booking', subject: 's', message: 'm' }, hp1.token);
  check('bad email rejected', r.status === 400, r.status);
  r = await p1.form('/support/tickets/create', { name: 'x', email: 'a@b.co', category: 'hack', subject: 's', message: 'm' }, hp1.token);
  check('bad category rejected', r.status === 400, r.status);
  r = await p1.form('/support/tickets/create', { name: 'Parent One', email: 'a@b.co', category: 'other', subject: 's' }, hp1.token);
  check('missing message rejected', r.status === 400, r.status);
  r = await p1.form('/support/tickets/create', { name: 'x', email: 'a@b.co', category: 'other', subject: 's', message: 'm' }, 'bad-token');
  check('bad anti-forgery token rejected', r.status === 400, r.status);
  r = await p1.req('/support/tickets');
  let list = await r.json();
  check('parent lists own ticket', list.length === 1 && list[0].id === t1.id);
  const hp2 = await p2.page('/Public/HelpCenter?from=parent');
  r = await p2.req('/support/tickets'); list = await r.json();
  check('other parent sees none', Array.isArray(list) && list.length === 0);
  r = await p2.form('/support/tickets/reply', { id: t1.id, body: 'sneaky' }, hp2.token);
  check('other parent cannot reply', r.status === 404, r.status);
  r = await p2.req('/support/tickets?admin=true');
  check('parent cannot list all', r.status === 403, r.status);
  r = await p2.form('/support/tickets/reply', { id: t1.id, body: 'sneaky', admin: 'true' }, hp2.token);
  check('parent cannot reply as admin', r.status === 403, r.status);
  r = await p2.form('/support/tickets/status', { id: t1.id, status: 'resolved' }, hp2.token);
  check('parent cannot change status', r.status === 403, r.status);
  r = await p1.form('/support/tickets/reply', { id: t1.id, body: 'Booking id is 42.' }, hp1.token);
  check('owner replies', r.status === 200 && (await r.json()).messages.at(-1).authorRole === 'parent', r.status);
  const hsp = await sp.page('/Public/HelpCenter?from=specialist');
  r = await sp.form('/support/tickets/create', { name: 'Spec', email: 'd7b_s@rafiq.test', category: 'profile', subject: 'Profile photo', message: 'Upload fails.' }, hsp.token);
  const t2 = r.status === 200 ? await r.json() : null;
  check('specialist creates ticket', !!t2 && t2.requesterRole === 'specialist', r.status);

  const adm = await ad.page('/Admin/SupportRequests');
  check('admin support page opens', adm.status === 200 && !!adm.token, adm.status);
  r = await ad.req('/support/tickets?admin=true'); list = await r.json();
  check('admin lists all', list.filter(t => [t1.id, t2.id].includes(t.id)).length === 2);
  r = await ad.form('/support/tickets/reply', { id: t1.id, body: 'We found it, please refresh.', admin: 'true' }, adm.token);
  let t = r.status === 200 ? await r.json() : {};
  check('admin replies -> in_progress', t.status === 'in_progress' && t.messages?.at(-1).authorRole === 'admin', r.status);
  r = await ad.form('/support/tickets/status', { id: t1.id, status: 'done' }, adm.token);
  check('bad status rejected', r.status === 400, r.status);
  r = await ad.form('/support/tickets/status', { id: t1.id, status: 'resolved' }, adm.token);
  check('admin resolves', r.status === 200 && (await r.json()).status === 'resolved', r.status);
  const notes = sql(`select count(*) from Notifications where UserId='${P1}' and Type='support'`);
  check('parent got 2 support notices', notes === '2', notes);
  const pd = await p1.page('/Parent/ParentDashboard');
  const served = JSON.parse(pd.data?.values?.rafiqSupportTickets || '[]');
  check('parent page serves own tickets', served.length === 1 && served[0].status === 'resolved', pd.status);
  const nserved = JSON.parse(pd.data?.values?.rafiqNotifications || '[]');
  check('parent page serves support notice', nserved.some(n => n.type === 'support'));

  // ---------- AI governance ----------
  let ag = await ad.page('/Admin/AiGovernance');
  check('admin AI page opens', ag.status === 200, ag.status);
  const knowledge = [{ id: 'knowledge_t7b', title: 'Screen time', category: 'Behavior', ageGroup: 'all', content: 'Keep screens under one hour a day for young children.', sourceLabel: 'Test', status: 'active', createdAt: new Date().toISOString(), extra: 'kept' },
                     { id: 'knowledge_t7b_off', title: 'Inactive entry', category: 'X', ageGroup: 'all', content: 'Not used.', status: 'inactive' }];
  r = await ad.form('/admin/data/ai-knowledge', { json: JSON.stringify(knowledge) }, ag.token);
  check('save knowledge', r.status === 200, r.status + ' ' + await r.text());
  check('knowledge rows in DB', sql(`select count(*) from AiKnowledgeEntries where ClientId like 'knowledge_t7b%'`) === '2');
  r = await ad.form('/admin/data/ai-knowledge', { json: JSON.stringify([{ id: 'k_bad', title: '', content: '' }]) }, ag.token);
  check('empty knowledge entry rejected', r.status === 400, r.status);
  const rules = [{ id: 'safety_t7b', title: 'Test red flag', severity: 'critical', triggerTerms: ['swallowed a battery', 'بلع بطارية'], action: 'emergency', response: 'Go to the emergency room now.', status: 'active' }];
  r = await ad.form('/admin/data/ai-safety', { json: JSON.stringify(rules) }, ag.token);
  check('save safety rules', r.status === 200, r.status + ' ' + await r.text());
  check('safety trigger stored per line', sql(`select len(TriggerText)-len(replace(TriggerText,char(10),'')) from AiSafetyRules where ClientId='safety_t7b' and TriggerText like 'swallowed a battery'+char(10)+'%' and unicode(substring(TriggerText,21,1))=1576`) === '1');
  r = await ad.form('/admin/data/ai-safety', { json: JSON.stringify([{ id: 's_bad', triggerTerms: ['ab'], response: 'x' }]) }, ag.token);
  check('too-short trigger rejected', r.status === 400, r.status);
  ag = await ad.page('/Admin/AiGovernance');
  const kServed = JSON.parse(ag.data?.values?.rafiqAIKnowledgeBase || '[]');
  check('knowledge served back with extra field', kServed.some(k => k.id === 'knowledge_t7b' && k.extra === 'kept' && k.status === 'active'));
  const sServed = JSON.parse(ag.data?.values?.rafiqAISafetyRules || '[]');
  check('safety served back with terms', sServed.some(s => s.id === 'safety_t7b' && s.triggerTerms.length === 2));
  // The assistant answers the admin's rule before any model, without counting.
  const ai = await p1.page('/Parent/AiAssistant');
  r = await p1.form('/parent/data/ai-ask', { childId: 'child_t7b', id: 'q_t7b1', replyId: 'a_t7b1', question: 'My son swallowed a battery what do I do' }, ai.token);
  let ans = r.status === 200 ? await r.json() : {};
  check('safety rule answers first', ans.answer === 'Go to the emergency room now.' && ans.emergency === true, r.status + ' ' + JSON.stringify(ans));
  r = await p1.form('/parent/data/ai-ask', { childId: 'child_t7b', id: 'q_t7b2', replyId: 'a_t7b2', question: 'ابني بلع بطارية' }, ai.token);
  ans = r.status === 200 ? await r.json() : {};
  check('Arabic trigger works', ans.answer === 'Go to the emergency room now.', JSON.stringify(ans));
  // Removing a rule from the list removes it from the database.
  r = await ad.form('/admin/data/ai-safety', { json: '[]' }, ag.token);
  check('emptying safety list removes rows', r.status === 200 && sql(`select count(*) from AiSafetyRules where ClientId='safety_t7b'`) === '0');
  ag = await ad.page('/Admin/AiGovernance');
  check('emptied list served as [] (not re-seeded)', ag.data?.values?.rafiqAISafetyRules === '[]', ag.data?.values?.rafiqAISafetyRules);
  r = await p1.form('/admin/data/ai-safety', { json: '[]' }, ai.token);
  check('parent cannot save admin data', r.status === 302 || r.status === 403, r.status);

  // ---------- content ----------
  const cm = await ad.page('/Admin/ContentManagement');
  check('content page opens', cm.status === 200, cm.status);
  const ms = [{ id: 'm_t7b', title: 'Walks alone', ageGroup: '12-18' }];
  r = await ad.form('/admin/data/content', { key: 'rafiqContentMilestones', json: JSON.stringify(ms) }, cm.token);
  check('save content list', r.status === 200, r.status);
  r = await ad.form('/admin/data/content', { key: 'rafiqUsers', json: '[]' }, cm.token);
  check('unknown content key rejected', r.status === 400, r.status);
  r = await ad.form('/admin/data/content', { key: 'rafiqContentMilestones', json: '{bad' }, cm.token);
  check('bad content JSON rejected', r.status === 400, r.status);
  const cm2 = await ad.page('/Admin/ContentManagement');
  check('content served back', cm2.data?.values?.rafiqContentMilestones === JSON.stringify(ms));
  const ov = await ad.page('/Admin/AdminDashboard');
  check('admin overview gets support tickets', JSON.parse(ov.data?.values?.rafiqSupportTickets || '[]').length >= 2);

  // ---------- primary caregiver ----------
  const fd = await ad.page('/Admin/UsersManagement');
  const kids = JSON.parse(fd.data?.values?.rafiqChildren || '[]');
  const kid = kids.find(k => k.id === 'child_t7b');
  check('child served with owner as primary', kid?.primaryManagerId === P1, kid?.primaryManagerId);
  const S = id('d7b_s@rafiq.test');
  r = await ad.form('/admin/data/child-primary', { json: JSON.stringify({ id: 'child_t7b', primaryManagerId: S, responsibilityHold: false }) }, fd.token);
  check('unlinked person rejected', r.status === 400, r.status);
  r = await ad.form('/admin/data/child-primary', { json: JSON.stringify({ id: 'child_t7b', primaryManagerId: P2, responsibilityHold: false }) }, fd.token);
  check('linked caregiver assigned', r.status === 200 && sql(`select PrimaryManagerId from Children where ClientId='child_t7b'`) === P2, r.status);
  const p2page = await p2.page('/Parent/ParentDashboard');
  const kid2 = JSON.parse(p2page.data?.values?.rafiqChildren || '[]').find(k => k.id === 'child_t7b');
  check('caregiver sees self as primary', kid2?.primaryManagerId === P2);
  // Deactivating the primary caregiver puts the child on hold.
  r = await ad.form('/admin/data/account-status', { json: JSON.stringify({ accountId: P2, status: 'inactive', reason: 'Test deactivation', role: 'parent' }) }, fd.token);
  check('deactivate caregiver', r.status === 200, r.status);
  check('child put on hold', sql(`select ResponsibilityHold from Children where ClientId='child_t7b'`) === '1');
  r = await ad.form('/admin/data/child-primary', { json: JSON.stringify({ id: 'child_t7b', primaryManagerId: P2, responsibilityHold: false }) }, fd.token);
  check('hold cleared for same person allowed only as hold change', r.status === 200);
  r = await ad.form('/admin/data/child-primary', { json: JSON.stringify({ id: 'child_t7b', primaryManagerId: P1, responsibilityHold: false }) }, fd.token);
  check('owner reassigned (stored as null)', r.status === 200 && sql(`select isnull(PrimaryManagerId,'NULL') from Children where ClientId='child_t7b'`) === 'NULL', r.status);

  // ---------- one address per page ----------
  const goes = async (c, from) => { const x = await c.req(from); return x.status + ' ' + (x.headers.get('location') || ''); };
  for (const [from, to] of [['/parent/bookings.html?booking=a%201', '301 /Parent/Bookings?booking=a%201'], ['/public/login.html', '301 /Account/Login'], ['/public/forgot-password.html?uid=x&token=y', '301 /Account/ForgotPassword?uid=x&token=y'],
    ['/meetingZoom/index.html?booking=1', '301 /Meeting/Index?booking=1'], ['/parent/bookings', '302 /Parent/Bookings'], ['/', '302 /Home/Index']]) { const x = await goes(p1, from); check(from + ' leads to the page', x === to, x); }

  // ---------- messages that arrive while the page is open ----------
  r = await p1.req('/parent/data/messages'); const talk = r.status === 200 ? await r.json() : {};
  check('parent reads the current conversations', Array.isArray(JSON.parse(talk.values?.rafiqDirectConversations || 'null')), r.status);
  r = await p1.req('/parent/data/messages?version=' + talk.version); check('nothing is sent when nothing changed', r.status === 204, r.status);
  r = await sp.req('/specialist/data/messages'); check('a specialist who is not approved cannot read conversations', r.status === 403, r.status);
  r = await p1.req('/specialist/data/messages'); check('a parent cannot read the specialist address', r.status !== 200, r.status);
  r = await guest.req('/parent/data/messages'); check('a guest cannot read conversations', r.status !== 200, r.status);

  // ---------- every page, per role ----------
  const routes = {
    guest: ['/Home/Index','/Home/About','/Home/Contact','/Public/Index','/Public/About','/Public/CaregiverInvitation','/Account/ForgotPassword','/Public/HelpCenter','/Account/Login','/Account/Register'],
    parent: '/Parent/AboutMe /Parent/Activities /Parent/AiAssistant /Parent/Album /Parent/Booking /Parent/Bookings /Parent/Challenges /Parent/ChildHistory /Parent/ChildProfile /Parent/DailyActivity /Parent/FollowUpRequest /Parent/GettingStarted /Parent/Guide /Parent/Health /Parent/InvitedChild /Parent/Messages /Parent/Milestones /Parent/Onboarding /Parent/ParentDashboard /Parent/Payment /Parent/PlayOnScreen /Parent/Screening /Parent/Settings /Parent/SpecialistProfile /Parent/SpecialistReport /Parent/Specialists /Parent/StartGuide /Parent/Subscription /Parent/SupportAreas /Parent/SupportDetail /Parent/SupportDiscovery /Parent/SupportJourney /Parent/SupportPractice /Parent/SupportTools /Parent/SupportVisit'.split(' '),
    specialist: '/Specialist/Availability /Specialist/BookingDetails /Specialist/Clients /Specialist/Consultation /Specialist/Earnings /Specialist/FollowUp /Specialist/Messages /Specialist/Profile /Specialist/ReportForm /Specialist/Schedule /Specialist/SpecialistBookings /Specialist/SpecialistDashboard /Specialist/SpecialistOnboarding /Specialist/SpecialistSettings'.split(' '),
    admin: '/Admin/AdminDashboard /Admin/AdminSettings /Admin/AiGovernance /Admin/Appearance /Admin/BillingManagement /Admin/BookingsManagement /Admin/ContentManagement /Admin/ReportsAnalytics /Admin/SpecialistApprovals /Admin/SpecialistsManagement /Admin/SupportRequests /Admin/UsersManagement'.split(' ')
  };
  const who = { guest, parent: p1, specialist: sp, admin: ad };
  for (const [role, list] of Object.entries(routes)) {
    const bad = [];
    for (const path of list) {
      const res = await who[role].req(path);
      const ok = res.status === 200 || (res.status === 302 && role !== 'admin');   // parent/specialist pages may send to onboarding
      if (!ok) bad.push(path + ' ' + res.status);
      await res.arrayBuffer();
    }
    check(`${role}: ${list.length} pages open`, bad.length === 0, bad.join(', '));
  }
  // Signed-out visitors and other roles are kept out.
  for (const [role, path] of [['guest', '/Parent/ParentDashboard'], ['guest', '/Admin/AdminDashboard'], ['parent', '/Admin/AdminDashboard'], ['parent', '/Specialist/SpecialistDashboard'], ['specialist', '/Parent/Health']]) {
    const res = await who[role].req(path);
    check(`${role} kept out of ${path}`, res.status === 302 && !/^\/(parent|admin|specialist)\//.test(new URL(res.headers.get('location'), BASE).pathname), res.status + ' ' + res.headers.get('location'));
  }
  const home = await p1.page('/Parent/ParentDashboard');
  check('no identity kept in sessionStorage by the bridge', !/sessionStorage\.setItem\('rafiqRole'/.test(home.html));
  check('identity served by the server', home.data?.role === 'parent' && home.data?.me === P1);

  // ---------- payment through CliQ (JoPACC sandbox; needs internet) ----------
  const pay1 = await p1.page('/Parent/Payment'), pay2 = await p2.page('/Parent/Payment');
  const FAM = 'family_' + P1;
  r = await p1.form('/parent/data/membership', { json: JSON.stringify({ familyId: FAM, plan: 'plus', status: 'active' }) }, pay1.token);
  check('Plus cannot start without CliQ', r.status === 400, r.status);
  r = await p1.form('/parent/checkout/start', { kind: 'nothing', target: FAM }, pay1.token);
  check('unknown payment kind rejected', r.status === 400, r.status);
  r = await guest.req('/parent/checkout/start', { method: 'POST' });
  check('guest cannot start a payment', r.status === 302 || r.status === 401 || r.status === 400, r.status);
  r = await p2.form('/parent/checkout/start', { kind: 'subscription', target: FAM }, pay2.token);
  check('only the billing manager pays for Plus', r.status === 400 || r.status === 403, r.status);
  r = await p1.form('/parent/checkout/start', { kind: 'subscription', target: FAM }, pay1.token);
  const st = r.status === 200 ? await r.json() : null;
  check('Plus payment request accepted by JoPACC', !!st?.messageId && Number(st.amount) === 5 && st.currency === 'JOD', r.status + ' ' + (st ? '' : await r.text().catch(() => '')));
  if (st?.messageId) {
    r = await p2.form('/parent/checkout/confirm', { messageId: st.messageId }, pay2.token);
    check("another parent cannot confirm someone else's payment", r.status === 404, r.status);
    r = await p1.form('/parent/checkout/confirm', { messageId: st.messageId }, pay1.token);
    const paid = r.status === 200 ? await r.json() : null;
    check('JoPACC confirms, Plus payment recorded', paid?.status === 'paid' && paid.reference === st.messageId && paid.method === 'cliq', r.status);
    check('Plus active in the database', sql(`select count(*) from Subscriptions s join Plans p on p.PlanId=s.PlanId join Families f on f.FamilyId=s.FamilyId where f.UserId='${P1}' and p.Name='Plus' and s.Status='active'`) === '1');
    check('payment row has method cliq and JoPACC reference', sql(`select count(*) from Payments where UserId='${P1}' and Method='cliq' and Reference='${st.messageId}'`) === '1');
    r = await p1.form('/parent/checkout/confirm', { messageId: st.messageId }, pay1.token);
    check('confirming twice does not pay twice', r.status === 200 && sql(`select count(*) from Payments where UserId='${P1}'`) === '1', r.status);
    r = await p1.form('/parent/checkout/start', { kind: 'subscription', target: FAM }, pay1.token);
    check('no second Plus payment while active', r.status === 400, r.status);
  }
  // A session the specialist accepted (status confirmed), price 12.50.
  sql(`insert Bookings(SessionDate,SessionTime,ConsultationType,Status,Price,CreatedAt,ChildId,UserId,SpecialistId,ClientId,DataJson,UpdatedAt)
       select dateadd(day,5,cast(getdate() as date)),'10:00','online','confirmed',12.50,sysutcdatetime(),ChildId,'${P1}',(select top 1 SpecialistId from Specialists where VerificationStatus='approved'),'bk_t7b','{}',sysutcdatetime() from Children where ClientId='child_t7b'`);
  const bk = await p1.page('/Parent/Bookings');
  r = await p1.form('/parent/data/booking', { json: JSON.stringify({ id: 'bk_t7b', status: 'confirmed', sessionPayment: { status: 'paid', amount: 12.5 } }) }, bk.token);
  check('session cannot be marked paid without CliQ', r.status === 400, r.status);
  r = await p1.form('/parent/checkout/start', { kind: 'session', target: 'bk_t7b' }, bk.token);
  const ss = r.status === 200 ? await r.json() : null;
  check('session payment request accepted by JoPACC', !!ss?.messageId && Number(ss.amount) === 12.5, r.status);
  if (ss?.messageId) {
    r = await p1.form('/parent/checkout/confirm', { messageId: ss.messageId }, bk.token);
    const sp1 = r.status === 200 ? await r.json() : null;
    const rate = Number(sp1?.commissionRate);
    check('session paid, commission and held payout from the server', sp1?.status === 'paid' && sp1.payoutStatus === 'held' && Math.abs(Number(sp1.commission) - Math.round(12.5 * rate) / 100) < 0.011 && Math.abs(Number(sp1.specialistNet) + Number(sp1.commission) - 12.5) < 0.001, JSON.stringify(sp1));
    r = await p1.form('/parent/data/booking', { json: JSON.stringify({ id: 'bk_t7b', status: 'confirmed', sessionPayment: { status: 'paid', amount: 12.5 } }) }, bk.token);
    check('page sync after CliQ payment is accepted', r.status === 200, r.status);
    const again = await p1.page('/Parent/Bookings');
    const served = JSON.parse(again.data?.values?.rafiqBookings || '[]').find(b => b.id === 'bk_t7b');
    check('booking served with CliQ payment', served?.sessionPayment?.provider === 'cliq' && served.sessionPayment.reference === ss.messageId, JSON.stringify(served?.sessionPayment || null));
    r = await p1.form('/parent/checkout/start', { kind: 'session', target: 'bk_t7b' }, bk.token);
    check('paid session cannot be paid again', r.status === 400, r.status);
  }

  // ---------- AI tools around a session (local Ollama; skipped when Ollama is not running) ----------
  const ollama = await fetch('http://localhost:11434/api/tags').then(x => x.ok).catch(() => false);
  sql(`insert Specialists(Bio,ExperienceYears,Qualification,LicenseNumber,SessionFee,Currency,OffersOnline,OffersInPerson,VerificationStatus,CredentialFileName,ApprovedAt,UserId,SpecialtyId,ClientId,CreatedAt,ProfileJson,ReviewJson,UpdatedAt)
         select top 1 Bio,ExperienceYears,Qualification,'T7B-1',SessionFee,Currency,OffersOnline,OffersInPerson,'approved',null,sysutcdatetime(),'${S}',SpecialtyId,'specialist_t7b',sysutcdatetime(),replace(ProfileJson,ClientId,'specialist_t7b'),null,sysutcdatetime() from Specialists where VerificationStatus='approved';
       insert SpecialistLanguages(Language,SpecialistId) select 'ar',SpecialistId from Specialists where ClientId='specialist_t7b';
       insert SpecialistSupportAreas(SpecialistId,SupportAreaId) select SpecialistId,(select top 1 SupportAreaId from SupportAreas) from Specialists where ClientId='specialist_t7b';
       insert ChildMilestones(Status,CheckedAt,ChildId,MilestoneId) select 'not_yet',sysutcdatetime(),ChildId,50 from Children where ClientId='child_t7b';
       insert Bookings(SessionDate,SessionTime,ConsultationType,Status,Reason,Price,CreatedAt,ChildId,UserId,SpecialistId,ClientId,DataJson,UpdatedAt)
         select dateadd(day,6,cast(getdate() as date)),'11:00','online','confirmed',N'He says only a few words and points instead of talking.',15,sysutcdatetime(),ChildId,'${P1}',(select SpecialistId from Specialists where ClientId='specialist_t7b'),'bk3_t7b','{}',sysutcdatetime() from Children where ClientId='child_t7b';
       insert Bookings(SessionDate,SessionTime,ConsultationType,Status,Reason,Price,CreatedAt,ChildId,UserId,SpecialistId,ClientId,DataJson,UpdatedAt)
         select dateadd(day,-3,cast(getdate() as date)),'11:00','online','completed',N'Speech follow-up',15,sysutcdatetime(),ChildId,'${P1}',(select SpecialistId from Specialists where ClientId='specialist_t7b'),'bk2_t7b','{}',sysutcdatetime() from Children where ClientId='child_t7b';
       insert Reports(Summary,Observations,FollowUpPlan,Status,SubmittedAt,BookingId,DataJson)
         select N'Expressive language below age expectations; good receptive language and joint attention.',N'Uses about 15 words' + char(10) + N'Fronting of /k/ and /g/' + char(10) + N'Good eye contact and turn taking','Review in 4 weeks.','submitted',sysutcdatetime(),BookingId,JSON_MODIFY('{}','$.specialistNote',N'Sami enjoyed the picture cards.') from Bookings where ClientId='bk2_t7b';
       insert ReportRecommendations(OrderNo,Text,ReportId) select 1,N'Model two-word phrases during play.',ReportId from Reports r join Bookings b on b.BookingId=r.BookingId where b.ClientId='bk2_t7b';`);
  const bk1 = await p1.page('/Parent/Bookings');
  r = await guest.req('/parent/ai/session-questions', { method: 'POST' });
  check('guest cannot use the AI tools', r.status === 302 || r.status === 401 || r.status === 400, r.status);
  const sf = await sp.page('/Specialist/ReportForm');
  r = await sp.form('/parent/ai/session-questions', { bookingId: 'bk3_t7b' }, sf.token);
  check('specialist cannot use the parent AI tools', r.status === 302 || r.status === 403, r.status);
  r = await p1.form('/specialist/ai/report-draft', { bookingId: 'bk3_t7b', notes: 'x'.repeat(40) }, bk1.token);
  check('parent cannot use the specialist draft', r.status === 302 || r.status === 403, r.status);
  r = await p1.form('/parent/ai/session-questions', { bookingId: 'bk2_t7b' }, bk1.token);
  check('no questions for a finished session', r.status === 400, r.status);
  // "I have a concern": Rafiq listens and suggests a plan (the words come from the AI; access and limits are checked here).
  r = await guest.req('/parent/ai/concern-listen', { method: 'POST' });
  check('guest cannot talk to Rafiq about a concern', r.status === 302 || r.status === 401 || r.status === 400, r.status);
  r = await sp.form('/parent/ai/concern-plan', { childId: 'child_t7b', details: '{"example":"x"}' }, sf.token);
  check('specialist cannot ask for a family plan', r.status === 302 || r.status === 403, r.status);
  r = await p1.form('/parent/ai/concern-listen', { childId: 'child_of_someone_else', text: 'He wakes at night', lang: 'en' }, bk1.token);
  check('no concern for an unknown child', r.status === 404, r.status);
  r = await p1.form('/parent/ai/concern-plan', { childId: 'child_t7b', details: '{}', lang: 'en' }, bk1.token);
  check('a plan needs the family’s own words', r.status === 400, r.status);
  // Growth journal: Rafiq answers a saved note (access, danger words and the saved answer are checked here).
  r = await guest.req('/parent/ai/note-reply', { method: 'POST' });
  check('guest cannot ask about a note', r.status === 302 || r.status === 401 || r.status === 400, r.status);
  r = await sp.form('/parent/ai/note-reply', { noteId: 'note_t7b_1' }, sf.token);
  check('specialist cannot ask about a family note', r.status === 302 || r.status === 403, r.status);
  r = await p1.form('/parent/ai/note-reply', { noteId: 'note_missing', lang: 'en' }, bk1.token);
  check('no answer for an unknown note', r.status === 404, r.status);
  for (const [id, text] of [['note_t7b_1', 'He cried when the shop got loud'], ['note_t7b_2', 'ابني ما عم يتنفس منيح']])
    r = await p1.form('/parent/data/child-record', { kind: 'observation', childId: 'child_t7b', json: JSON.stringify({ id, childId: 'child_t7b', type: 'observation', text, rafiqReply: { en: { reply: 'made up by the page' } } }) }, bk1.token);
  check('a note is saved before Rafiq answers', r.status === 200, r.status);
  r = await p1.form('/parent/ai/note-reply', { noteId: 'note_t7b_2', lang: 'ar' }, bk1.token);
  check('danger words get the emergency answer', r.status === 200 && (await r.json()).urgent === true, r.status);
  sql("insert NoteReplies(Language,Reply,Steps,SuggestSpecialist,CreatedAt,ObservationId) select 'en',N'Loud places are hard.',N'Go early.' + char(10) + N'Bring a song.',0,dateadd(second,5,sysutcdatetime()),ObservationId from Observations where ClientId='note_t7b_1'");
  r = await p1.form('/parent/ai/note-reply', { noteId: 'note_t7b_1', lang: 'en' }, bk1.token);
  const nr = r.status === 200 ? await r.json() : null;
  check('a saved answer is given again without the AI', nr?.reply === 'Loud places are hard.' && nr.steps.length === 2, JSON.stringify(nr));
  const gj = JSON.parse((await p1.page('/Parent/Milestones')).data?.values?.rafiqAgeObservations_child_t7b || '[]').find(n => n.id === 'note_t7b_1');
  check('the page gets the server’s answer, not one it made up', gj?.rafiqReply?.en?.reply === 'Loud places are hard.', JSON.stringify(gj?.rafiqReply));
  r = await p1.form('/parent/ai/save-questions', { bookingId: 'bk3_t7b', text: 'x'.repeat(1600) }, bk1.token);
  check('too long questions rejected', r.status === 400, r.status);
  r = await p1.form('/parent/ai/save-questions', { bookingId: 'bk3_t7b', text: '1. How many words should he say now?' }, bk1.token);
  check('family saves questions for the specialist', r.status === 200, r.status);
  const sb = await sp.page('/Specialist/BookingDetails');
  const sbk = JSON.parse(sb.data?.values?.rafiqBookings || '[]').find(b => b.id === 'bk3_t7b');
  check('specialist sees the family questions', sbk?.familyQuestions === '1. How many words should he say now?', JSON.stringify(sbk?.familyQuestions));
  r = await sp.form('/specialist/ai/report-draft', { bookingId: 'bk3_t7b', notes: 'short' }, sf.token);
  check('draft needs real notes', r.status === 400, r.status);
  r = await sp.form('/specialist/ai/report-draft', { bookingId: 'bk2_t7b', notes: 'good eye contact, about 15 words, fronting k and g' }, sf.token);
  check('no draft for a submitted report', r.status === 400, r.status);
  if (!ollama) console.log('SKIP AI answers: Ollama is not running on http://localhost:11434');
  else {
    r = await p1.form('/parent/ai/session-questions', { bookingId: 'bk3_t7b', lang: 'en' }, bk1.token);
    const qa = r.status === 200 ? await r.json() : null;
    check('AI suggests questions before the session', qa?.questions?.length >= 1, r.status);
    r = await sp.form('/specialist/ai/report-draft', { bookingId: 'bk3_t7b', notes: 'good eye contact, about 15 words, fronting k and g, mother cooperative, picture cards worked. Home: name objects, two-word phrases. Review in one month.' }, sf.token);
    const dr = r.status === 200 ? await r.json() : null;
    check('AI drafts the report from notes', !!dr?.summary && typeof dr.recommendations === 'string' && dr.recommendations.length > 0, r.status);
    check('the draft is not saved as a report', sql("select count(*) from Reports r join Bookings b on b.BookingId=r.BookingId where b.ClientId='bk3_t7b'") === '0');
    const rp = await p1.page('/Parent/SpecialistReport');
    let t0 = Date.now();
    r = await p1.form('/parent/ai/explain-report', { reportId: 'report_bk2_t7b', lang: 'en' }, rp.token);
    const ex = r.status === 200 ? await r.json() : null;
    check('AI explains the report in plain words', !!ex?.meaning && Array.isArray(ex.atHome), r.status);
    t0 = Date.now();
    r = await p1.form('/parent/ai/explain-report', { reportId: 'report_bk2_t7b', lang: 'en' }, rp.token);
    const ex2 = r.status === 200 ? await r.json() : null;
    check('explanation saved with the report (second time instant)', ex2?.meaning === ex?.meaning && Date.now() - t0 < 3000, Date.now() - t0 + 'ms');
    const rp2 = await p1.page('/Parent/SpecialistReport');
    const served = JSON.parse(rp2.data?.values?.rafiqSpecialistReports || '[]').find(x => x.id === 'report_bk2_t7b');
    check('report served with its explanation', served?.aiExplain?.en?.meaning === ex?.meaning);
  }

  console.log(`RESULT ${pass} passed, ${fail} failed`);
  console.log(sql(CLEAN));
})().catch(e => { try { sql(CLEAN); } catch {} console.error(e); console.log(`RESULT ${pass} passed, ${fail + 1} failed`); });
