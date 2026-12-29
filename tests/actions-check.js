// Checks what a family can ask Rafiq to do in the chat (ParentActionsService): keep a note, ask for an appointment,
// write to a specialist, record a vaccine. Run the site first, then: node tests/actions-check.js [base address]   (add --keep to leave the test data)
// Needs Node 18+, sqlcmd and the local RafiqDB. Uses temporary d7k_*@rafiq.test accounts and deletes everything it created.
const { execFileSync } = require('child_process');
const args = process.argv.slice(2), KEEP = args.includes('--keep');
const BASE = args.find(a => a.startsWith('http')) || 'http://localhost:5391', PASS = 'Day3Test2026';
let pass = 0, fail = 0;
const check = (name, ok, extra = '') => { ok ? pass++ : fail++; console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + String(extra).slice(0, 500))); };
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-b', '-h', '-1', '-W', '-f', '65001', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
const CLEAN = `declare @u table(Id nvarchar(450)); insert @u select Id from AspNetUsers where Email like 'd7k[_]%@rafiq.test';
declare @c table(Id int); insert @c select ChildId from Children where ClientId like 'child_t7k%';
delete Notifications where UserId in (select Id from @u);
delete AiChatMessages where UserId in (select Id from @u);
delete NoteReplies where ObservationId in (select ObservationId from Observations where ChildId in (select Id from @c));
delete Observations where ChildId in (select Id from @c);
delete ChildVaccinations where ChildId in (select Id from @c);
delete Messages where ConversationId in (select ConversationId from Conversations where ChildId in (select Id from @c));
delete Conversations where ChildId in (select Id from @c);
delete CareConnections where ChildId in (select Id from @c);
delete Bookings where ChildId in (select Id from @c);
delete Children where ChildId in (select Id from @c);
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
  const [pa, other] = await Promise.all([signUp('D7k Parent', 'd7k_p@rafiq.test', 'parent'), signUp('D7k Other', 'd7k_o@rafiq.test', 'parent'), signUp('Rana Speechova', 'd7k_s@rafiq.test', 'specialist'), signUp('Tala Foodova', 'd7k_n@rafiq.test', 'specialist')]);
  sql(`declare @p nvarchar(450)=(select Id from AspNetUsers where Email='d7k_p@rafiq.test'), @o nvarchar(450)=(select Id from AspNetUsers where Email='d7k_o@rafiq.test');
    insert Families(Name,CreatedAt,UserId,BillingPaused) select 'D7k family',sysutcdatetime(),Id,0 from AspNetUsers where Id in (@p,@o) and not exists(select 1 from Families f where f.UserId=AspNetUsers.Id);
    insert Children(Name,DateOfBirth,Gender,BornEarly,CreatedAt,FamilyId,ClientId,UpdatedAt,ResponsibilityHold)
      select 'Karma Test',dateadd(month,-5,cast(getdate() as date)),'female',0,sysutcdatetime(),FamilyId,'child_t7k',sysutcdatetime(),0 from Families where UserId=@p
      union all select 'Omar Test',dateadd(month,-30,cast(getdate() as date)),'male',0,sysutcdatetime(),FamilyId,'child_t7k2',sysutcdatetime(),0 from Families where UserId=@o;
    delete Specialists where UserId in (select Id from AspNetUsers where Email in ('d7k_s@rafiq.test','d7k_n@rafiq.test'));
    insert Specialists(ClientId,CreatedAt,UpdatedAt,ExperienceYears,SessionFee,Currency,OffersOnline,OffersInPerson,VerificationStatus,UserId,SpecialtyId)
      select 'specialist_t7k',sysutcdatetime(),sysutcdatetime(),5,20,'JOD',1,1,'approved',(select Id from AspNetUsers where Email='d7k_s@rafiq.test'),SpecialtyId from Specialties where SpecialtyKey='speech'
      union all select 'specialist_t7kn',sysutcdatetime(),sysutcdatetime(),5,15,'JOD',1,0,'approved',(select Id from AspNetUsers where Email='d7k_n@rafiq.test'),SpecialtyId from Specialties where SpecialtyKey='nutrition';
    insert SpecialistAvailabilities(SpecialistId,DayOfWeek,StartTime,EndTime,SlotMinutes) select SpecialistId,d,'09:00','17:00',60 from Specialists, (values(0),(1),(2),(3),(4),(5),(6)) x(d) where ClientId in ('specialist_t7k','specialist_t7kn');`);
  const [T, OT] = [await pa.token('/Parent/ParentDashboard'), await other.token('/Parent/ParentDashboard')];
  let n = 0;
  const ask = async (question, c = pa, tk = T, childId = 'child_t7k') => {
    const id = 'q_t7k' + ++n + Date.now(), r = await c.form('/parent/data/ai-ask', { childId, id, replyId: 'r' + id, question }, tk), text = await r.text();
    try { return { status: r.status, cards: '', ...JSON.parse(text) }; } catch { return { status: r.status, cards: '', text }; }
  };
  const plain = s => s.replace(/&#x([0-9A-F]+);/gi, (_, h) => String.fromCodePoint(parseInt(h, 16))).replace(/&quot;/g, '"').replace(/&amp;/g, '&');
  const cards = a => (a.cards.match(/<form[\s\S]*?<\/form>/g) || []).map(plain);
  const fields = card => Object.fromEntries([...card.matchAll(/<input type="hidden" name="(\w+)" value="([^"]*)"/g)].map(m => [m[1], m[2]]).filter(m => m[0] !== '__RequestVerificationToken'));
  const picks = card => [...card.matchAll(/name="pick" value="([^"]+)"( checked)?/g)].map(m => ({ value: m[1], on: !!m[2] }));
  const typed = card => (card.match(/<textarea[^>]*>([\s\S]*?)<\/textarea>/) || [])[1]?.trim() ?? '';
  const act = async (f, c = pa, tk = T) => { const r = await c.form('/parent/data/rafiq-do', f, tk), text = await r.text(); try { return { status: r.status, ...JSON.parse(text) }; } catch { return { status: r.status, text }; } };
  const count = q => +sql('select count(*) from ' + q), CHILD = "(select ChildId from Children where ClientId='child_t7k')", used = () => count("AiChatMessages where Source='question' and UserId=(select Id from AspNetUsers where Email='d7k_p@rafiq.test')");

  // ---------- 1. a note ----------
  let a = await ask('سجّل ملاحظة اليوم كرمة حكت كلمة ماما لأول مرة'), k = cards(a)[0] || '';
  check('note: a card with the words of the parent', a.source === 'action' && fields(k).kind === 'note' && typed(k).includes('ماما') && !typed(k).includes('سجّل'), JSON.stringify(a) + typed(k));
  check('note: nothing is saved by asking', count('Observations where ChildId=' + CHILD) === 0);
  let f = fields(k), d = await act({ ...f, text: ' ' });
  check('note: empty text refused', d.status === 400 && /اكتبوا/.test(d.text), JSON.stringify(d));
  check('note: another family cannot use the card', (await act({ ...f, text: 'x y z' }, other, OT)).status === 403 && count('Observations where ChildId=' + CHILD) === 0);
  check('note: needs the form token', (await act({ ...f, text: 'x' }, pa, 'bad')).status === 400);
  d = await act({ ...f, text: 'كرمة حكت <b>ماما</b>' }); await act({ ...f, text: 'كرمة حكت <b>ماما</b>' });
  check('note: saved once, also when pressed twice', d.status === 200 && d.href === 'Milestones' && count('Observations where ObservationType=\'observation\' and ChildId=' + CHILD) === 1, JSON.stringify(d));
  a = await ask('سجّلوا ملاحظة: ضحكت بصوت عالي'); k = cards(a)[0] || '';
  check('note: vowel marks do not hide the word', fields(k).kind === 'note' && typed(k).includes('ضحكت'), JSON.stringify(a).slice(0, 300));
  a = await ask('Save a note: she did not sleep well and it worries me'); k = cards(a)[0] || '';
  check('note: English, marked as a worry or left to the parent', fields(k).kind === 'note' && fields(k).lang === 'en' && /sleep/.test(typed(k)) && k.includes('Save the note'), JSON.stringify(a).slice(0, 300));
  d = await act({ ...fields(k), text: 'She did not sleep well', worry: 'true' });
  check('note: a worry is saved as a concern', d.status === 200 && count("Observations where ObservationType='concern' and ChildId=" + CHILD) === 1);

  // ---------- 2. an appointment ----------
  a = await ask('بدي موعد مع أخصائي نطق'); k = cards(a).find(c => c.includes('Rana Speechova')) || '';
  check('booking: the right specialty, with free times', !!k && !a.cards.includes('Tala') && picks(k).length > 2 && k.includes('بالعيادة'), JSON.stringify(a).slice(0, 400));
  check('booking: no time chosen for the parent', picks(k).every(p => !p.on));
  f = { ...fields(k), pick: picks(k)[0]?.value || '' };
  check('booking: a type is needed', (await act(f)).status === 400);
  check('booking: a time that is not free is refused', (d = await act({ ...f, type: 'online', pick: picks(k).at(-1).value.replace(/\d\d:\d\d$/, '03:00') })).status === 400 && /ثاني/.test(d.text), JSON.stringify(d));
  check('booking: a specialist who does not exist is refused', (await act({ ...f, type: 'online', pick: 'nobody|2030-01-01|10:00' })).status === 400);
  d = await act({ ...f, type: 'online', text: 'تأخر بالكلام' });
  check('booking: the request is in the database, unpaid and waiting', d.status === 200 && sql("select concat(Status,'|',ConsultationType,'|',(select count(*) from Payments p where p.BookingId=b.BookingId)) from Bookings b where ClientId='" + f.id + "'") === 'requested|online|0', JSON.stringify(d));
  a = await ask('بدي موعد مع أخصائي نطق');
  check('booking: a second request to the same specialist is not offered', !a.cards.includes('Rana Speechova') && a.source === 'action', JSON.stringify(a).slice(0, 300));
  a = await ask('I want to book an appointment with Tala Foodova'); k = cards(a)[0] || '';
  check('booking: by name, in English', k.includes('Tala Foodova') && k.includes('Send the request') && k.includes('name="type" value="online"'), JSON.stringify(a).slice(0, 300));

  // ---------- 3. a message ----------
  a = await ask('احكي للدكتورة رنا إنه التمرين زبط');
  check('message: explains when no specialist follows the child', a.source === 'action' && cards(a).length === 0 && a.href === 'Messages', JSON.stringify(a));
  sql(`declare @p nvarchar(450)=(select Id from AspNetUsers where Email='d7k_p@rafiq.test'), @s int=(select SpecialistId from Specialists where ClientId='specialist_t7k'), @c int=${CHILD};
    insert CareConnections(Status,ShareObservations,ShareActivities,RequestedAt,RespondedAt,UpdatedAt,UserId,SpecialistId,ChildId) values('active',0,0,sysutcdatetime(),sysutcdatetime(),sysutcdatetime(),@p,@s,@c);
    insert Conversations(CreatedAt,UpdatedAt,ClientId,UserId,SpecialistId,ChildId) values(sysutcdatetime(),sysutcdatetime(),'thread_t7k',@p,@s,@c);`);
  a = await ask('احكي للدكتورة رنا إنه التمرين زبط'); k = cards(a)[0] || '';
  check('message: ready for the right person', fields(k).kind === 'message' && fields(k).pick === 'thread_t7k' && k.includes('Rana Speechova'), JSON.stringify(a).slice(0, 400));
  check('message: not sent by asking', count("Messages m join Conversations c on c.ConversationId=m.ConversationId where c.ClientId='thread_t7k'") === 0);
  check('message: only into the family\'s own conversations', (await act({ ...fields(k), childId: 'child_t7k2', text: 'hello' }, other, OT)).status === 403);
  d = await act({ ...fields(k), text: 'التمرين زبط' });
  check('message: sent after the button', d.status === 200 && count("Messages m join Conversations c on c.ConversationId=m.ConversationId where c.ClientId='thread_t7k'") === 1, JSON.stringify(d));

  // ---------- 4. vaccines ----------
  a = await ask('أخدت مطاعيم 4 أشهر اليوم'); k = cards(a)[0] || '';
  check('vaccine: the four of 4 months, ticked', picks(k).map(p => p.value).sort().join() === 'hexa3,opv2,pcv2,rota3' && picks(k).every(p => p.on), JSON.stringify(picks(k)) + JSON.stringify(a).slice(0, 200));
  const today = (k.match(/name="day" value="([^"]+)"/) || [])[1], send = (extra, list) => { const b = new URLSearchParams({ __RequestVerificationToken: T, ...fields(k), ...extra }); list.forEach(x => b.append('pick', x)); return pa.req('/parent/data/rafiq-do', { method: 'POST', body: b }); };
  check('vaccine: a date in the future is refused', (await send({ day: '2099-01-01' }, ['hexa3'])).status === 400 && count('ChildVaccinations where ChildId=' + CHILD) === 0);
  check('vaccine: nothing ticked is refused', (await send({ day: today }, [])).status === 400);
  await send({ day: today }, ['hexa3', 'opv2']); await send({ day: today }, ['hexa3', 'opv2']);
  check('vaccine: the ticked ones are saved once', count('ChildVaccinations where VaccineId is not null and ChildId=' + CHILD) === 2);
  a = await ask('أخدت مطاعيم 4 أشهر اليوم');
  check('vaccine: recorded ones are not offered again', cards(a)[0] && picks(cards(a)[0]).map(p => p.value).sort().join() === 'pcv2,rota3', JSON.stringify(a).slice(0, 300));

  // ---------- questions stay questions ----------
  check('doing things does not use the daily questions', used() === 0, used());
  for (const q of ['كيف أحجز موعد؟', 'اليوم ما نامت منيح، شو أعمل؟', 'بدي ألغي موعدي']) { a = await ask(q); check('a question, not a card: ' + q, a.source !== 'action' && !a.cards, JSON.stringify(a).slice(0, 300)); }
  a = await ask('سجّل ملاحظة إنه بيختنق وما بيتنفس');
  check('danger comes before everything', a.source === 'safety' && a.emergency && !a.cards, JSON.stringify(a).slice(0, 200));
  a = await ask('سجّل ملاحظة لعبت اليوم', other, OT, 'child_t7k');
  check('another family cannot ask about this child', a.status === 403);
  sql("update Children set ArchivedAt=sysutcdatetime() where ClientId='child_t7k2'");
  check('an archived child: nothing is prepared', (await ask('سجّل ملاحظة لعب اليوم', other, OT, 'child_t7k2')).source !== 'action');
  const chat = (await (await pa.req('/Parent/AiAssistant')).text()).replace(/\\*u([0-9a-f]{4})/gi, (_, h) => String.fromCharCode(parseInt(h, 16)));
  check('the chat keeps what was done', chat.includes('انبعتت الرسالة'));

  if (!KEEP) sql(CLEAN);
  console.log('RESULT ' + pass + ' passed, ' + fail + ' failed');
  process.exitCode = fail ? 1 : 0;
})().catch(e => { console.error(e); if (!KEEP) sql(CLEAN); process.exitCode = 1; });
