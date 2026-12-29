// Checks the site's e-mails against a fake mail server on this machine: nothing is really sent, no Gmail account needed.
//   1. start the site with: Email__Host=localhost Email__Port=5398 Email__Address=site@rafiq.test Email__AppPassword=x --urls http://localhost:5393
//   2. node tests/email-check.js
// It uses its own throwaway accounts (d7m_*@rafiq.test) and deletes everything it created.
const net = require('net'), { execFileSync } = require('child_process');
const BASE = process.argv[2] || 'http://localhost:5393', PASS = 'Day3Test2026', NEW = 'Changed2026Test';
let pass = 0, fail = 0;
const check = (n, ok, x = '') => { ok ? pass++ : fail++; console.log((ok ? 'PASS ' : 'FAIL ') + n + (ok ? '' : '  ' + x)); };
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
const wait = ms => new Promise(r => setTimeout(r, ms));
const CLEAN = `declare @u table(Id nvarchar(450)); insert @u select Id from AspNetUsers where Email like 'd7m[_]%@rafiq.test';
declare @f table(Id int); insert @f select FamilyId from Families where UserId in (select Id from @u);
declare @c table(Id int); insert @c select ChildId from Children where FamilyId in (select Id from @f);
delete TicketMessages where TicketId in (select TicketId from SupportTickets where UserId in (select Id from @u)); delete SupportTickets where UserId in (select Id from @u);
delete AdminActions where UserId in (select Id from @u) or TargetUserId in (select Id from @u);
delete Notifications where UserId in (select Id from @u) or ChildId in (select Id from @c); delete Bookings where ChildId in (select Id from @c);
delete FamilyInvitations where ChildId in (select Id from @c); delete Children where ChildId in (select Id from @c);
delete Subscriptions where FamilyId in (select Id from @f); delete FamilyMembers where UserId in (select Id from @u) or FamilyId in (select Id from @f);
delete Families where FamilyId in (select Id from @f);
delete SpecialistLanguages where SpecialistId in (select SpecialistId from Specialists where UserId in (select Id from @u));
delete SpecialistSupportAreas where SpecialistId in (select SpecialistId from Specialists where UserId in (select Id from @u));
delete Specialists where UserId in (select Id from @u); delete AspNetUserRoles where UserId in (select Id from @u); delete AspNetUsers where Id in (select Id from @u);
select count(*) from AspNetUsers where Email like 'd7m[_]%'`;

