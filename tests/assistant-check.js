// Checks the admin and specialist assistant (AssistantController): answers from the database, prepared actions,
// and who may use it. Run the site first, then: node tests/assistant-check.js [base address]   (add --keep to leave the test data)
// Needs Node 18+, sqlcmd and the local RafiqDB. Uses temporary d7c_*@rafiq.test accounts and deletes everything it created.
const { execFileSync } = require('child_process');
const args = process.argv.slice(2), KEEP = args.includes('--keep');
const BASE = args.find(a => a.startsWith('http')) || 'http://localhost:5391', PASS = 'Day3Test2026';
let pass = 0, fail = 0;
const check = (name, ok, extra = '') => { ok ? pass++ : fail++; console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + String(extra).slice(0, 400))); };
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-b', '-h', '-1', '-W', '-f', '65001', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
const CLEAN = `declare @u table(Id nvarchar(450)); insert @u select Id from AspNetUsers where Email like 'd7c[_]%@rafiq.test';
declare @b table(Id int); insert @b select BookingId from Bookings where ClientId like 'bk%[_]t7c';
delete TicketMessages where TicketId in (select TicketId from SupportTickets where UserId in (select Id from @u));
delete SupportTickets where UserId in (select Id from @u);
delete Notifications where UserId in (select Id from @u);
delete AiChatMessages where UserId in (select Id from @u);
delete Payments where BookingId in (select Id from @b);
delete PayoutStatements where ClientId='st_t7c';
delete SessionNotes where BookingId in (select Id from @b);
delete Bookings where BookingId in (select Id from @b);
delete Children where ClientId='child_t7c';
delete AdminActions where UserId in (select Id from @u) or TargetUserId in (select Id from @u);
delete FamilyMembers where UserId in (select Id from @u);
delete Families where UserId in (select Id from @u);
delete SpecialistAvailabilities where SpecialistId in (select SpecialistId from Specialists where UserId in (select Id from @u));
delete Specialists where UserId in (select Id from @u);
delete AspNetUserRoles where UserId in (select Id from @u);
delete AspNetUsers where Id in (select Id from @u);`;

function client() {
  const jar = {};
  async function req(path, opt = {}) {
    const r = await fetch(BASE + path, { ...opt, redirect: 'manual', headers: { ...(opt.headers || {}), cookie: Object.entries(jar).map(([k, v]) => k + '=' + v).join('; ') } });
    for (const c of r.headers.getSetCookie()) { const kv = c.split(';')[0], i = kv.indexOf('='); jar[kv.slice(0, i)] = kv.slice(i + 1); }
    return r;
  }
  async function token(path) {
    const html = await (await req(path)).text();
    return (html.match(/"token":"([^"]+)"/) || [])[1];
  }
  const form = (path, fields, tk) => req(path, { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: tk, ...fields }) });
  return { req, token, form };
}
async function signUp(name, email, role) {
  const c = client(), tk = await c.token('/Account/Register');
  await c.form('/Account/Register', { FullName: name, Email: email, Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: role, Terms: 'true' }, tk);
  return c;
}
async function signIn(email) {
  const c = client(), tk = await c.token('/Account/Login');
  await c.form('/Account/Login', { Email: email, Password: PASS }, tk);
  return c;
}

