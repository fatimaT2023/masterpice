// What an administrator can do with an account: password link, deactivate, reactivate, delete.
// Run from the root of the repository with the site on http://localhost:5391. Uses temporary accounts and removes them.
const { execFileSync } = require('child_process');
const B = 'http://localhost:5391', PASS = 'Day3Test2026', mail = n => `d7u_${n}@rafiq.test`;
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-b', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
let ok = 0, bad = 0;
const check = (name, yes, more = '') => { yes ? ok++ : bad++; console.log(yes ? 'ok  ' : 'FAIL', name, yes ? '' : more); };
const them = `(select Id from AspNetUsers where Email like 'd7u[_]%@rafiq.test')`, homes = `(select FamilyId from Families where UserId in ${them})`;
const clean = () => sql(`delete AdminActions where UserId in ${them} or TargetUserId in ${them}; delete Notifications where UserId in ${them}; delete Subscriptions where FamilyId in ${homes};
  delete Children where FamilyId in ${homes}; delete FamilyMembers where UserId in ${them} or FamilyId in ${homes}; delete Families where UserId in ${them}; delete AspNetUserRoles where UserId in ${them}; delete AspNetUsers where Email like 'd7u[_]%@rafiq.test'`);
const id = n => sql(`select Id from AspNetUsers where Email='${mail(n)}'`);
const status = n => sql(`select Status from AspNetUsers where Email='${mail(n)}'`);

class Person {
  jar = new Map();
  async go(path, body) {
    const r = await fetch(B + path, { method: body ? 'POST' : 'GET', body, redirect: 'manual', headers: { cookie: [...this.jar].map(c => c.join('=')).join('; ') } });
    for (const c of r.headers.getSetCookie()) { const [k, ...v] = c.split(';')[0].split('='); this.jar.set(k, v.join('=')); }
    return { status: r.status, to: r.headers.get('location') || '', text: await r.text() };
  }
  async send(from, path, fields) {
    const page = await this.go(from), f = new FormData();
    f.set('__RequestVerificationToken', (page.text.match(/"token":"([^"]+)"/) || page.text.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/))[1]);
    for (const [k, v] of Object.entries(fields)) f.set(k, v);
    return this.go(path, f);
  }
  join(n) { return this.send('/Account/Register', '/Account/Register', { FullName: 'Accounts ' + n, Email: mail(n), Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: 'parent', Terms: 'true' }); }
  enter(n) { return this.send('/Account/Login', '/Account/Login', { Email: mail(n), Password: PASS }); }
}

(async () => {
  clean();
  try {
    for (const n of ['admin', 'empty', 'family']) await new Person().join(n);
    sql(`delete AspNetUserRoles where UserId='${id('admin')}'; insert AspNetUserRoles(UserId,RoleId) select '${id('admin')}',Id from AspNetRoles where NormalizedName='ADMIN'`);
    if (!sql(`select FamilyId from Families where UserId='${id('family')}'`)) sql(`insert Families(Name,UserId,CreatedAt) values('Accounts family','${id('family')}',getutcdate())`);
    sql(`insert Children(ClientId,Name,DateOfBirth,Gender,FamilyId,BornEarly,ResponsibilityHold,CreatedAt,UpdatedAt) select 'child_d7u','Kid','2022-01-01','male',FamilyId,0,0,getutcdate(),getutcdate() from Families where UserId='${id('family')}'`);
    const ad = new Person(); await ad.enter('admin');
    const list = '/Admin/UsersManagement', E = id('empty'), F = id('family');
    let p = await ad.go(list);
    check('every account has its menu', p.text.includes(`popovertarget="do-${E}"`) && p.text.includes(`id="do-${E}"`));

    let r = await ad.send(list, '/Admin/SendPasswordLink', { id: E });
    p = await ad.go('/Admin/UserAccount?id=' + E);
    check('password link: the page says what happened', r.status === 302 && /password link was sent|email was not sent/.test(p.text), p.status);
    r = await ad.send(list, '/Admin/SendPasswordLink', { id: id('admin') });
    check('no password link for an administrator', (await ad.go(list)).text.includes('Administrator accounts cannot'));

    await ad.send(list, '/Admin/WriteEmail', { id: E, subject: '', text: 'Hello there' });
    check('an email needs a subject', (await ad.go(list)).text.includes('Write a subject'));
    await ad.send(list, '/Admin/WriteEmail', { id: E, subject: 'About you', text: 'Hello there' });
    p = await ad.go('/Admin/UserAccount?id=' + E);
    check('a message that could not leave is not lost', p.text.includes('email was not sent') && p.text.includes('value="About you"') || !p.text.includes('name="subject"'));

    await ad.send(list, '/Admin/SetAccount', { id: E, status: 'inactive', reason: 'no' });
    check('deactivating needs a reason', status('empty') === 'active');
    await ad.send(list, '/Admin/SetAccount', { id: E, status: 'inactive', reason: 'Asked us to stop' });
    check('deactivated', status('empty') === 'inactive');
    const out = new Person(); await out.enter('empty');
    check('a deactivated person cannot enter', !(await out.go('/Parent/ParentDashboard')).text.includes('Accounts empty') && (await out.go('/Parent/ParentDashboard')).status === 302);
    await ad.send(list, '/Admin/SetAccount', { id: E, status: 'active', reason: 'Came back to us' });
    check('reactivated', status('empty') === 'active');

    p = await ad.go('/Admin/UserAccount?id=' + F + '&open=delete');
    check('an account with a child shows why it stays', p.text.includes('children&#x27;s records') && !p.text.includes('action="/Admin/DeleteAccount"'));
    await ad.send(list, '/Admin/DeleteAccount', { id: F, email: mail('family'), reason: 'Trying anyway' });
    check('and the server refuses too', id('family') === F && sql(`select count(*) from Children where ClientId='child_d7u'`) === '1');

    p = await ad.go('/Admin/UserAccount?id=' + E + '&open=delete');
    check('an empty account can be deleted', p.text.includes('action="/Admin/DeleteAccount"'));
    await ad.send(list, '/Admin/DeleteAccount', { id: E, email: 'other@rafiq.test', reason: 'A test account' });
    check('the wrong email deletes nothing', id('empty') === E);
    await ad.send(list, '/Admin/DeleteAccount', { id: id('admin'), email: mail('admin'), reason: 'A test account' });
    check('an administrator cannot be deleted here', !!id('admin'));
    const pa = new Person(); await pa.enter('family');
    await pa.send('/Parent/HelpCenter', '/Admin/DeleteAccount', { id: E, email: mail('empty'), reason: 'Not an admin' });
    check('a parent cannot delete anyone', id('empty') === E);
    r = await ad.send(list, '/Admin/DeleteAccount', { id: E, email: mail('empty'), reason: 'A test account' });
    check('deleted, and back to the list', id('empty') === '' && r.to.includes('UsersManagement'), r.to);
    check('the log keeps the decision', sql(`select count(*) from AdminActions where ActionType='account-deleted' and UserId='${id('admin')}'`) === '1');
    await new Person().join('empty');
    check('the same email can sign up again', !!id('empty'));
  } catch (e) { bad++; console.log('FAIL', e); }
  finally { clean(); console.log(`${ok} passed, ${bad} failed; left ${sql(`select count(*) from AspNetUsers where Email like 'd7u[_]%'`)}`); }
})();