// ---------- the fake mail server ----------
const mails = [];
const smtp = net.createServer(s => {
  let buf = '', body = null, to = '';
  s.on('error', () => {}); s.write('220 fake\r\n');
  s.on('data', d => {
    buf += d.toString('latin1');
    for (let i; (i = buf.indexOf('\r\n')) >= 0;) {
      const line = buf.slice(0, i); buf = buf.slice(i + 2);
      if (body !== null) {
        if (line !== '.') { body += line + '\r\n'; continue; }
        // the message has parts: plain words, the page, and its pictures
        const full = body, at = body.search(/content-type: text\/html/i), cid = (full.match(/content-id:/gi) || []).length;
        if (at >= 0) { const b = full.lastIndexOf('\r\n--', at), mark = full.slice(b, full.indexOf('\r\n', b + 2)); body = full.slice(b + 2, full.indexOf(mark, b + 5)); }
        const cut = body.indexOf('\r\n\r\n'), head = body.slice(0, cut), raw = body.slice(cut + 4);
        const html = /base64/i.test(head.match(/content-transfer-encoding:.*/i)?.[0] || '') ? Buffer.from(raw, 'base64').toString('utf8')
          : Buffer.from(raw.replace(/=\r\n/g, '').replace(/=([0-9A-F]{2})/g, (_, h) => String.fromCharCode(parseInt(h, 16))), 'latin1').toString('utf8');
        mails.push({ to, head, html, full, pictures: cid, link: (html.match(/href="([^"]+)"/) || [])[1]?.replace(/&amp;/g, '&') });
        body = null; s.write('250 ok\r\n');
      } else if (/^DATA/i.test(line)) { body = ''; s.write('354 go\r\n'); }
      else if (/^RCPT TO:<(.+)>/i.test(line)) { to = line.match(/<(.+)>/)[1]; s.write('250 ok\r\n'); }
      else if (/^QUIT/i.test(line)) { s.end('221 bye\r\n'); }
      else s.write('250 ok\r\n');
    }
  });
});
const mailTo = async (to, ms = 5000) => { for (let t = 0; t < ms; t += 100) { const i = mails.findIndex(m => m.to === to); if (i >= 0) return mails.splice(i, 1)[0]; await wait(100); } return null; };

function client() {
  const jar = {};
  async function req(path, opt = {}) {
    const r = await fetch(BASE + path, { ...opt, redirect: 'manual', headers: { ...(opt.headers || {}), cookie: Object.entries(jar).map(([k, v]) => k + '=' + v).join('; ') } });
    for (const c of r.headers.getSetCookie()) { const [kv] = c.split(';'), i = kv.indexOf('='); jar[kv.slice(0, i)] = kv.slice(i + 1); }
    return r;
  }
  const token = async path => (await (await req(path)).text()).match(/"token":"([^"]+)"/)?.[1];
  const form = async (path, f, from) => req(path, { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: await token(from), ...f }) });
  return { req, form };
}
const FORGOT = '/Account/ForgotPassword', LOGIN = '/Account/Login';
const register = (c, email, role, name = 'Mail <b>Test</b>') => c.form('/Account/Register', { FullName: name, Email: email, Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: role, Terms: 'true' }, '/Account/Register');
const login = async (c, email, password) => (await c.form(LOGIN, { Email: email, Password: password }, LOGIN)).status;

