// The specialist's tear-off calendar: the months, the days and the private notes pinned on them.
// Run from the root of the repository with the site on http://localhost:5391. Uses two temporary specialists and removes them.  KEEP=1 leaves them for looking at the page.
const { execFileSync } = require('child_process');
const B = 'http://localhost:5391', PASS = 'Day3Test2026', mail = n => `d7z_${n}@rafiq.test`, S = '/Specialist/Schedule';
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-b', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
let ok = 0, bad = 0; const check = (name, yes, more = '') => { yes ? ok++ : bad++; console.log(yes ? 'ok  ' : 'FAIL', name, yes ? '' : more); };
const them = `(select Id from AspNetUsers where Email like 'd7z[_]%@rafiq.test')`;
const clean = () => sql(`delete AdminActions where UserId in ${them} or TargetUserId in ${them}; delete Notifications where UserId in ${them}; delete SpecialistAvailabilities where SpecialistId in (select SpecialistId from Specialists where UserId in ${them});
  delete Specialists where UserId in ${them}; delete AspNetUserRoles where UserId in ${them}; delete AspNetUsers where Email like 'd7z[_]%@rafiq.test'`);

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
    for (const [k, v] of Object.entries(fields)) f.set(k, v); return this.go(path, f);
  }
}
const now = new Date(), two = n => String(n).padStart(2, '0'), key = d => d.getFullYear() + '-' + two(d.getMonth() + 1), month = key(now), day = month + '-15', next = key(new Date(now.getFullYear(), now.getMonth() + 1, 1));
const sheet = html => html.match(/tc-first[\s\S]*?class="tc-stub"/)?.[0] || '';

(async () => {
  clean(); const a = new Person(), b = new Person();
  try {
    for (const [p, n] of [[a, 'one'], [b, 'two']]) {
      await p.send('/Account/Register', '/Account/Register', { FullName: 'Calendar ' + n, Email: mail(n), Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: 'specialist', Terms: 'true' });
      sql(`insert Specialists(ClientId,UserId,SpecialtyId,Currency,VerificationStatus,SessionFee,ExperienceYears,OffersOnline,OffersInPerson,CreatedAt,UpdatedAt) select 'd7z_${n}',Id,(select min(SpecialtyId) from Specialties),'JOD','approved',20,3,1,0,getutcdate(),getutcdate() from AspNetUsers where Email='${mail(n)}'`);
    }
    const save = (p, fields) => p.send(S + '?day=' + day + '&pin=true', '/Specialist/SaveDayNote', { day, colour: 'mint', ...fields });
    let r = await a.go(S); check('the month opens', r.status === 200 && r.text.includes('data-calendar') && sheet(r.text).includes(`data-open="${month}-01"`), r.status + r.to);
    check('the next month waits under it', r.text.split('tc-under')[1].split('tc-first')[0].includes(`data-open="${next}-01"`));
    check('today is marked once', (sheet(r.text).match(/is-today/g) || []).length === 1);
    r = await a.go(S + '?week=' + day); check('the week is still there', r.text.includes('sd-week') && !r.text.includes('data-calendar'));
    r = await a.go(S + '?month=2027-02'); check('February has 28 days', (sheet(r.text).match(/data-open=/g) || []).length === 28);
    for (const q of ['month=abc', 'month=9999-12', 'month=0001-01', 'day=2026-02-31', 'day=<b>']) { r = await a.go(S + '?' + q); check('a wrong address opens this month: ' + q, r.status === 200 && sheet(r.text).includes(`data-open="${month}-01"`), r.status); }
    r = await a.go(S + '?part=true&month=' + next); check('only the calendar for the open page', r.status === 200 && !r.text.includes('<html') && sheet(r.text).includes(`data-open="${next}-01"`));
    r = await a.go(S + '?day=' + day); check('a free day offers a note', r.text.includes('tc-ghost') && !r.text.includes('tc-form'));

    r = await save(a, { text: '  Call <b>Omar</b> & bring cards ' }); check('a note is saved', r.status === 302 && r.to.includes('month=' + month), r.status + r.to);
    r = await a.go(S + '?month=' + month); check('it is on the sheet and beside it, written safely', r.text.includes('Call &lt;b&gt;Omar&lt;/b&gt; &amp; bring cards') && !r.text.includes('<b>Omar') && r.text.includes('data-paper="mint"'));
    r = await b.go(S + '?day=' + day); check('another specialist does not see it', !r.text.includes('Omar'));
    await save(b, { text: 'mine' }); check('each has their own note', sql(`select count(*) from SpecialistDayNotes where Day='${day}' and SpecialistId in (select SpecialistId from Specialists where UserId in ${them})`) === '2');
    r = await save(a, { text: 'x'.repeat(85), part: 'true' }); check('too long is refused', r.status === 400, r.status);
    r = await save(a, { text: 'Second text', colour: 'black', part: 'true' }); check('changed in place, unknown colour becomes yellow', r.status === 200 && r.text.includes('Second text') && r.text.includes('data-paper="lemon"') && !r.text.includes('<html'));
    r = await save(a, { day: '2026-13-01', text: 'x', part: 'true' }); check('a wrong day is refused', r.status === 400, r.status);
    { const f = new FormData(); f.set('day', day); f.set('text', 'no token'); r = await a.go('/Specialist/SaveDayNote', f); check('refused without the form token', r.status === 400, r.status); }
    r = await new Person().go(S); check('a visitor must log in', r.status === 302 && r.to.includes('Login'));
    r = await save(a, { text: 'Second text', remove: 'true', part: 'true' }); check('a note is taken away', r.status === 200 && !r.text.includes('Second text'));
    if (process.env.KEEP) for (const [d, t, c] of [['04', 'Bring the picture cards', 'peach'], ['15', 'اتصال مع الروضة', 'mint'], ['22', 'Team meeting 9:00', 'sky']]) await a.send(S + '?day=' + day + '&pin=true', '/Specialist/SaveDayNote', { day: month + '-' + d, text: t, colour: c });
  } finally { if (!process.env.KEEP) { clean(); check('nothing is left behind', sql(`select count(*) from AspNetUsers where Email like 'd7z[_]%'`) === '0'); } }
  console.log(`${ok} passed, ${bad} failed`); process.exitCode = bad ? 1 : 0;
})();
