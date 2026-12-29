// The Excel file of people to invite: it is read, checked and shown, and nothing is sent before the administrator says so.
// Run from the root of the repository with the site on http://localhost:5391. Uses temporary accounts and removes them.
const { execFileSync } = require('child_process');
const B = process.argv[2] || 'http://localhost:5391', PASS = 'Day3Test2026', mail = n => `d7x_${n}@rafiq.test`;
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-b', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
let ok = 0, bad = 0;
const check = (name, yes, more = '') => { yes ? ok++ : bad++; console.log(yes ? 'ok  ' : 'FAIL', name, yes ? '' : more); };
const them = `(select Id from AspNetUsers where Email like 'd7x[_]%@rafiq.test')`, homes = `(select FamilyId from Families where UserId in ${them})`;
const clean = () => sql(`delete AdminActions where UserId in ${them} or TargetUserId in ${them}; delete Notifications where UserId in ${them}; delete Subscriptions where FamilyId in ${homes};
  delete Children where FamilyId in ${homes}; delete FamilyMembers where UserId in ${them} or FamilyId in ${homes}; delete Families where UserId in ${them}; delete AspNetUserRoles where UserId in ${them}; delete AspNetUsers where Email like 'd7x[_]%@rafiq.test'`);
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
  join(n) { return this.send('/Account/Register', '/Account/Register', { FullName: 'Sheets ' + n, Email: mail(n), Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: 'parent', Terms: 'true' }); }
  enter(n) { return this.send('/Account/Login', '/Account/Login', { Email: mail(n), Password: PASS }); }
}

