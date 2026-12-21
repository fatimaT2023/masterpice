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
        const cut = body.indexOf('\r\n\r\n'), head = body.slice(0, cut), raw = body.slice(cut + 4);
        const html = /base64/i.test(head.match(/content-transfer-encoding:.*/i)?.[0] || '') ? Buffer.from(raw, 'base64').toString('utf8')
          : Buffer.from(raw.replace(/=\r\n/g, '').replace(/=([0-9A-F]{2})/g, (_, h) => String.fromCharCode(parseInt(h, 16))), 'latin1').toString('utf8');
        mails.push({ to, head, html, link: (html.match(/href="([^"]+)"/) || [])[1]?.replace(/&amp;/g, '&') });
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
const FORGOT = '/public/forgot-password.html', LOGIN = '/public/login.html';
const register = (c, email, role) => c.form('/public/register.html', { FullName: 'Mail <b>Test</b>', Email: email, Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: role, Terms: 'true' }, '/public/register.html');
const login = async (c, email, password) => (await c.form(LOGIN, { Email: email, Password: password }, LOGIN)).status;

(async () => {
  await new Promise(r => smtp.listen(5398, r));
  for (let i = 0; i < 40; i++) { try { await fetch(BASE + LOGIN); break; } catch { await wait(500); } }
  sql(CLEAN);
  try {
    const P = 'd7m_p1@rafiq.test', S = 'd7m_s@rafiq.test', C = 'd7m_c@rafiq.test', p = client(), sp = client(), guest = client();
    check('accounts created', (await register(p, P, 'parent')).status === 302 && (await register(sp, S, 'specialist')).status === 302);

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
    const reset = async (f) => { const x = await guest.form('/public/reset-password', f, FORGOT); return x.status + ' ' + await x.text(); };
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
    const invite = (inv, child) => p2.form('/parent/data/invitation', { json: JSON.stringify({ id: inv, groupId: 'grp_d7m', childId: child, email: C, relationship: 'mother', status: 'pending' }) }, '/parent/child-profile.html');
    const a = await invite('inv_d7m1', 'child_d7m1'), b = await invite('inv_d7m2', 'child_d7m2');
    const im = await mailTo(C);
    check('invitation email arrives', a.status === 200 && !!im && im.link.endsWith('/public/caregiver-invitation.html?invite=inv_d7m1'), a.status + ' ' + im?.link);
    check('two children, one email', b.status === 200 && !(await mailTo(C, 800)), b.status);
    check('names are escaped, only the first name is sent', !!im && im.html.includes('Mail &lt;b&gt;Test') && !im.html.includes('<b>Test') && !im.html.includes('Secret'));
    const inviteHtml = await (await guest.req('/public/caregiver-invitation.html?invite=inv_d7m1')).text();
    check('a visitor sees the invitation from the link', inviteHtml.includes('inv_d7m1'));

    // ---------- confirmed appointment ----------
    const sid = sql(`select Id from AspNetUsers where Email='${S}'`);
    sql(`insert Specialists(Bio,ExperienceYears,Qualification,LicenseNumber,SessionFee,Currency,OffersOnline,OffersInPerson,VerificationStatus,ApprovedAt,UserId,SpecialtyId,ClientId,CreatedAt,ProfileJson,UpdatedAt)
        select top 1 Bio,ExperienceYears,Qualification,'D7M-1',SessionFee,Currency,OffersOnline,OffersInPerson,'approved',sysutcdatetime(),'${sid}',SpecialtyId,'specialist_d7m',sysutcdatetime(),replace(ProfileJson,ClientId,'specialist_d7m'),sysutcdatetime() from Specialists where VerificationStatus='approved';
      insert Bookings(SessionDate,SessionTime,ConsultationType,Status,Reason,Price,CreatedAt,ChildId,UserId,SpecialistId,ClientId,DataJson,UpdatedAt)
        select dateadd(day,6,cast(getdate() as date)),'13:30','online','requested','x',15,sysutcdatetime(),ChildId,'${id}',(select SpecialistId from Specialists where ClientId='specialist_d7m'),'bk_d7m','{}',sysutcdatetime() from Children where ClientId='child_d7m1'`);
    r = await sp.form('/specialist/data/booking', { json: JSON.stringify({ id: 'bk_d7m', status: 'confirmed' }) }, '/specialist/specialist-dashboard.html');
    const bm = await mailTo(P);
    check('confirmation email to the family with the time', r.status === 200 && !!bm && bm.html.includes('1:30 PM') && bm.html.includes('مساءً') && bm.link.endsWith('/parent/bookings.html'), r.status + ' ' + await r.text());
    check('no other emails were sent', mails.length === 0, mails.map(x => x.to).join());
  } catch (e) { check('finished without an error', false, e.stack); }
  finally { check('test data deleted', sql(CLEAN).endsWith('0')); smtp.close(); }
  console.log(`RESULT ${pass} passed, ${fail} failed`); process.exitCode = fail ? 1 : 0;
})();
