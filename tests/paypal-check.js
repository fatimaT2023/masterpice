// Checks paying with PayPal and with CliQ (CheckoutService) without the internet and without keys: this file stands in for both
// gateways, and starts its own copy of the site on port 5392 that talks to it. Build first (dotnet build -c Release), then:
// node tests/paypal-check.js   (--serve leaves the site, the stand-in and the test family up until Ctrl+C)
// Needs Node 18+, sqlcmd and the local RafiqDB. Uses temporary d7p_*@rafiq.test accounts and deletes everything it created.
const { execFileSync, spawn } = require('child_process'), http = require('http'), path = require('path');
const SERVE = process.argv.includes('--serve'), BASE = 'http://localhost:5392', GATE = 'http://localhost:5399', PASS = 'Day3Test2026', wait = ms => new Promise(r => setTimeout(r, ms));
let pass = 0, fail = 0;
const check = (name, ok, extra = '') => { ok ? pass++ : fail++; console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + String(extra).slice(0, 400))); };
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-b', '-h', '-1', '-W', '-f', '65001', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
const CLEAN = `declare @u table(Id nvarchar(450)); insert @u select Id from AspNetUsers where Email like 'd7p[_]%@rafiq.test';
delete Notifications where UserId in (select Id from @u);
delete PaymentAttempts where UserId in (select Id from @u);
delete Payments where UserId in (select Id from @u);
delete Bookings where UserId in (select Id from @u);
delete Children where FamilyId in (select FamilyId from Families where UserId in (select Id from @u));
delete Subscriptions where FamilyId in (select FamilyId from Families where UserId in (select Id from @u));
delete FamilyMembers where UserId in (select Id from @u);
delete Families where UserId in (select Id from @u);
delete SpecialistAvailabilities where SpecialistId in (select SpecialistId from Specialists where UserId in (select Id from @u));
delete Specialists where UserId in (select Id from @u);
delete AspNetUserRoles where UserId in (select Id from @u);
delete AspNetUsers where Id in (select Id from @u);`;

// ---------- the stand-in gateways ----------
const orders = new Map(), seen = [], cliq = new Map(); let mode = '', made = 0;
const gate = http.createServer(async (q, a) => {
  let body = ''; for await (const part of q) body += part; const url = new URL(q.url, GATE), json = (code, x) => { a.writeHead(code, { 'Content-Type': 'application/json' }); a.end(JSON.stringify(x)); };
  seen.push({ way: q.method + ' ' + url.pathname, id: q.headers['paypal-request-id'], body });
  if (url.pathname.includes('/PIS/initiation')) {
    if (q.method === 'POST') { const one = JSON.parse(body).instructionsInfo[0], id = 'CLIQ-' + ++made; cliq.set(id, { messageId: id, totalResult: 'Accepted', instructionsInfo: [{ instructionId: 'I' + made, result: 'Accepted', ...one }] }); return json(200, cliq.get(id)); }
    return json(200, cliq.get(decodeURIComponent(url.pathname.split('/').pop())));
  }
  if (mode === 'down') return a.destroy();
  if (url.pathname === '/v1/oauth2/token') return q.headers.authorization === 'Basic ' + Buffer.from('test-id:test-secret').toString('base64') ? json(200, { access_token: 'T1', expires_in: 32400 }) : json(401, { error: 'invalid_client' });
  if (url.pathname === '/checkoutnow') { const o = orders.get(url.searchParams.get('token')); o.status = 'APPROVED'; a.writeHead(302, { Location: o.back + '?token=' + o.id + '&PayerID=TESTPAYER' }); return a.end(); }
  if (q.headers.authorization !== 'Bearer T1') return json(401, { error: 'invalid_token' });
  if (url.pathname === '/v2/checkout/orders') {
    const sent = JSON.parse(body), unit = sent.purchase_units[0], id = 'ORDER' + ++made, x = sent.payment_source.paypal.experience_context;
    orders.set(id, { id, status: 'PAYER_ACTION_REQUIRED', unit, back: x.return_url, cancel: x.cancel_url });
    return json(200, { id, status: 'PAYER_ACTION_REQUIRED', links: [{ rel: 'self', href: GATE }, { rel: 'payer-action', href: mode === 'badlink' ? 'https://example.com/pay' : GATE + '/checkoutnow?token=' + id }] });
  }
  const view = o => ({ id: o.id, status: o.status, purchase_units: [{ ...o.unit, ...(o.taken ? { payments: { captures: [o.taken] } } : {}) }] });
  const take = url.pathname.match(/^\/v2\/checkout\/orders\/(\w+)(\/capture)?$/);
  if (take) {
    const o = orders.get(take[1]); if (!o) return json(404, {}); if (!take[2]) return json(200, view(o));
    if (o.status !== 'APPROVED' && !o.taken) return json(422, { name: 'ORDER_NOT_APPROVED' });
    if (mode === 'cancelled-now') sql("update Bookings set Status='cancelled' where ClientId='bk_t7p3'");
    o.taken ??= { id: 'PAY' + o.id, status: mode === 'pending' ? 'PENDING' : 'COMPLETED', custom_id: o.unit.custom_id, amount: mode === 'less' ? { currency_code: 'USD', value: '0.01' } : o.unit.amount }; o.status = 'COMPLETED'; return json(201, view(o));
  }
  if (/^\/v2\/payments\/captures\/\w+\/refund$/.test(url.pathname)) return json(201, { id: 'BACK1', status: 'COMPLETED' });
  json(404, {});
});

