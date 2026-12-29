// Checks the monthly transfer to specialists (PayoutService) and the messages with the RAFIQ team (TeamTalkService) without the internet:
// this file stands in for PayPal, and starts its own copy of the site on port 5394. Build first (dotnet build -c Release), then:
// node tests/payouts-check.js            ("keep" leaves the test people and statements, "clean" removes them)
// Needs Node 18+, sqlcmd and the local RafiqDB. Uses temporary d7y_*@rafiq.test accounts and deletes everything it created.
const { execFileSync, spawn } = require('child_process'), http = require('http'), path = require('path');
const BASE = 'http://localhost:5394', GATE = 'http://localhost:5397', PASS = 'Day3Test2026', wait = ms => new Promise(r => setTimeout(r, ms));
let pass = 0, fail = 0;
const check = (name, ok, extra = '') => { ok ? pass++ : fail++; console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + String(extra).slice(0, 400))); };
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-b', '-h', '-1', '-W', '-f', '65001', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
const count = q => +sql('select count(*) from ' + q);
const CLEAN = `declare @u table(Id nvarchar(450)); insert @u select Id from AspNetUsers where Email like 'd7y[_]%@rafiq.test';
declare @s table(Id int); insert @s select SpecialistId from Specialists where UserId in (select Id from @u);
delete TeamMessages where SpecialistId in (select Id from @s) or UserId in (select Id from @u);
delete AdminActions where UserId in (select Id from @u) or TargetUserId in (select Id from @u);
delete Payments where UserId in (select Id from @u);
delete PayoutStatements where SpecialistId in (select Id from @s);
delete Notifications where UserId in (select Id from @u);
delete Bookings where UserId in (select Id from @u);
delete Children where FamilyId in (select FamilyId from Families where UserId in (select Id from @u));
delete FamilyMembers where UserId in (select Id from @u);
delete Families where UserId in (select Id from @u);
delete SpecialistAvailabilities where SpecialistId in (select Id from @s);
delete Specialists where SpecialistId in (select Id from @s);
delete AspNetUserRoles where UserId in (select Id from @u);
delete AspNetUsers where Id in (select Id from @u);`;

// ---------- the stand-in for PayPal ----------
const batches = new Map(), tries = []; let mode = '', made = 0;
const gate = http.createServer(async (q, a) => {
  let body = ''; for await (const part of q) body += part; const json = (code, x) => { a.writeHead(code, { 'Content-Type': 'application/json' }); a.end(JSON.stringify(x)); };
  if (q.url === '/v1/oauth2/token') return json(200, { access_token: 'T1', expires_in: 32400 });
  if (q.method === 'POST' && q.url === '/v1/payments/payouts') {
    const sent = JSON.parse(body), number = sent.sender_batch_header.sender_batch_id; tries.push({ number, id: q.headers['paypal-request-id'], ...sent.items[0] });
    if (mode === 'forbidden') return json(403, { name: 'AUTHORIZATION_ERROR', message: 'no' });
    if (mode === 'broken') return json(500, { name: 'INTERNAL_SERVICE_ERROR' });
    if (batches.has(number)) return json(400, { name: 'USER_BUSINESS_ERROR', links: [{ rel: 'self', href: GATE + '/v1/payments/payouts/' + batches.get(number).id }] });
    batches.set(number, { id: 'BATCH' + ++made, item: sent.items[0], state: mode === 'bad-email' ? 'FAILED' : mode === 'unclaimed' ? 'UNCLAIMED' : 'SUCCESS' });
    if (mode === 'lost') return a.destroy();
    return json(201, { batch_header: { payout_batch_id: batches.get(number).id, batch_status: 'PENDING' } });
  }
  const back = q.url.match(/^\/v1\/payments\/payouts-item\/(\w+)\/cancel$/); if (back) { const x = [...batches.values()].find(x => 'IT' + x.id === back[1]); if (x?.state !== 'UNCLAIMED') return json(400, { name: 'ITEM_ALREADY_CANCELLED' }); x.state = 'RETURNED'; return json(200, { payout_item_id: back[1], transaction_status: 'RETURNED' }); }
  const b = [...batches.values()].find(x => q.url === '/v1/payments/payouts/' + x.id); if (!b) return json(404, { name: 'INVALID_RESOURCE_ID' });
  json(200, { batch_header: { payout_batch_id: b.id, batch_status: 'SUCCESS' }, items: [{ payout_item_id: 'IT' + b.id, transaction_id: 'TX' + b.id, transaction_status: b.state, ...(b.state === 'FAILED' ? { errors: { name: 'RECEIVER_ACCOUNT_INVALID' } } : b.state === 'UNCLAIMED' ? { errors: { name: 'RECEIVER_UNREGISTERED' } } : {}) }] });
});
const paidOut = () => [...batches.values()].filter(b => b.state === 'SUCCESS').length;