(async () => {
  sql(CLEAN);
  const [pa] = await Promise.all([signUp('D7c Parent', 'd7c_p@rafiq.test', 'parent'), signUp('Lina Testova', 'd7c_s@rafiq.test', 'specialist'), signUp('D7c Admin', 'd7c_a@rafiq.test', 'parent')]);
  sql(`declare @a nvarchar(450)=(select Id from AspNetUsers where Email='d7c_a@rafiq.test'), @p nvarchar(450)=(select Id from AspNetUsers where Email='d7c_p@rafiq.test'), @s nvarchar(450)=(select Id from AspNetUsers where Email='d7c_s@rafiq.test');
    delete AspNetUserRoles where UserId=@a; insert AspNetUserRoles(UserId,RoleId) select @a, Id from AspNetRoles where Name='Admin';
    if not exists(select 1 from Families where UserId=@p) insert Families(Name,CreatedAt,UserId,BillingPaused) values('D7c family',sysutcdatetime(),@p,0);
    insert Children(Name,DateOfBirth,Gender,BornEarly,CreatedAt,FamilyId,ClientId,UpdatedAt,ResponsibilityHold) select 'Sami Test','2023-03-01','male',0,sysutcdatetime(),FamilyId,'child_t7c',sysutcdatetime(),0 from Families where UserId=@p;
    insert Specialists(ClientId,CreatedAt,UpdatedAt,ExperienceYears,SessionFee,Currency,OffersOnline,OffersInPerson,VerificationStatus,UserId,SpecialtyId) select 'specialist_t7c',sysutcdatetime(),sysutcdatetime(),5,20,'JOD',1,0,'approved',@s,min(SpecialtyId) from Specialties;
    declare @c int=(select ChildId from Children where ClientId='child_t7c'), @sp int=(select SpecialistId from Specialists where ClientId='specialist_t7c');
    insert SpecialistAvailabilities(SpecialistId,DayOfWeek,StartTime,EndTime,SlotMinutes) select @sp,d,'09:00','17:00',60 from (values(0),(1),(2),(3),(4),(5),(6)) x(d);
    insert Bookings(ClientId,SessionDate,SessionTime,ConsultationType,Status,Price,CreatedAt,UpdatedAt,ChildId,UserId,SpecialistId) values
      ('bk1_t7c',dateadd(day,5,cast(getdate() as date)),'10:00','online','requested',20,sysutcdatetime(),sysutcdatetime(),@c,@p,@sp),
      ('bk2_t7c',dateadd(day,6,cast(getdate() as date)),'11:00','online','confirmed',20,sysutcdatetime(),sysutcdatetime(),@c,@p,@sp),
      ('bk3_t7c',dateadd(day,-1,cast(getdate() as date)),'12:00','online','confirmed',20,sysutcdatetime(),sysutcdatetime(),@c,@p,@sp);
    insert Payments(Amount,Currency,Status,CommissionRate,Commission,SpecialistNet,PayoutStatus,PaidAt,Reference,Method,BookingId,UserId)
      select 20,'JOD','paid',0.1,2,18,'held',sysutcdatetime(),'test-t7c','cliq',BookingId,@p from Bookings where ClientId='bk3_t7c';`);
  const [sp, ad, guest] = [await signIn('d7c_s@rafiq.test'), await signIn('d7c_a@rafiq.test'), client()];
  const spT = await sp.token('/Specialist/SpecialistDashboard'), adT = await ad.token('/Admin/AdminDashboard'), paT = await pa.token('/Parent/ParentDashboard');
  const ask = async (c, tk, question, intent = '', lang = 'en') => {
    const r = await c.form('/assistant/ask', { question, intent, lang }, tk), text = await r.text();
    try { return { status: r.status, ...JSON.parse(text) }; } catch { return { status: r.status, text }; }
  };
  const run = (c, tk, action, extra = {}) => c.form(action.path, { ...action.fields, ...extra }, tk);
  const db = (col, id) => sql(`select ${col} from Bookings b left join Payments p on p.BookingId=b.BookingId where b.ClientId='${id}'`);

  // ---------- who may use it ----------
  check('parent page has no assistant window', !(await (await pa.req('/Parent/ParentDashboard')).text()).includes('staff-assistant'));
  check('specialist and admin pages have it', (await (await sp.req('/Specialist/Schedule')).text()).includes('staff-assistant.js') && (await (await ad.req('/Admin/UsersManagement')).text()).includes('staff-assistant.js'));
  check('guest cannot ask', (await guest.req('/assistant/history')).status !== 200);
  check('parent cannot ask', (await pa.form('/assistant/ask', { question: 'hi' }, paT)).status !== 200);
  check('missing anti-forgery token rejected', (await sp.form('/assistant/ask', { question: 'hi' }, 'bad')).status === 400);
  check('empty question rejected', (await ask(sp, spT, '  ')).status === 400);

  // ---------- ready questions: exact answers, no model ----------
  let a = await ask(sp, spT, 'Requests', 'requests');
  check('specialist sees the request with accept and decline', a.cards?.length === 1 && a.cards[0].title === 'Sami Test' && a.cards[0].actions.length === 2, JSON.stringify(a));
  check('nothing changed by asking', db('b.Status', 'bk1_t7c') === 'requested');
  a = await ask(sp, spT, 'أرباحي', 'earnings', 'ar');
  check('earnings in Arabic', a.text.includes('18.00 د.أ'), a.text);
  a = await ask(sp, spT, 'overview', 'overview');
  check('a specialist cannot use an admin question', !/Open support requests:|Accounts:/.test(a.text || ''), a.text);
  a = await ask(ad, adT, 'Overview', 'overview');
  check('admin overview', a.text?.includes('Approved specialists:') && !a.cards, a.text);

  // ---------- free questions (the model picks the intent) ----------
  const free = [
    [sp, spT, 'accept', 'اقبل طلب Sami', x => x.cards?.length === 1 && x.cards[0].actions[0].fields.json.includes('confirmed')],
    [sp, spT, 'propose', 'propose 2 pm on ' + new Date(Date.now() + 8 * 864e5).toISOString().slice(0, 10) + ' for the confirmed session of Sami', x => x.cards?.some(c => c.actions[0].fields.json.includes('2:00 PM'))],
    [sp, spT, 'complete', 'خلصت جلسة سامي مبارح، سجلها', x => x.cards?.length === 1 && !x.text.includes('ما لقيت') && x.cards[0].actions[0].fields.json.includes('completed')],
    [sp, spT, 'how-to', 'كيف بقدر أغير أوقات عملي؟', x => !x.cards && x.text.length > 10],
    [ad, adT, 'suspend', 'suspend Lina Testova because the license expired', x => x.cards?.length === 1 && x.cards[0].title === 'Lina Testova' && /licen/i.test(x.cards[0].actions[0].input.value)],
    [ad, adT, 'unknown name', 'suspend Zubaida Nobody', x => !x.cards && x.text.includes('Zubaida')],
    [ad, adT, 'commission', 'خلي العمولة ١٢٪', x => x.cards?.[0].actions[0].fields.value === '12'],
    [ad, adT, 'find', 'مين هو D7c Parent؟', x => x.text.includes('d7c_p@rafiq.test')],
    [ad, adT, 'deactivate', 'deactivate the account of D7c Parent', x => !x.cards && x.links?.[0].href.includes('UsersManagement')]
  ];
  const got = {};
  for (const [c, tk, name, q, ok] of free) { const t0 = Date.now(); got[name] = await ask(c, tk, q); check(`understands: ${name} (${Date.now() - t0} ms)`, ok(got[name]), JSON.stringify(got[name])); }

  // ---------- confirmed actions ----------
  const acc = got.accept?.cards?.[0].actions[0];
  if (acc) {
    check('a parent cannot run a specialist card', (await run(pa, paT, acc)).status !== 200 && db('b.Status', 'bk1_t7c') === 'requested');
    check('accept runs', (await run(sp, spT, acc)).status === 200 && db('b.Status', 'bk1_t7c') === 'confirmed');
  }
  const done = got.complete?.cards?.[0].actions[0];
  if (done) check('complete runs and the payout becomes due', (await run(sp, spT, done)).status === 200 && db("b.Status+' '+p.PayoutStatus", 'bk3_t7c') === 'completed pending');
  // The money of finished sessions goes with the monthly statement (tests/payouts-check.js); the assistant only shows what waits.
  sql(`insert PayoutStatements(ClientId,Month,Amount,CreatedAt,Status,Attempt,SpecialistId) select 'st_t7c','2020-01-01',18,getutcdate(),'ready',0,b.SpecialistId from Bookings b where b.ClientId='bk3_t7c'; update Payments set PayoutStatementId=(select PayoutStatementId from PayoutStatements where ClientId='st_t7c') where BookingId=(select BookingId from Bookings where ClientId='bk3_t7c')`);
  a = await ask(ad, adT, 'Transfers', 'payouts');
  check('admin sees the monthly transfer due, without a button that moves money', JSON.stringify(a).includes('Lina Testova') && JSON.stringify(a).includes('18') && !a.cards?.length, JSON.stringify(a));
  const hp = await pa.token('/Parent/HelpCenter');
  await pa.form('/support/tickets/create', { name: 'D7c Parent', email: 'd7c_p@rafiq.test', category: 'booking', subject: 'T7c question', message: 'Where is my booking?' }, hp);
  a = await ask(ad, adT, 'Tickets', 'tickets');
  const ticket = a.cards?.find(c => c.title === 'T7c question');
  check('admin sees the support request', ticket?.actions.length === 2, JSON.stringify(a));
  if (ticket) {
    check('reply sent', (await run(ad, adT, ticket.actions[0], { body: 'Please refresh the page.' })).status === 200);
    check('request resolved', (await run(ad, adT, ticket.actions[1])).status === 200 && sql(`select Status from SupportTickets where Subject='T7c question'`) === 'resolved');
  }
  const sus = got.suspend?.cards?.[0].actions[0];
  if (sus) {
    const body = JSON.parse(sus.fields.json);
    check('suspend without a reason rejected', (await run(ad, adT, sus)).status === 400);
    body.suspensionReason = 'License expired';
    check('suspend runs', (await ad.form(sus.path, { json: JSON.stringify(body) }, adT)).status === 200 && sql(`select VerificationStatus from Specialists where ClientId='specialist_t7c'`) === 'suspended');
    a = await ask(sp, spT, 'Requests', 'requests');
    check('a suspended specialist gets no records', !a.cards && /not approved/.test(a.text), a.text);
    a = await ask(ad, adT, 'Reactivate', 'reactivate');
    const back = a.cards?.find(c => c.title === 'Lina Testova');
    check('reactivate runs', back && (await run(ad, adT, back.actions[0])).status === 200 && sql(`select VerificationStatus from Specialists where ClientId='specialist_t7c'`) === 'approved');
  }

  const talk = await sp.req('/specialist/data/messages'); check('an approved specialist reads their conversations', talk.status === 200 && 'rafiqDirectConversations' in (await talk.json()).values, talk.status);

  // ---------- the conversation ----------
  const h = await (await sp.req('/assistant/history')).json();
  check('history is private to the account', h.length > 4 && !JSON.stringify(h).includes('T7c question'));
  await sp.form('/assistant/clear', {}, spT);
  check('clear empties it', (await (await sp.req('/assistant/history')).json()).length === 0);
  check('the other conversation stays', (await (await ad.req('/assistant/history')).json()).length > 0);

  if (!KEEP) { sql(CLEAN); check('test data removed', sql(`select count(*) from AspNetUsers where Email like 'd7c[_]%'`) === '0'); }
  console.log(`RESULT ${pass} passed, ${fail} failed`);
})().catch(e => { console.error(e); try { sql(CLEAN); } catch { } process.exit(1); });
