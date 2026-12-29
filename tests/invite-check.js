// The invitation page: a mother invites the father to two of her three children, and he answers from the link.
//   Start the site on http://localhost:5391 with Email__Address= (nothing is sent), then: node tests/invite-check.js
// Uses its own accounts (d7v_*@rafiq.test) and deletes them. "keep" leaves them with a waiting invitation, "clean" only deletes.
const { execFileSync } = require('child_process'), fs = require('fs');
const BASE = 'http://localhost:5391', PASS = 'Day3Test2026', mode = process.argv[2];
let pass = 0, fail = 0;
const check = (n, ok, x = '') => { ok ? pass++ : fail++; console.log((ok ? 'PASS ' : 'FAIL ') + n + (ok ? '' : '  ' + x)); };
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
const CLEAN = `declare @u table(Id nvarchar(450)); insert @u select Id from AspNetUsers where Email like 'd7v[_]%@rafiq.test';
declare @f table(Id int); insert @f select FamilyId from Families where UserId in (select Id from @u);
delete FamilyInvitations where FamilyId in (select Id from @f); delete Notifications where UserId in (select Id from @u); delete Children where FamilyId in (select Id from @f);
delete Subscriptions where FamilyId in (select Id from @f); delete FamilyMembers where UserId in (select Id from @u) or FamilyId in (select Id from @f); delete Families where FamilyId in (select Id from @f);
delete AspNetUserRoles where UserId in (select Id from @u); delete AspNetUsers where Id in (select Id from @u); select count(*) from AspNetUsers where Email like 'd7v[_]%'`;
function client() {
  const jar = {};
  const req = async (path, opt = {}) => {
    const r = await fetch(BASE + path, { ...opt, redirect: 'manual', headers: { cookie: Object.entries(jar).map(([k, v]) => k + '=' + v).join('; ') } });
    for (const c of r.headers.getSetCookie()) { const [kv] = c.split(';'), i = kv.indexOf('='); jar[kv.slice(0, i)] = kv.slice(i + 1); }
    return r;
  };
  const text = async p => (await req(p)).text();
  const form = async (path, f, from) => req(path, { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: (await text(from)).match(/"token":"([^"]+)"/)?.[1], ...f }) });
  return { jar, req, text, form };
}
const LINK = '/Public/CaregiverInvitation?invite=inv_d7v1', M = 'd7v_mother@rafiq.test', F = 'd7v_father@rafiq.test', O = 'd7v_other@rafiq.test';
const join = async (email, name) => { const c = client(); await c.form('/Account/Register', { FullName: name, Email: email, Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: 'parent', Terms: 'true' }, '/Account/Register'); return c; };
const status = k => sql(`select Status from FamilyInvitations where Token='inv_d7v${k}'`);
const answer = (c, accept) => c.form('/Public/AnswerInvitation', { invite: 'inv_d7v1', accept }, LINK);
(async () => {
  sql(CLEAN); if (mode === 'clean') return console.log('cleaned');
  try {
    const [mother, father, other] = await Promise.all([join(M, 'Mona Test'), join(F, 'Fadi Test'), join(O, 'Omar Test')]), guest = client();
    sql(`declare @m nvarchar(450)=(select Id from AspNetUsers where Email='${M}'); if not exists(select 1 from Families where UserId=@m) insert Families(Name,CreatedAt,UserId,BillingPaused) values('Mona family',sysutcdatetime(),@m,0);
      insert Children(Name,DateOfBirth,Gender,BornEarly,CreatedAt,FamilyId,ClientId,UpdatedAt,ResponsibilityHold) select n,'2023-03-01',g,0,sysutcdatetime(),FamilyId,k,sysutcdatetime(),0 from Families cross join (values('Sami','male','child_d7v1'),('Lana','female','child_d7v2'),('Rami','male','child_d7v3')) v(n,g,k) where UserId=@m`);
    for (const n of [1, 2]) { const r = await mother.form('/parent/data/invitation', { json: JSON.stringify({ id: 'inv_d7v' + n, groupId: 'grp_d7v', childId: 'child_d7v' + n, email: F, relationship: 'father', status: 'pending' }) }, '/Parent/ChildProfile'); if (r.status !== 200) check('invited', false, await r.text()); }
    if (mode === 'keep') { fs.writeFileSync(process.argv[3], JSON.stringify({ mother: mother.jar, father: father.jar, other: other.jar })); return console.log('kept'); }

    const body = async c => { const t = await c.text(LINK); return t.slice(t.indexOf('<main')); };
    let p = await body(guest);
    check('a visitor sees who invites, both children, and the way in', ['Mona Test', 'Sami', 'Lana', 'I have an account', 'Create an account', F].every(x => p.includes(x)) && !p.includes('Rami') && !p.includes('AnswerInvitation'));
    p = await body(other);
    check('another account is told to change account', p.includes('Another account is open') && p.includes(O) && !p.includes('AnswerInvitation'));
    p = await body(mother);
    check('the mother sees that it is for her guest', p.includes('the page your guest sees') && !p.includes('AnswerInvitation') && !p.includes('SwitchForInvitation'));
    await answer(other, true); await answer(mother, true);
    check('neither of them can accept it', status(1) === 'pending' && status(2) === 'pending');
    check('answering needs an account', (await answer(guest, true)).status === 302 && status(1) === 'pending');
    check('answering needs the form of the page', (await father.req('/Public/AnswerInvitation', { method: 'POST', body: new URLSearchParams({ invite: 'inv_d7v1', accept: true }) })).status === 400 && status(1) === 'pending');

    let r = await other.form('/Public/SwitchForInvitation', { invite: 'inv_d7v1', register: false }, LINK), to = r.headers.get('location');
    check('changing account opens the login, then comes back', to.startsWith('/Account/Login?returnUrl=') && decodeURIComponent(to).endsWith(LINK) && (await body(other)).includes('I have an account'), to);
    r = await other.form('/Account/Login', { Email: F, Password: PASS, ReturnUrl: LINK }, to);
    check('after the login the invitation is open again', r.headers.get('location') === LINK && (await body(other)).includes('AnswerInvitation'), r.headers.get('location'));
    check('and the way to a new account keeps the invitation', (await other.form('/Public/SwitchForInvitation', { invite: 'inv_d7v1', register: true }, LINK)).headers.get('location') === '/Account/Register?role=parent&invite=inv_d7v1');

    check('the father can answer', (await body(father)).includes('Accept the invitation'));
    r = await answer(father, true);
    check('one answer accepts both children', status(1) === 'accepted' && status(2) === 'accepted' && r.headers.get('location') === '/Parent/InvitedChild?invite=inv_d7v1', r.headers.get('location'));
    check('he becomes a caregiver once', sql(`select count(*) from FamilyMembers m join AspNetUsers u on u.Id=m.UserId join Families f on f.FamilyId=m.FamilyId where u.Email='${F}' and f.UserId<>u.Id and m.MemberRole='caregiver'`) === '1');
    p = await father.text('/Parent/ParentDashboard');
    check('he has the two children, not the third', p.includes('child_d7v1') && p.includes('child_d7v2') && !p.includes('child_d7v3'));
    p = await body(father); check('the link now opens the child', p.includes('/Parent/InvitedChild?invite=inv_d7v1') && !p.includes('AnswerInvitation'));
    p = await body(guest); check('a visitor no longer sees names after the answer', !p.includes('Sami') && !p.includes(F));

    const set = (s, extra = '') => sql(`update FamilyInvitations set Status='${s}',AcceptedUserId=null${extra} where GroupId='grp_d7v'`);
    set('pending'); await answer(father, false); check('declining', status(1) === 'declined' && status(2) === 'declined' && (await body(father)).includes('Invitation declined'));
    set('cancelled'); check('cancelled', (await body(father)).includes('was cancelled'));
    set('pending', ",ExpiresAt=dateadd(day,-1,getutcdate())"); p = await body(father); await answer(father, true);
    check('expired, and cannot be accepted', p.includes('has expired') && status(1) === 'pending');
    check('an unknown link', (await guest.text('/Public/CaregiverInvitation?invite=nothing')).includes('could not find this invitation') && (await guest.req('/Public/CaregiverInvitation')).status === 200);
  } catch (e) { check('finished without an error', false, e.stack); }
  if (mode !== 'keep') check('test accounts deleted', sql(CLEAN) === '0');
  console.log(`\n${pass} passed, ${fail} failed`); process.exitCode = fail ? 1 : 0;
})();