class Person {
  jar = new Map();
  async go(p, body) {
    const r = await fetch(BASE + p, { method: body ? 'POST' : 'GET', body, redirect: 'manual', headers: { cookie: [...this.jar].map(c => c.join('=')).join('; ') } });
    for (const c of r.headers.getSetCookie()) { const [k, ...v] = c.split(';')[0].split('='); this.jar.set(k, v.join('=')); }
    return { status: r.status, to: r.headers.get('location') || '', text: (await r.text()).replace(/&#x([0-9A-F]+);/gi, (_, h) => String.fromCodePoint(parseInt(h, 16))) };
  }
  async token(from) { const t = (await this.go(from)).text; return (t.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/) || t.match(/"token":"([^"]+)"/))[1]; }
  async send(from, p, fields) { const f = new FormData(); f.set('__RequestVerificationToken', await this.token(from)); for (const [k, v] of Object.entries(fields)) f.set(k, v); return this.go(p, f); }
}
const mail = n => `d7y_${n}@rafiq.test`, uid = n => sql(`select Id from AspNetUsers where Email='${mail(n)}'`);
const names = { admin: 'Yasmin Admin', family: 'Yara Family', a: 'Nour Payoutova', b: 'Sami Payoutov', c: 'Huda Payoutova' };

(async () => {
  if (process.argv[2] === 'clean') { sql(CLEAN); return console.log('left ' + count("AspNetUsers where Email like 'd7y[_]%'")); }
  const real = "from Payments p join AspNetUsers u on u.Id=p.UserId where p.BookingId is not null and p.PayoutStatementId is null and p.PayoutStatus='pending' and u.Email not like 'd7y[_]%'";
  if (+sql('select count(*) ' + real) || count("PayoutStatements s join Specialists x on x.SpecialistId=s.SpecialistId join AspNetUsers u on u.Id=x.UserId where s.Status='sending' and s.BatchId is null and u.Email not like 'd7y[_]%'")) return console.log('Not run: other specialists have money waiting, and this check closes the month for everyone.');
  let site; const project = path.join(__dirname, '..', 'MasterpieceMVC');
  const start = async automatic => {
    site = spawn('dotnet', ['bin/Release/net10.0/MasterpieceMVC.dll', '--urls', BASE], { cwd: project, stdio: 'ignore', env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', Email__Address: '', PayPal__BaseUrl: GATE, PayPal__ClientId: 'test-id', PayPal__Secret: 'test-secret', PayPal__TimeoutSeconds: '5', Payouts__Automatic: automatic } });
    for (let i = 0; i < 80; i++) { try { await fetch(BASE + '/Account/Login'); return; } catch { await wait(500); } } throw Error('the site did not start');
  };
  const people = Object.fromEntries(Object.keys(names).map(n => [n, new Person()]));
  try {
    await new Promise(r => gate.listen(5397, r)); sql(CLEAN); await start('true'); const began = Date.now();
    await Promise.all(Object.keys(names).map(n => people[n].send('/Account/Register', '/Account/Register', { FullName: names[n], Email: mail(n), Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: n.length === 1 ? 'specialist' : 'parent', Terms: 'true' })));
    const admin = new Person(), { family, a, b, c } = people, A = uid('admin'), F = uid('family'), id = n => 'specialist_d7y' + n;
    sql(`delete AspNetUserRoles where UserId='${A}'; insert AspNetUserRoles(UserId,RoleId) select '${A}',Id from AspNetRoles where NormalizedName='ADMIN'`);
    if (!sql(`select FamilyId from Families where UserId='${F}'`)) sql(`insert Families(Name,UserId,CreatedAt) values('D7y family','${F}',getutcdate())`);
    sql(`insert Children(ClientId,Name,DateOfBirth,Gender,FamilyId,BornEarly,ResponsibilityHold,CreatedAt,UpdatedAt) select 'child_d7y','Kid','2022-01-01','male',FamilyId,0,0,getutcdate(),getutcdate() from Families where UserId='${F}'`);
    for (const n of ['a', 'b', 'c']) sql(`delete Specialists where UserId='${uid(n)}'; insert Specialists(ClientId,CreatedAt,UpdatedAt,ExperienceYears,SessionFee,Currency,OffersOnline,OffersInPerson,VerificationStatus,UserId,SpecialtyId) select '${id(n)}',getutcdate(),getutcdate(),5,25,'JOD',1,1,'approved','${uid(n)}',SpecialtyId from Specialties where SpecialtyKey='speech'`);
    await admin.send('/Account/Login', '/Account/Login', { Email: mail('admin'), Password: PASS });
    let hour = 0; const first = 'datefromparts(year(getdate()),month(getdate()),1)';
    const session = (who, day, key, state = 'completed', payout = 'pending') => sql(`insert Bookings(SessionDate,SessionTime,ConsultationType,Status,Price,CreatedAt,ChildId,UserId,SpecialistId,ClientId,DataJson,UpdatedAt)
      select ${day},'0${++hour % 10}:0${hour / 10 | 0}','online','${state}',25,getutcdate(),(select ChildId from Children where ClientId='child_d7y'),'${F}',SpecialistId,'bk_d7y${key}','{}',getutcdate() from Specialists where ClientId='${id(who)}';
      insert Payments(Amount,Currency,Status,CommissionRate,Commission,SpecialistNet,PayoutStatus,PaidAt,BookingId,UserId,Reference) select 25,'JOD','paid',0.1,2.5,22.5,'${payout}',getutcdate(),BookingId,'${F}','D7Y${key}' from Bookings where ClientId='bk_d7y${key}'`);
    const st = (n, col = 'Status', more = '') => sql(`select top 1 isnull(cast(s.${col} as nvarchar(200)),'-') from PayoutStatements s join Specialists x on x.SpecialistId=s.SpecialistId where x.ClientId='${id(n)}' ${more} order by s.PayoutStatementId desc`);
    const FIN = '/Admin/BillingManagement?view=todo', act = (what, n, who = admin) => who.send(who === admin ? FIN : '/Specialist/Earnings', '/Admin/Payout', { what, ...(n ? { id: st(n, 'ClientId') } : {}) });

    // ---------- the statement of the month that ended is made alone ----------
    session('a', `dateadd(day,-3,${first})`, 'a1'); session('a', `dateadd(day,-20,${first})`, 'a2'); session('a', first, 'a3'); session('a', 'dateadd(day,20,getdate())', 'a4', 'confirmed', 'held');
    await wait(Math.max(0, 17500 - (Date.now() - began)));
    check('last month becomes one statement by itself', count(`PayoutStatements s join Specialists x on x.SpecialistId=s.SpecialistId where x.ClientId='${id('a')}'`) === 1 && st('a', 'Amount') === '45.00', st('a', 'Amount'));
    check('it is the statement of last month', st('a', 'Month') === sql(`select convert(varchar(10),dateadd(month,-1,${first}),23)`), st('a', 'Month'));
    check('a session of this month is not in it', count("Payments where Reference in ('D7Ya3','D7Ya4') and PayoutStatementId is null") === 2);

    // ---------- the specialist ----------
    let p = await a.go('/Specialist/Earnings');
    check('the specialist sees the statement', p.status === 200 && p.text.includes('ApproveStatement') && /45(\.00)? JOD/.test(p.text) && p.text.includes('$63.45'), p.status);
    p = await admin.go(FIN); check('no transfer without a PayPal email', p.text.includes('Nour Payoutova') && p.text.includes('No PayPal email yet') && !p.text.includes('value="send"'));
    await act('send', 'a'); check('the server refuses it too', st('a') === 'ready' && !tries.length);
    await a.send('/Specialist/Earnings', '/Specialist/SavePayPal', { address: 'not an email' }); check('a wrong PayPal email is refused', sql(`select isnull(PayPalEmail,'-') from Specialists where ClientId='${id('a')}'`) === '-');
    await a.send('/Specialist/Earnings', '/Specialist/SavePayPal', { address: 'Nour@Pay.test' }); check('the PayPal email is saved', sql(`select PayPalEmail from Specialists where ClientId='${id('a')}'`) === 'nour@pay.test');
    await b.send('/Specialist/Earnings', '/Specialist/ApproveStatement', { id: st('a', 'ClientId') }); check("another specialist cannot approve it", st('a', 'Answer') === '-');

    // ---------- a question, and the messages ----------
    const S = st('a', 'ClientId'), say = { id: 'd7y-message-1', text: 'أظن أن جلسة ناقصة <b>', statement: S };
    await a.send('/Specialist/TeamMessages?statement=' + S, '/Specialist/SendTeamMessage', say); await a.send('/Specialist/TeamMessages', '/Specialist/SendTeamMessage', say);
    check('a question is sent once and holds the transfer', count("TeamMessages where ClientId='d7y-message-1' and PayoutStatementId is not null") === 1 && st('a', 'Answer') === 'question');
    await act('send', 'a'); await act('outside', 'a'); check('nothing is sent while a question is open', st('a') === 'ready' && !tries.length);
    p = await admin.go('/Admin/AdminDashboard'); check('the administrator is told about the message', p.text.includes('Message from a specialist') && p.text.includes('who=' + id('a')));
    p = await admin.go('/Admin/TeamMessages?who=' + id('a')); check('the message is shown as text, with its statement', p.text.includes('أظن أن جلسة ناقصة &lt;b&gt;') && p.text.includes('tt-about') && !p.text.includes('ناقصة <b>'));
    check('opening it reads it', count("TeamMessages where ClientId='d7y-message-1' and ReadAt is not null") === 1);
    await admin.send('/Admin/TeamMessages?who=' + id('a'), '/Admin/SendTeamMessage', { who: id('a'), id: 'd7y-message-2', text: 'It is in the next statement.' });
    p = await a.go('/Specialist/Posts'); check('the specialist sees one new message in the menu', /TeamMessages[\s\S]{0,600}?<b[^>]*>\s*1\s*<\/b>/.test(p.text));
    p = await a.go('/Specialist/TeamMessages?part=true'); check('the answer arrives', p.text.includes('It is in the next statement.'));
    p = await b.go('/Specialist/TeamMessages?who=' + id('a') + '&statement=' + S); check('another specialist reads only their own messages', p.status === 200 && !p.text.includes('next statement.') && !p.text.includes('ناقصة'));
    await b.send('/Specialist/TeamMessages', '/Specialist/SendTeamMessage', { who: id('a'), id: 'd7y-message-3', text: 'Hello', statement: S });
    check('and writes only in their own', count(`TeamMessages m join Specialists x on x.SpecialistId=m.SpecialistId where m.ClientId='d7y-message-3' and x.ClientId='${id('b')}' and m.PayoutStatementId is null`) === 1);
    await act('settled', 'a'); check('the question is closed', st('a', 'Answer') === '-');
    p = await a.send('/Specialist/Earnings', '/Specialist/ApproveStatement', { id: S }); check('the specialist approves', st('a', 'Answer') === 'approved');

    // ---------- who may send ----------
    for (const [who, n] of [[a, 'the specialist'], [family, 'a parent'], [new Person(), 'a visitor']]) { const f = new FormData(); f.set('what', 'send'); f.set('id', S); const t = who === a ? '/Specialist/Earnings' : '/Account/Login'; try { f.set('__RequestVerificationToken', await who.token(t)); } catch { } await who.go('/Admin/Payout', f); check(n + ' cannot send a transfer', st('a') === 'ready' && !tries.length); }

    // ---------- PayPal ----------
    mode = 'forbidden'; await act('send', 'a'); p = await admin.go(FIN); check('no permission at PayPal: failed, with what to do', st('a') === 'failed' && p.text.includes('Turn on Payouts'), st('a'));
    mode = 'bad-email'; await act('send', 'a'); check('a refused email: failed, nothing recorded', st('a') === 'failed' && st('a', 'Detail') === 'RECEIVER_ACCOUNT_INVALID' && count("Payments where Reference like 'D7Ya%' and PayoutStatus='transferred'") === 0);
    mode = 'lost'; await act('send', 'a'); check('a lost answer: not called failed', st('a') === 'sending' && st('a', 'BatchId') === '-', st('a'));
    const lost = tries.at(-1).number; await act('send', 'a'); await act('outside', 'a'); check('and it cannot be sent again meanwhile', tries.at(-1).number === lost && st('a', 'Attempt') === '3');
    mode = 'broken'; await act('look'); check('PayPal broken: still waiting', st('a') === 'sending');
    mode = ''; await act('look'); check('asked again with the same number: arrived, paid once', st('a') === 'paid' && tries.at(-1).number === lost && paidOut() === 1, st('a'));
    check('PayPal got dollars, the right email and no names of children', tries.at(-1).amount.value === '63.45' && tries.at(-1).amount.currency === 'USD' && tries.at(-1).receiver === 'nour@pay.test' && tries.every(t => t.id === t.number) && !/Kid|d7y_/.test(JSON.stringify(tries)), JSON.stringify(tries.at(-1)));
    check('both sessions are transferred, and it is in the log', count("Payments where Reference in ('D7Ya1','D7Ya2') and PayoutStatus='transferred' and TransferredAt is not null") === 2 && count(`AdminActions where ActionType='payout-transferred' and UserId='${A}'`) === 1);
    p = await a.go('/Specialist/Earnings'); check('the specialist sees the transfer', p.text.includes('Transfers you received') && p.text.includes('TXBATCH'));

    // ---------- this month, closed early ----------
    session('b', first, 'b1'); session('c', first, 'c1');
    sql(`update Specialists set PayPalEmail=lower('${'sami@pay.test'}') where ClientId='${id('b')}'; update Specialists set PayPalEmail='huda@pay.test' where ClientId='${id('c')}'`);
    p = await admin.go(FIN); check('what adds up is shown before the month ends', p.text.includes('value="close"') && p.text.includes('Sami Payoutov'));
    await Promise.all([act('close'), act('close')]); check('closing twice at once makes one statement each', count("PayoutStatements s join Specialists x on x.SpecialistId=s.SpecialistId where x.ClientId like 'specialist_d7y%'") === 4);
    const before = paidOut(), one = st('b', 'ClientId'), T = await admin.token(FIN), press = () => { const f = new FormData(); f.set('__RequestVerificationToken', T); f.set('what', 'send'); f.set('id', one); return admin.go('/Admin/Payout', f); };
    await Promise.all([press(), press(), press()]); check('three clicks send one transfer', paidOut() === before + 1 && st('b') === 'paid', paidOut() - before);
    p = await admin.go(FIN); check('send all is offered for two', p.text.includes('Send all 2'));
    if (process.argv[2] === 'keep') { session('b', 'cast(getdate() as date)', 'b2'); await c.send('/Specialist/TeamMessages', '/Specialist/SendTeamMessage', { id: 'd7y-message-9', text: 'مرحبا، ممكن نحكي عن جلسة 12 كانون الأول؟', statement: st('c', 'ClientId') }); return; }
    mode = 'unclaimed'; await act('all'); check('sent, but the specialist must accept it in PayPal', st('a') === 'sending' && st('c', 'Detail') === 'UNCLAIMED');
    p = await admin.go(FIN); check('the page says the email has no PayPal account', p.text.includes('PayPal has no account with this email') && p.text.includes('value="back"'));
    await act('back', 'c'); check('taken back: failed, ready to send again', st('c') === 'failed' && st('c', 'Detail') === 'RETURNED' && st('a') === 'sending', st('c'));
    await act('send', 'c'); check('sent again with a new number', st('c', 'Attempt') === '2' && st('c', 'Detail') === 'UNCLAIMED');
    for (const x of batches.values()) x.state = x.state === 'UNCLAIMED' ? 'SUCCESS' : x.state; mode = ''; await act('look'); check('accepted later: arrived', st('a') === 'paid' && st('c') === 'paid');
    session('c', `dateadd(day,-40,${first})`, 'c2'); await act('close'); check('a second statement in the same month waits for the next', count("Payments where Reference='D7Yc2' and PayoutStatementId is null") === 1);
    sql(`update PayoutStatements set Month=dateadd(month,-6,Month) where ClientId='${st('c', 'ClientId')}'; update Specialists set PayPalEmail=null where ClientId='${id('c')}'`); await act('close');
    await act('outside', 'c'); check('without PayPal: recorded as sent another way', st('c') === 'paid' && st('c', 'Method') === 'outside' && count("Payments where Reference='D7Yc2' and PayoutStatus='transferred'") === 1);
  } catch (e) { fail++; console.log('FAIL stopped: ' + (e.stack || e).toString().slice(0, 900)); }
  finally { site?.kill(); gate.close(); gate.closeAllConnections?.(); if (process.argv[2] !== 'keep') { try { sql(CLEAN); } catch (e) { console.log('clean-up failed', e.message.slice(0, 400)); } } console.log(`RESULT ${pass} passed, ${fail} failed, left ` + count("AspNetUsers where Email like 'd7y[_]%'")); process.exit(fail ? 1 : 0); }
})();