const zlib = require('zlib'), fs = require('fs');
// A zip of text parts, the shape of an .xlsx file.
function zip(parts) {
  const body = [], list = []; let at = 0;
  for (const [name, text] of Object.entries(parts)) {
    const n = Buffer.from(name), raw = Buffer.from(text), data = zlib.deflateRawSync(raw), h = Buffer.alloc(30), c = Buffer.alloc(46), crc = zlib.crc32(raw);
    h.writeUInt32LE(0x04034b50); h.writeUInt16LE(20, 4); h.writeUInt16LE(8, 8); h.writeUInt32LE(crc, 14); h.writeUInt32LE(data.length, 18); h.writeUInt32LE(raw.length, 22); h.writeUInt16LE(n.length, 26);
    c.writeUInt32LE(0x02014b50); c.writeUInt16LE(20, 4); c.writeUInt16LE(20, 6); c.writeUInt16LE(8, 10); c.writeUInt32LE(crc, 16); c.writeUInt32LE(data.length, 20); c.writeUInt32LE(raw.length, 24); c.writeUInt16LE(n.length, 28); c.writeUInt32LE(at, 42);
    body.push(h, n, data); list.push(c, n); at += 30 + n.length + data.length;
  }
  const dir = Buffer.concat(list), end = Buffer.alloc(22), count = Object.keys(parts).length; end.writeUInt32LE(0x06054b50); end.writeUInt16LE(count, 8); end.writeUInt16LE(count, 10); end.writeUInt32LE(dir.length, 12); end.writeUInt32LE(at, 16);
  return Buffer.concat([...body, dir, end]);
}
const esc = s => String(s).replace(/[&<>]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;' })[c]);
const book = (sheet, more = {}) => zip({ 'xl/workbook.xml': '<workbook xmlns="m" xmlns:r="r"><sheets><sheet name="A" sheetId="1" r:id="rId7"/></sheets></workbook>', 'xl/_rels/workbook.xml.rels': '<Relationships><Relationship Id="rId7" Target="worksheets/people.xml"/></Relationships>', 'xl/worksheets/people.xml': sheet, ...more });
const sheet = rows => '<worksheet><sheetData>' + rows.map((r, i) => '<row r="' + (i + 1) + '">' + r.map((v, j) => v === '' ? '' : '<c r="' + 'ABCDEF'[j] + (i + 1) + '" t="inlineStr"><is><t>' + esc(v) + '</t></is></c>').join('') + '</row>').join('') + '</sheetData></worksheet>';
const plain = s => s.replace(/&#x([0-9A-F]+);/gi, (_, h) => String.fromCodePoint(parseInt(h, 16))).replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&amp;/g, '&');

(async () => {
  clean();
  try {
    await new Person().join('admin'); await new Person().join('family');
    sql(`delete AspNetUserRoles where UserId='${id('admin')}'; insert AspNetUserRoles(UserId,RoleId) select '${id('admin')}',Id from AspNetRoles where NormalizedName='ADMIN'`);
    const ad = new Person(); await ad.enter('admin'); const users = '/Admin/UsersManagement';
    const up = async (data, fields = {}, name = 'people.xlsx') => {
      const r = await ad.send(users, '/Admin/InviteReview', { role: 'parent', ...(data ? { file: new File([data], name) } : {}), ...fields });
      const said = r.status === 302 ? (await ad.go(users)).text : r.text;
      return { status: r.status, text: plain(said), picks: [...r.text.matchAll(/name="pick" value="([^"]*)"( checked)?/g)].map(m => (m[2] ? '+' : '-') + plain(m[1])), stopped: plain(r.text.split('id="adStopped"')[1] || '') };
    };
    let r = await up(book(sheet([['قائمة أهالي الروضة'], ['رقم', 'اسم الطفل', 'اسم ولي الأمر', 'البريد'], ['1', 'عمر', 'أحمد علي', mail('ahmad')], ['2', 'لمى', 'منى صالح', mail('mona')], ['3', 'آدم', 'سامي نور', 'sami@'], ['4', 'زين', 'هدى', ''], ['5', 'يارا', 'رنا', mail('ahmad').toUpperCase()], ['6', 'تالا', 'عائلة', mail('family')], ['7', 'س', 'خطأ', 'x@nodot']])));
    check('the parents are found, with their own names and not the children', r.status === 200 && r.picks.join() === '+أحمد علي <' + mail('ahmad') + '>,+منى صالح <' + mail('mona') + '>', r.status + ' ' + r.picks);
    check('the others are listed with the reason', r.stopped.includes('>sami@<') && r.stopped.includes('هدى') && !r.stopped.includes('زين') && r.stopped.includes('not a valid email') && r.stopped.includes('no email') && r.stopped.includes('already has an account') && r.stopped.includes('x@nodot') && r.stopped.includes('Will not be invited: 4'), r.stopped.slice(0, 300));
    check('nothing was sent or written down', sql(`select count(*) from AdminActions where UserId='${id('admin')}'`) === '0');
    r = await up(book(sheet([[mail('a'), 'Rami'], [mail('b')]])));
    check('no titles are needed', r.picks.join() === '+Rami <' + mail('a') + '>,+' + mail('b'), r.picks.join());
    r = await up(book('<worksheet><sheetData><row><c t="s"><v>0</v></c><c t="s"><v>1</v></c></row></sheetData></worksheet>', { 'xl/sharedStrings.xml': '<sst><si><r><t>Hala </t></r><r><t>&lt;img src=x&gt;</t></r></si><si><t> ' + mail('c') + ' </t></si></sst>' }));
    check('text kept apart and in pieces is read, and escaped', r.status === 200 && r.picks.length === 1 && r.picks[0].includes(mail('c')) && !r.text.includes('<strong data-user-content dir="auto"><img'), r.picks.join());
    r = await up(null, { list: 'Lara <' + mail('l') + '>' });
    check('typed emails are reviewed too', r.picks.join() === '+Lara <' + mail('l') + '>', r.picks.join());
    r = await up(book(sheet([[mail('a')]])), { list: mail('l'), role: 'specialist' });
    check('file and typed emails together, for specialists', r.picks.length === 2 && r.text.includes('Invite specialists') && r.text.includes('name="role" value="specialist"'));
    sql(`insert AdminActions(ActionType,Reason,UserId,CreatedAt) values('parent-invited','${mail('old')}','${id('admin')}',dateadd(day,-3,getutcdate()))`);
    r = await up(null, { list: mail('old') + '\n' + mail('new') });
    check('someone invited before starts without a tick', r.picks.join() === '-' + mail('old') + ',+' + mail('new') && r.text.includes('Invited before'), r.picks.join());
    r = await up(book(sheet(Array.from({ length: 60 }, (_, i) => ['P' + i, mail('m' + i)]))));
    check('fifty at a time, the rest is announced', r.picks.length === 50 && r.text.includes('10 more are left'), r.picks.length);
    const wrong = async (name, data, words, file) => { const w = await up(data, {}, file); check(name, w.status === 302 && w.text.includes(words), w.status); };
    await wrong('more than 500 rows', book(sheet(Array.from({ length: 501 }, (_, i) => [mail('m' + i)]))), 'more than 500 rows');
    await wrong('a file that is not Excel', Buffer.from('hello'), 'could not be read');
    await wrong('a zip that is not Excel', zip({ 'a.txt': 'x' }), 'could not be read');
    await wrong('a file that unpacks to something huge', book('<worksheet>' + ' '.repeat(21 * 1024 * 1024) + '</worksheet>'), 'could not be read');
    await wrong('XML entities are refused', book('<!DOCTYPE x [<!ENTITY e SYSTEM "file:///c:/windows/win.ini">]><worksheet><sheetData><row><c t="inlineStr"><is><t>&e;</t></is></c></row></sheetData></worksheet>'), 'could not be read');
    await wrong('bigger than 2 MB', require('crypto').randomBytes(2100000), 'too big');
    await wrong('a file without emails', book(sheet([['Name', 'Email']])), 'No email was found');
    await wrong('nothing chosen', null, 'Choose an Excel file');
    const jar = [...ad.jar].map(c => c.join('=')).join('; '), t = await fetch(B + '/Admin/InviteTemplate', { headers: { cookie: jar } }), bytes = Buffer.from(await t.arrayBuffer());
    if (process.env.KEEP) fs.writeFileSync(process.env.KEEP, bytes);
    check('the template downloads and is read back', t.status === 200 && /rafiq-invitations\.xlsx/.test(t.headers.get('content-disposition')) && (await up(bytes)).text.includes('No email was found'));
    if (process.env.REAL) { r = await up(fs.readFileSync(process.env.REAL)); check('a file saved by Excel itself', r.picks.join() === '+Ahmad Ali <' + mail('ahmad') + '>,+Mona Saleh <' + mail('mona') + '>', r.status + ' ' + r.picks); }
    const pa = new Person(); await pa.enter('family'); const no = await pa.go('/Admin/InviteReview', new FormData());
    check('only an administrator can do this', no.status === 302 && no.to.includes('AccessDenied'));
  } catch (e) { check('finished without an error', false, e.stack); } finally { clean(); }
  console.log(ok + ' passed, ' + bad + ' failed'); process.exit(bad ? 1 : 0);
})();