function client() {
  const jar = {};
  async function req(p, opt = {}) {
    const r = await fetch(p.startsWith('http') ? p : BASE + p, { ...opt, redirect: 'manual', headers: { ...(opt.headers || {}), cookie: Object.entries(jar).map(([k, v]) => k + '=' + v).join('; ') } });
    for (const c of r.headers.getSetCookie()) { const kv = c.split(';')[0], i = kv.indexOf('='); jar[kv.slice(0, i)] = kv.slice(i + 1); }
    return r;
  }
  const token = async p => ((await (await req(p)).text()).match(/"token":"([^"]+)"/) || [])[1];
  const form = (p, fields, tk) => req(p, { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: tk, ...fields }) });
  return { req, token, form };
}
async function signUp(name, email, role) { const c = client(), tk = await c.token('/Account/Register'); await c.form('/Account/Register', { FullName: name, Email: email, Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: role, Terms: 'true' }, tk); return c; }

(async () => {
  const project = path.join(__dirname, '..', 'MasterpieceMVC'); let site;
  await new Promise(r => gate.listen(5399, r));
  const start = async (id, secret) => {
    site = spawn('dotnet', ['bin/Release/net10.0/MasterpieceMVC.dll', '--urls', BASE], { cwd: project, stdio: 'ignore', env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', Email__Address: '', PayPal__BaseUrl: GATE, PayPal__ClientId: id, PayPal__Secret: secret, JoPacc__BaseUrl: GATE } });
    for (let i = 0; i < 80; i++) { try { await fetch(BASE + '/Account/Login'); return; } catch { await wait(500); } } throw Error('the site did not start');
  };
  const stop = async () => { site.kill(); await wait(700); };
  const end = async () => { try { sql(CLEAN); } catch (e) { console.log('clean-up failed', e.message.slice(0, 300)); } site?.kill(); gate.close(); gate.closeAllConnections?.(); };
  try {
    await start('test-id', 'test-secret'); sql(CLEAN);
    const [p1, p2] = await Promise.all([signUp('D7p Parent', 'd7p_p@rafiq.test', 'parent'), signUp('D7p Other', 'd7p_o@rafiq.test', 'parent'), signUp('Rana Paypalova', 'd7p_s@rafiq.test', 'specialist')]);
    const uid = m => sql(`select Id from AspNetUsers where Email='d7p_${m}@rafiq.test'`), P1 = uid('p'), P2 = uid('o');
    sql(`insert Families(Name,CreatedAt,UserId,BillingPaused) select 'D7p family',sysutcdatetime(),Id,0 from AspNetUsers where Id in ('${P1}','${P2}') and not exists(select 1 from Families f where f.UserId=AspNetUsers.Id);
      insert Children(Name,DateOfBirth,Gender,BornEarly,CreatedAt,FamilyId,ClientId,UpdatedAt,ResponsibilityHold) select 'Karma Test',dateadd(month,-30,cast(getdate() as date)),'female',0,sysutcdatetime(),FamilyId,'child_t7p',sysutcdatetime(),0 from Families where UserId='${P1}';
      delete Specialists where UserId='${uid('s')}';
      insert Specialists(ClientId,CreatedAt,UpdatedAt,ExperienceYears,SessionFee,Currency,OffersOnline,OffersInPerson,VerificationStatus,UserId,SpecialtyId) select 'specialist_t7p',sysutcdatetime(),sysutcdatetime(),5,12.5,'JOD',1,1,'approved','${uid('s')}',SpecialtyId from Specialties where SpecialtyKey='speech';
      insert Bookings(SessionDate,SessionTime,ConsultationType,Status,Price,CreatedAt,ChildId,UserId,SpecialistId,ClientId,DataJson,UpdatedAt)
      select dateadd(day,5,cast(getdate() as date)),t,'online',s,12.50,sysutcdatetime(),(select ChildId from Children where ClientId='child_t7p'),'${P1}',(select SpecialistId from Specialists where ClientId='specialist_t7p'),id,'{}',sysutcdatetime()
      from (values('10:00','confirmed','bk_t7p'),('11:00','requested','bk_t7p2'),('12:00','confirmed','bk_t7p3'),('13:00','confirmed','bk_t7p4')) x(t,s,id);`);
    if (SERVE) { console.log('Ready: ' + BASE + '  d7p_p@rafiq.test. Ctrl+C or a file named stop-paypal-check in the temp folder ends it.'); const flag = path.join(require('os').tmpdir(), 'stop-paypal-check'), fs = require('fs'); fs.rmSync(flag, { force: true }); process.on('SIGINT', async () => { await end(); process.exit(); }); while (!fs.existsSync(flag)) await wait(500); fs.rmSync(flag, { force: true }); return; }
    const T = await p1.token('/Parent/Payment'), O = await p2.token('/Parent/Payment'), FAM = 'family_' + P1, count = q => +sql('select count(*) from ' + q), paid = () => count(`Payments where UserId='${P1}'`);
    const pay = (kind, target, c = p1, tk = T) => c.form('/parent/checkout/paypal', { kind, target }, tk), text = async r => (await r.text()).replace(/&#x([0-9A-F]+);/gi, (_, h) => String.fromCodePoint(parseInt(h, 16))), order = r => new URL(r.headers.get('location') || GATE + '/?token=none').searchParams.get('token');
    const approve = async r => (await fetch(r.headers.get('location'), { redirect: 'manual' })).headers.get('location');

    // ---------- PayPal: the plan ----------
    check('the payment pages offer PayPal', /id="payPalForm" data-rate="1410"/.test(await (await p1.req('/Parent/Payment')).text()) && (await (await p1.req('/Parent/Bookings')).text()).includes('id="payPalForm"'));
    let r = await pay('nothing', FAM); check('unknown kind refused', r.status === 200 && (await text(r)).includes('did not go through') && !orders.size);
    r = await client().req('/parent/checkout/paypal', { method: 'POST' }); check('a visitor cannot pay', [302, 400, 401].includes(r.status), r.status);
    r = await pay('subscription', FAM, p1, 'bad'); check('needs the form token', r.status === 400, r.status);
    r = await pay('subscription', FAM, p2, O); check('another family cannot pay for this plan', r.status === 200 && !orders.size, r.status);
    r = await pay('subscription', FAM); let id = order(r), o = orders.get(id);
    check('Plus is asked as 20 dollars and the family goes to PayPal', r.status === 302 && r.headers.get('location').startsWith(GATE + '/checkoutnow') && o?.unit.amount.value === '20.00' && o.unit.amount.currency_code === 'USD', JSON.stringify(o));
    check('PayPal is told nothing about the family', !/d7p|Karma|D7p/i.test(JSON.stringify(o.unit)), JSON.stringify(o.unit));
    r = await p1.req('/Parent/PayPalReturn?token=' + id); check('coming back without approving pays nothing', (await text(r)).includes('not approved') && paid() === 0);
    const back = await approve({ headers: new Headers({ location: GATE + '/checkoutnow?token=' + id }) });
    check('PayPal sends the family back to the site', back?.startsWith(BASE + '/Parent/PayPalReturn?token='), back);
    r = await p2.req(back); check("another parent cannot finish someone's payment", (await text(r)).includes('did not go through') && paid() === 0 && !o.taken);
    const both = await Promise.all([p1.req(back), p1.req(back)]), pages = await Promise.all(both.map(text));
    check('Plus paid once, though the address opened twice at once', pages.every(x => x.includes('Your family is on Plus') && x.includes('عيلتكم صارت على Plus')) && paid() === 1 && count(`Subscriptions s join Families f on f.FamilyId=s.FamilyId where f.UserId='${P1}'`) === 1, paid() + pages.map(x => (x.match(/<h1>.*/) || [])[0]));
    check('saved as PayPal, in dinars, with the dollars kept', count(`Payments where UserId='${P1}' and Method='paypal' and Amount=14.18 and Currency='JOD' and Reference='PAY${id}'`) === 1 && count(`PaymentAttempts where MessageId='${id}' and Status='completed' and ChargedAmount=20 and ChargedCurrency='USD' and PaymentId is not null`) === 1);
    r = await p1.req(back); check('reloading shows the same receipt', (await text(r)).includes('PAY' + id) && paid() === 1);
    r = await pay('subscription', FAM); check('no second Plus payment while active', r.status === 200 && (await text(r)).includes('already has an active'));

    // ---------- PayPal: a session ----------
    r = await pay('session', 'bk_t7p2'); check('not before the specialist accepts', r.status === 200 && (await text(r)).includes('once the specialist accepts'));
    r = await pay('session', 'bk_t7p', p2, O); check('another parent cannot pay for this session', r.status === 200 && (await text(r)).includes('did not go through'));
    r = await pay('session', 'bk_t7p'); id = order(r); check('12.5 JOD is asked as 17.63 dollars', orders.get(id)?.unit.amount.value === '17.63', JSON.stringify(orders.get(id)));
    r = await p1.req('/Parent/PayPalCancel?token=' + id); check('leaving PayPal pays nothing', (await text(r)).includes('You left PayPal') && count(`PaymentAttempts where MessageId='${id}' and Status='cancelled'`) === 1);
    r = await pay('session', 'bk_t7p'); id = order(r); r = await p1.req(await approve(r)); let page = await text(r);
    check('session paid, with a link to the appointment', page.includes('Your appointment is confirmed') && page.includes('Bookings?booking=bk_t7p"') && page.includes('17.63'), page.match(/<h1>.*/));
    check('commission and held payout from the server', count(`Payments where Reference='PAY${id}' and Method='paypal' and Amount=12.5 and PayoutStatus='held' and Commission=round(12.5*CommissionRate,2) and SpecialistNet=12.5-Commission`) === 1);
    const values = JSON.parse(((await (await p1.req('/Parent/Bookings')).text()).match(/RafiqServerData\s*=\s*(\{[\s\S]*?\});?\s*<\/script>/) || [])[1] || '{}').values || {}, served = JSON.parse(values.rafiqBookings || '[]').find(b => b.id === 'bk_t7p');
    check('the appointment page gets the PayPal payment', served?.sessionPayment?.provider === 'paypal' && served.sessionPayment.isSandbox === true, JSON.stringify(served?.sessionPayment || Object.keys(values)));
    r = await pay('session', 'bk_t7p'); check('a paid session cannot be paid again', r.status === 200 && (await text(r)).includes('already paid'));

    // ---------- PayPal: when something goes wrong ----------
    const before = paid();
    r = await pay('session', 'bk_t7p3'); mode = 'less'; r = await p1.req(await approve(r)); check('a different amount is never recorded', (await text(r)).includes('did not confirm') && paid() === before);
    mode = ''; r = await pay('session', 'bk_t7p3'); mode = 'pending'; r = await p1.req(await approve(r)); check('a pending payment waits', (await text(r)).includes('still checking') && paid() === before);
    mode = 'badlink'; r = await pay('session', 'bk_t7p3'); check('only PayPal’s own address is opened', r.status === 200 && !r.headers.get('location'), r.headers.get('location'));
    mode = 'down'; r = await pay('session', 'bk_t7p3'); page = await text(r); check('PayPal down: a clear message in both languages', page.includes('could not reach PayPal') && page.includes('تأكدوا من الإنترنت'));
    mode = ''; r = await pay('session', 'bk_t7p3'); mode = 'cancelled-now'; r = await p1.req(await approve(r)); page = await text(r); mode = '';
    check('cancelled in the same moment: the money goes back', page.includes('The money was returned') && paid() === before && seen.some(x => x.way.endsWith('/refund')) && count(`PaymentAttempts where UserId='${P1}' and Status='refunded'`) === 1, page.match(/<h1>[\s\S]{0,300}/));
    check('each PayPal payment carries one id of ours', seen.filter(x => x.way.endsWith('/capture')).every(x => /^take-RAFIQ-/.test(x.id)));

    // ---------- CliQ still works beside it ----------
    r = await p1.form('/parent/checkout/start', { kind: 'session', target: 'bk_t7p4' }, T); const st = r.status === 200 ? await r.json() : {}; check('CliQ: request accepted', st.messageId?.startsWith('CLIQ-') && Number(st.amount) === 12.5, r.status);
    r = await p1.form('/parent/checkout/confirm', { messageId: id }, T); check('a PayPal order cannot be confirmed as CliQ', r.status === 404, r.status);
    r = await p1.form('/parent/checkout/confirm', { messageId: st.messageId }, T); const done = r.status === 200 ? await r.json() : {}; check('CliQ: confirmed and recorded', done.method === 'cliq' && done.reference === st.messageId, r.status);
    r = await p1.form('/parent/checkout/confirm', { messageId: st.messageId }, T); check('CliQ: confirming twice pays once', r.status === 200 && count(`Payments where Reference='${st.messageId}' and UserId='${P1}'`) === 1, r.status);

    // ---------- without the keys ----------
    await stop(); await start('', '');
    check('without keys PayPal is not offered, CliQ is', !(await (await p1.req('/Parent/Payment')).text()).includes('payPalForm'));
    r = await pay('session', 'bk_t7p3', p1, await p1.token('/Parent/Payment')); check('without keys nothing is sent', r.status === 200 && (await text(r)).includes('not set up'), r.status);
  } catch (e) { fail++; console.log('FAIL stopped: ' + (e.stack || e).toString().slice(0, 900)); }
  finally { await end(); if (!SERVE) { console.log('RESULT ' + pass + ' passed, ' + fail + ' failed'); console.log('left: ' + sql("select count(*) from AspNetUsers where Email like 'd7p[_]%'")); } process.exit(fail ? 1 : 0); }
})();