(async () => {
  await new Promise(r => smtp.listen(5398, r));
  for (let i = 0; i < 40; i++) { try { await fetch(BASE + LOGIN); break; } catch { await wait(500); } }
  sql(CLEAN);
  try {
    const P = 'd7m_p1@rafiq.test', S = 'd7m_s@rafiq.test', C = 'd7m_c@rafiq.test', p = client(), sp = client(), guest = client();
    check('accounts created', (await register(p, P, 'parent')).status === 302 && (await register(sp, S, 'specialist')).status === 302);

    // ---------- welcome ----------
    const wp = await mailTo(P), ws = await mailTo(S);
    check('parent gets a welcome email in both languages', !!wp && wp.html.includes('أهلاً Mail!') && wp.html.includes('Hi Mail!') && wp.link.endsWith('/Parent/ParentDashboard'), wp?.link);
    check('specialist gets their own welcome email', !!ws && ws.html.includes('specialist account') && ws.link.endsWith('/Specialist/SpecialistOnboarding'), ws?.link);
    const again = await register(client(), P, 'parent');
    check('an address already registered gets no second welcome', again.status === 200 && !(await mailTo(P, 800)), again.status);
    const L = 'd7m_l@rafiq.test', bad = await register(client(), L, 'parent', 'evil.com/win now'), wl = await mailTo(L);
    check('a link typed as a name is not sent', bad.status === 200 || (!!wl && !wl.html.includes('evil')), bad.status);

    // ---------- forgotten password ----------
    let r = await guest.form(FORGOT, { address: 'not-an-email' }, FORGOT);
    check('bad address refused', r.status === 400, r.status);
    r = await guest.form(FORGOT, { address: 'd7m_nobody@rafiq.test' }, FORGOT);
    check('unknown address: same answer, no email', r.status === 200 && !(await mailTo('d7m_nobody@rafiq.test', 1200)), r.status);
    r = await guest.form(FORGOT, { address: P.toUpperCase() }, FORGOT);
    const m = await mailTo(P);
    check('reset email arrives with both languages', r.status === 200 && !!m && m.html.includes('كلمة سر') && m.html.includes('Reset password'), r.status);
    r = await guest.form(FORGOT, { address: P }, FORGOT);
    check('second request within a minute refused', r.status === 429 && !(await mailTo(P, 800)), r.status);
    const u = new URL(m.link), q = { uid: u.searchParams.get('uid'), token: u.searchParams.get('token') };
    check('link opens this site, without the address in it', u.origin === new URL(BASE).origin && !m.link.includes('@') && (await guest.req(u.pathname + u.search)).status === 200, m.link);
    const reset = async (f) => { const x = await guest.form('/Account/ResetPassword', f, FORGOT); return x.status + ' ' + await x.text(); };
    let t = await reset({ ...q, token: q.token.slice(0, -6) + 'AAAAAA', password: NEW });
    check('changed link refused', t === '400 link', t);
    t = await reset({ ...q, uid: sql(`select Id from AspNetUsers where Email='${S}'`), password: NEW });
    check('link cannot be used for another account', t === '400 link', t);
    t = await reset({ ...q, password: 'weak' });
    check('weak password refused', t === '400 password', t);
    t = await reset({ ...q, password: NEW });
    check('password changed', t.startsWith('200'), t);
    t = await reset({ ...q, password: PASS + 'x' });
    check('link works only once', t === '400 link', t);
    check('old password stops working, new one works', await login(client(), P, PASS) === 200 && await login(client(), P, NEW) === 302);

    // ---------- caregiver invitation ----------
    const id = sql(`select Id from AspNetUsers where Email='${P}'`);
    sql(`if not exists(select 1 from Families where UserId='${id}') insert Families(Name,CreatedAt,UserId,BillingPaused) values('Mail family',sysutcdatetime(),'${id}',0);
      insert Children(Name,DateOfBirth,Gender,BornEarly,CreatedAt,FamilyId,ClientId,UpdatedAt,ResponsibilityHold)
      select n,'2023-03-01','male',0,sysutcdatetime(),FamilyId,k,sysutcdatetime(),0 from Families cross join (values('Sami Secret','child_d7m1'),('Lana Secret','child_d7m2')) v(n,k) where UserId='${id}'`);
    const p2 = client(); await login(p2, P, NEW);
    const invite = (inv, child) => p2.form('/parent/data/invitation', { json: JSON.stringify({ id: inv, groupId: 'grp_d7m', childId: child, email: C, relationship: 'mother', status: 'pending' }) }, '/Parent/ChildProfile');
    const a = await invite('inv_d7m1', 'child_d7m1'), b = await invite('inv_d7m2', 'child_d7m2');
    const im = await mailTo(C);
    check('invitation email arrives', a.status === 200 && !!im && im.link.endsWith('/Public/CaregiverInvitation?invite=inv_d7m1'), a.status + ' ' + im?.link);
    check('the pictures travel inside the message, with a version in plain words', !!im && im.pictures === 2 && (im.html.match(/cid:rafiq-/g) || []).length === 2 && /text\/plain/i.test(im.full));
    check('two children, one email', b.status === 200 && !(await mailTo(C, 800)), b.status);
    check('names are escaped, only the first name is sent', !!im && im.html.includes('Mail &lt;b&gt;Test') && !im.html.includes('<b>Test') && !im.html.includes('Secret'));
    const inviteHtml = await (await guest.req('/Public/CaregiverInvitation?invite=inv_d7m1')).text();
    check('a visitor sees the invitation from the link', inviteHtml.includes('inv_d7m1'));

    // ---------- confirmed appointment ----------
    const sid = sql(`select Id from AspNetUsers where Email='${S}'`);
    sql(`insert Specialists(Bio,ExperienceYears,Qualification,LicenseNumber,SessionFee,Currency,OffersOnline,OffersInPerson,VerificationStatus,ApprovedAt,UserId,SpecialtyId,ClientId,CreatedAt,ProfileJson,UpdatedAt)
        select top 1 Bio,ExperienceYears,Qualification,'D7M-1',SessionFee,Currency,OffersOnline,OffersInPerson,'approved',sysutcdatetime(),'${sid}',SpecialtyId,'specialist_d7m',sysutcdatetime(),replace(ProfileJson,ClientId,'specialist_d7m'),sysutcdatetime() from Specialists where VerificationStatus='approved';
      insert Bookings(SessionDate,SessionTime,ConsultationType,Status,Reason,Price,CreatedAt,ChildId,UserId,SpecialistId,ClientId,DataJson,UpdatedAt)
        select dateadd(day,6,cast(getdate() as date)),'13:30','online','requested','x',15,sysutcdatetime(),ChildId,'${id}',(select SpecialistId from Specialists where ClientId='specialist_d7m'),'bk_d7m','{}',sysutcdatetime() from Children where ClientId='child_d7m1'`);
    r = await sp.form('/specialist/data/booking', { json: JSON.stringify({ id: 'bk_d7m', status: 'confirmed' }) }, '/Specialist/SpecialistDashboard');
    const bm = await mailTo(P);
    check('confirmation email to the family with the time', r.status === 200 && !!bm && bm.html.includes('1:30 PM') && bm.html.includes('مساءً') && bm.link.endsWith('/Parent/Bookings'), r.status + ' ' + await r.text());

    // ---------- the administrator invites people ----------
    const A = 'd7m_admin@rafiq.test', ad = client();
    await register(ad, A, 'parent'); await mailTo(A);
    sql(`delete AspNetUserRoles where UserId=(select Id from AspNetUsers where Email='${A}'); insert AspNetUserRoles(UserId,RoleId) select u.Id,r.Id from AspNetUsers u, AspNetRoles r where u.Email='${A}' and r.NormalizedName='ADMIN'`);
    const boss = client(), USERS = '/Admin/UsersManagement'; await login(boss, A, PASS);
    const token = async () => (await (await boss.req(USERS)).text()).match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/)[1];
    const ask = async (role, list) => { await boss.req('/Admin/Invite', { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: await token(), role, list }) }); return (await boss.req(USERS)).text(); };
    let page = await ask('parent', `Sara <b>Ali</b>, d7m_i1@rafiq.test\r\nd7m_i2@rafiq.test\r\nD7M_I2@rafiq.test\r\nOmar Saleh <d7m_i3@rafiq.test>\r\n${P}\r\njust a name`);
    const i1 = await mailTo('d7m_i1@rafiq.test'), i2 = await mailTo('d7m_i2@rafiq.test'), i3 = await mailTo('d7m_i3@rafiq.test');
    check('three parents invited at once', !!i1 && !!i2 && !!i3 && [i1, i2, i3].every(m => m.link.endsWith('/Account/Register?role=parent')), i1?.link);
    check('names are used and escaped', i1?.html.includes('Sara') && !i1.html.includes('<b>Ali') && i2?.html.includes('Hello,') && i3?.html.includes('Hello Omar Saleh,'));
    check('the page says who was left out and why', page.includes('3 invitations are on their way') && page.includes(P + ' (already has an account)') && page.includes('just a name (no email)'));
    page = await ask('specialist', 'd7m_i4@rafiq.test');
    const i4 = await mailTo('d7m_i4@rafiq.test');
    check('a specialist gets their own invitation', !!i4 && i4.link.endsWith('/Account/Register?role=specialist') && i4.html.includes('as a specialist'), i4?.link);
    page = await ask('specialist', 'd7m_i4@rafiq.test');
    check('not twice in ten minutes', page.includes('invited a moment ago') && !(await mailTo('d7m_i4@rafiq.test', 800)));
    const picks = new URLSearchParams({ __RequestVerificationToken: await token(), role: 'parent' }); picks.append('pick', "Nour O'Neil, Haddad <d7m_i5@rafiq.test>"); picks.append('pick', 'd7m_i6@rafiq.test');
    await boss.req('/Admin/Invite', { method: 'POST', body: picks });
    const i5 = await mailTo('d7m_i5@rafiq.test'), i6 = await mailTo('d7m_i6@rafiq.test');
    check('the people ticked on the review page are invited', !!i5 && !!i6 && /Hello Nour O(&#x27;|&#39;|')Neil, Haddad,/.test(i5.html), i5?.html.match(/Hello[^<]*/)?.[0]);
    page = await ask('parent', Array.from({ length: 51 }, (_, n) => `d7m_many${n}@rafiq.test`).join('\n'));
    check('more than fifty: nothing is sent', page.includes('Invite up to 50') && !(await mailTo('d7m_many0@rafiq.test', 800)));
    // ---------- the administrator writes to someone ----------
    const post = async (path, f) => { await boss.req(path, { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: await token(), ...f }) }); return (await boss.req('/Admin/UserAccount?id=' + f.id)).text(); };
    page = await post('/Admin/WriteEmail', { id, subject: 'A question', text: 'Hello <b>you</b>\r\nSecond line' });
    const wr = await mailTo(P);
    check('a written email arrives, escaped, with its lines', !!wr && wr.html.includes('Hello &lt;b&gt;you') && wr.html.includes('<br>Second line') && page.includes('Your message was sent to ' + P));
    page = await post('/Admin/SendPasswordLink', { id });
    const pl = await mailTo(P);
    check('the password link arrives and opens', !!pl && pl.link.includes('/Account/ForgotPassword?uid=') && page.includes('The password link was sent to ' + P) && (await guest.req(pl.link.replace(BASE, ''))).status === 200, pl?.link);
    page = await post('/Admin/SendPasswordLink', { id });
    check('one link a minute', page.includes('sent a moment ago') && !(await mailTo(P, 800)));
    // ---------- the administrator cancels a session and answers a question ----------
    await boss.req('/Admin/CancelSession', { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: await token(), id: 'bk_d7m', reason: 'The specialist <b>is ill</b>' }) });
    const cp = await mailTo(P), cs = await mailTo(S);
    check('a cancelled session is told to both, with the reason', !!cp && !!cs && [cp, cs].every(m => m.html.includes('The specialist &lt;b&gt;is ill')) && cp.link.endsWith('/Parent/Bookings') && cs.link.endsWith('/Specialist/SpecialistBookings') && !cp.html.includes('full price'));
    sql(`insert SupportTickets(Category,Subject,Status,CreatedAt,UpdatedAt,UserId,ClientId,Email,Name,RequesterRole) values('other','Mail question','new',getutcdate(),getutcdate(),'${id}','tk_d7m','${P}','Mail','parent')`);
    await boss.req('/Admin/ReplyTicket', { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: await token(), id: 'tk_d7m', text: 'A private answer' }) });
    const rp = await mailTo(P);
    check('a support answer is announced, without its text', !!rp && rp.html.includes('Mail question') && !rp.html.includes('A private answer') && rp.link.includes('/Public/HelpCenter'));
    check('no other emails were sent', mails.length === 0, mails.map(x => x.to).join());
    if (process.env.KEEP_PAGES) for (const [n, x] of Object.entries({ invite: im, welcome: wp, reset: m, booked: bm, cancelled: cp, letter: wr, join: i3 })) require('fs').writeFileSync(process.env.KEEP_PAGES + '/' + n + '.html', x.html);
  } catch (e) { check('finished without an error', false, e.stack); }
  finally { check('test data deleted', sql(CLEAN).endsWith('0')); smtp.close(); }
  console.log(`RESULT ${pass} passed, ${fail} failed`); process.exitCode = fail ? 1 : 0;
})();
