// Nobody chooses a role to log in: the server reads it from the account. Every page and action of a workspace answers its own role only.
// Run from the root of the repository with the site on http://localhost:5391. Uses temporary accounts and removes them.
const { execFileSync } = require('child_process');
const B = 'http://localhost:5391', PASS = 'Day3Test2026', mail = n => `d7l_${n}@rafiq.test`;
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-b', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
let ok = 0, bad = 0;
const check = (name, yes, more = '') => { yes ? ok++ : bad++; console.log(yes ? 'ok  ' : 'FAIL', name, yes ? '' : more); };
const them = `(select Id from AspNetUsers where Email like 'd7l[_]%@rafiq.test')`, homes = `(select FamilyId from Families where UserId in ${them})`;
const clean = () => sql(`delete AdminActions where UserId in ${them} or TargetUserId in ${them}; delete Notifications where UserId in ${them}; delete Subscriptions where FamilyId in ${homes};
  delete Children where FamilyId in ${homes}; delete FamilyMembers where UserId in ${them} or FamilyId in ${homes}; delete Families where UserId in ${them}; delete Specialists where UserId in ${them}; delete AspNetUserRoles where UserId in ${them}; delete AspNetUsers where Email like 'd7l[_]%@rafiq.test'`);
const id = n => sql(`select Id from AspNetUsers where Email='${mail(n)}'`);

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
  join(n, role) { return this.send('/Account/Register', '/Account/Register', { FullName: 'Roles ' + n, Email: mail(n), Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: role, Terms: 'true' }); }
  enter(n) { return this.send('/Account/Login', '/Account/Login', { Email: mail(n), Password: PASS }); }
}

const fs = require('fs'), path = require('path');
// The pages (GET) and the actions (POST) written in a controller file.
function actions(name) {
  const code = fs.readFileSync(path.join(__dirname, '../MasterpieceMVC/Controllers/' + name + 'Controller.cs'), 'utf8'), found = [];
  for (const m of code.matchAll(/((?:^\s*\[[^\n]*\r?\n)*)^\s*public (?:async )?(?:Task<IActionResult>|IActionResult) (\w+)\(/gm)) found.push({ url: '/' + name + '/' + (m[1].match(/ActionName\((?:"|nameof\()(\w+)/)?.[1] || m[2]), post: m[1].includes('HttpPost') });
  return found;
}
const HOME = { parent: '/Parent/ParentDashboard', specialist: '/Specialist/SpecialistDashboard', admin: '/Admin/AdminDashboard' };

(async () => {
  clean();
  try {
    await new Person().join('parent', 'parent'); await new Person().join('specialist', 'specialist'); await new Person().join('admin', 'parent');
    sql(`delete AspNetUserRoles where UserId='${id('admin')}'; insert AspNetUserRoles(UserId,RoleId) select '${id('admin')}',Id from AspNetRoles where NormalizedName='ADMIN'`);
    const page = await new Person().go('/Account/Login');
    check('the login page asks for an email and a password only', page.status === 200 && !page.text.includes('data-role=') && !/name="Role"/i.test(page.text) && page.text.includes('name="Email"'));
    const people = { visitor: new Person() };
    for (const role of ['parent', 'specialist', 'admin']) {
      const p = people[role] = new Person(), r = await p.enter(role);
      check(role + ': login opens the right workspace', r.status === 302 && r.to === HOME[role], r.to);
      const other = role === 'admin' ? '/Parent/Settings' : '/Admin/UsersManagement', q = new Person(), s = await q.send('/Account/Login', '/Account/Login', { Email: mail(role), Password: PASS, ReturnUrl: other, Role: 'admin' });
      check(role + ': a sent role or a page of another role changes nothing', s.to === HOME[role], s.to);
    }
    const shut = r => r.status === 302 && /\/Account\/(Login|AccessDenied)/.test(r.to);
    for (const [name, own] of [['Parent', 'parent'], ['Specialist', 'specialist'], ['Admin', 'admin']]) {
      const list = actions(name);
      for (const [who, p] of Object.entries(people)) {
        if (who === own) { const r = await p.go(own === 'specialist' ? '/Specialist/SpecialistOnboarding' : HOME[own]); check(name + ': its own role enters', r.status === 200, r.status + ' ' + r.to); continue; }
        const open = (await Promise.all(list.map(async a => { const r = await p.go(a.url, a.post ? new FormData() : undefined); return shut(r) ? '' : a.url + ' ' + r.status; }))).filter(Boolean);
        check(name + ': closed to the ' + who + ' (' + list.length + ' pages and actions)', list.length > 20 && !open.length, open.join(', '));
      }
    }
    for (const who of ['visitor', 'parent', 'specialist']) { const r = await people[who].go('/support/tickets?admin=true'); check('support requests of others are closed to the ' + who, r.status === 401 || r.status === 403, r.status); }
    const lost = await people.parent.go('/Account/AccessDenied'); check('a wrong page leads back to the own workspace', lost.to === HOME.parent, lost.to);
  } finally { clean(); }
  console.log(ok + ' passed, ' + bad + ' failed'); process.exit(bad ? 1 : 0);
})();
