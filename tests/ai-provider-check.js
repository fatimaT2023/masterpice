// Checks the chat's instant answers and the Groq -> Ollama order, against fake AI servers (no key, no internet, a few seconds).
//   1. node tests/ai-provider-check.js                 (waits for the site)
//   2. start the site with: Ai__Groq__ApiKey=test-key Ai__Groq__Url=http://localhost:5399/openai/v1 Ai__Groq__TimeoutSeconds=2
//      Ai__OllamaUrl=http://localhost:5399 --urls http://localhost:5392
// It uses its own throwaway accounts (tgq_*@rafiq.test) and deletes everything it created.
const http = require('http'), { execFileSync } = require('child_process');
const BASE = process.argv[2] || 'http://localhost:5392', PASS = 'Day3Test2026';
let pass = 0, fail = 0;
const check = (n, ok, x = '') => { ok ? pass++ : fail++; console.log((ok ? 'PASS ' : 'FAIL ') + n + (ok ? '' : '  ' + x)); };
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
const CLEAN = `declare @u table(Id nvarchar(450)); insert @u select Id from AspNetUsers where Email like 'tgq[_]%@rafiq.test';
declare @c table(Id int); insert @c select ChildId from Children where ClientId='child_tgq';
delete Bookings where ChildId in (select Id from @c); delete ChildVaccinations where ChildId in (select Id from @c);
delete AiChatMessages where ChildId in (select Id from @c); delete Children where ChildId in (select Id from @c);
delete Notifications where UserId in (select Id from @u); delete Subscriptions where FamilyId in (select FamilyId from Families where UserId in (select Id from @u));
delete FamilyMembers where UserId in (select Id from @u); delete Families where UserId in (select Id from @u);
delete AspNetUserRoles where UserId in (select Id from @u); delete AspNetUsers where Id in (select Id from @u);
select count(*) from AspNetUsers where Email like 'tgq[_]%'`;

// ---------- the fake AI servers ----------
let mode = 'ok', calls = [];
const wait = ms => new Promise(r => setTimeout(r, ms));
const fake = http.createServer(async (q, s) => {
  let raw = ''; for await (const c of q) raw += c;
  const body = JSON.parse(raw || '{}'), groq = q.url === '/openai/v1/chat/completions';
  calls.push({ groq, model: body.model, body, auth: q.headers.authorization });
  const send = (code, o) => { s.writeHead(code, { 'content-type': 'application/json' }); s.end(JSON.stringify(o)); };
  const text = body.response_format || body.format ? JSON.stringify({ questions: ['q1', 'q2', 'q3', 'q4', 'q5', 'q6', 'q7'], bring: ['b1'] }) : 'answer from ' + body.model;
  if (!groq) return send(200, { message: { content: text } });
  if (mode === '401') return send(401, {});
  if (mode === '429' || (mode === 'first429' && body.model.startsWith('openai/'))) return send(429, {});
  if (mode === 'hang') { await wait(3000); }
  if (mode === 'badjson') return send(200, { choices: [{ message: { content: 'not json' } }] });
  send(200, { choices: [{ message: { content: text } }] });
});

const jar = {};
async function req(path, opt = {}) {
  const r = await fetch(BASE + path, { ...opt, redirect: 'manual', headers: { ...(opt.headers || {}), cookie: Object.entries(jar).map(([k, v]) => k + '=' + v).join('; ') } });
  for (const c of r.headers.getSetCookie()) { const [kv] = c.split(';'), i = kv.indexOf('='); jar[kv.slice(0, i)] = kv.slice(i + 1); }
  return r;
}
const form = (path, f, token) => req(path, { method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({ __RequestVerificationToken: token, ...f }) });
async function token(path) { const h = await (await req(path)).text(); return (h.match(/"token":"([^"]+)"/) || h.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/) || [])[1]; }

(async () => {
  await new Promise(r => fake.listen(5399, r));
  for (let i = 0; i < 40; i++) { try { await fetch(BASE + '/Account/Login'); break; } catch { await wait(500); } }
  sql(CLEAN);
  try {
    const email = 'tgq_p1@rafiq.test';
    await form('/Account/Register', { FullName: 'Tgq Parent', Email: email, Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: 'parent', Terms: 'true' }, await token('/Account/Register'));
    const id = sql(`select Id from AspNetUsers where Email='${email}'`);
    sql(`if not exists(select 1 from Families where UserId='${id}') insert Families(Name,CreatedAt,UserId,BillingPaused) values('Tgq family',sysutcdatetime(),'${id}',0);
      insert Children(Name,DateOfBirth,Gender,BornEarly,CreatedAt,FamilyId,ClientId,UpdatedAt,ResponsibilityHold)
      select N'Lolo Test',dateadd(day,-5,dateadd(month,-7,cast(getdate() as date))),'female',0,sysutcdatetime(),FamilyId,'child_tgq',sysutcdatetime(),0 from Families where UserId='${id}'`);
    const t = await token('/Parent/AiAssistant');
    let n = 0;
    const ask = async question => {
      calls = []; n++;
      const r = await form('/parent/data/ai-ask', { childId: 'child_tgq', id: 'q_tgq' + n, replyId: 'a_tgq' + n, question }, t);
      return r.status === 200 ? r.json() : { status: r.status, text: await r.text() };
    };

    // Answers from the child's records
    let a = await ask('كم عمر بنتي ؟');
    check('age in Arabic, no model, not counted', a.answer?.includes('7 أشهر') && a.source === 'record' && a.remaining === 3 && !calls.length, JSON.stringify(a));
    a = await ask('How old is my daughter?');
    check('age in English', a.answer?.includes('7 months'), JSON.stringify(a));
    a = await ask('متى موعدي الجاي؟');
    check('no appointment yet', a.answer?.includes('ما في موعد'), JSON.stringify(a));
    sql(`insert Bookings(SessionDate,SessionTime,ConsultationType,Status,Reason,Price,CreatedAt,ChildId,UserId,SpecialistId,ClientId,DataJson,UpdatedAt)
      select dateadd(day,d,cast(getdate() as date)),h,'online',s,'x',15,sysutcdatetime(),ChildId,'${id}',(select top 1 SpecialistId from Specialists),k,'{}',sysutcdatetime()
      from Children cross join (values(2,'09:00','cancelled','bk1_tgq'),(4,'13:30','confirmed','bk2_tgq'),(9,'10:00','requested','bk3_tgq'),(-3,'10:00','confirmed','bk4_tgq')) v(d,h,s,k) where ClientId='child_tgq'`);
    a = await ask('متى موعدي الجاي؟');
    const day = sql(`select format(dateadd(day,4,getdate()),'d/M/yyyy','en-US')`);
    check('next appointment skips cancelled and past ones', a.answer?.includes(day) && a.answer.includes('1:30 مساءً'), day + ' ' + JSON.stringify(a));
    a = await ask('شو المطعوم الجاي');
    check('next vaccine from the schedule', a.answer?.includes('9 أشهر') && a.answer.includes('مش مسجّلة') && !calls.length, JSON.stringify(a));
    sql(`insert ChildVaccinations(ClientId,UpdatedAt,VaccineName,DateGiven,ChildId,VaccineId) select 'v_tgq'+ltrim(str(v.VaccineId)),sysutcdatetime(),v.NameEn,cast(getdate() as date),c.ChildId,v.VaccineId from Children c cross join Vaccines v where c.ClientId='child_tgq' and v.DueAgeMonths<=9`);
    a = await ask('what is the next vaccine?');
    check('recorded vaccines are skipped', a.answer?.includes('1 year') && a.answer.includes('MMR') && !a.answer.includes('not recorded'), JSON.stringify(a));
    a = await ask('بنتي عندها تشنج، شو المطعوم الجاي');
    check('emergency still comes first', a.emergency === true && !calls.length, JSON.stringify(a));

    // Danger said in many ways: always the emergency answer, and no model is asked
    for (const q of ['He has a high fever and he’s struggling to breathe.', 'She is having trouble breathing', 'He finds it hard to breathe', 'she can’t breathe', 'My son is gasping for air',
      'Her lips are blue', 'He won’t wake up', 'he swallowed a battery', 'The bleeding won’t stop', 'عنده حرارة ومش قادر ياخذ نفس', 'عندها صعوبة بالتنفس', 'عمر عنده ضيق تنفس',
      'نَفَسه مقطوع', 'شفايفه زرق', 'بلعت بطارية', 'ابني ما عم يتنفس منيح']) {
      a = await ask(q); check('danger: ' + q, a.emergency === true && a.source === 'safety' && !calls.length, JSON.stringify(a).slice(0, 200));
    }
    // Ordinary questions are not taken for danger
    for (const q of ['He has a mild cold, what can I do?', 'How do I teach her to blow bubbles?', 'She does not wake up at night anymore, is that good?', 'He loves his blue car', 'She has a hard time sharing toys',
      'كيف أعلمه ينفخ بالونات؟', 'بيحب السيارة الزرقا', 'ما بيصحى بالليل، هاد طبيعي؟', 'بدي أعلمها تلبس لحالها', 'عنده صعوبة بالحكي']) {
      sql("delete AiChatMessages where ChildId=(select ChildId from Children where ClientId='child_tgq')");
      a = await ask(q); check('ordinary: ' + q, !a.emergency && a.source !== 'safety' && !!a.answer, JSON.stringify(a).slice(0, 200));
    }
    sql("delete AiChatMessages where ChildId=(select ChildId from Children where ClientId='child_tgq')");

    // Provider order
    a = await ask('شو المطعوم الجاي وبنتي عندها حرارة؟');
    const c0 = calls[0];
    check('mixed question goes to Groq', a.source === 'openai/gpt-oss-120b' && calls.length === 1 && c0.groq && a.remaining === 2, JSON.stringify(a));
    check('Groq request: key, low reasoning, first name only', c0?.auth === 'Bearer test-key' && c0.body.reasoning_effort === 'low' && !JSON.stringify(c0.body).includes('Lolo Test') && !JSON.stringify(c0.body).includes(email));
    mode = 'first429'; a = await ask('How can we play today?');
    check('limit reached: second Groq model', a.source === 'qwen/qwen3.8-27b' && calls.length === 2, JSON.stringify(a));
    mode = '401'; a = await ask('Ideas for sleep routine?');
    check('bad key: straight to Ollama', a.source === 'qwen3.5:4b' && calls.length === 2, JSON.stringify(a) + calls.length);
    mode = 'ok'; a = await ask('one more question please');
    check('daily allowance still enforced', a.status === 429 && !calls.length, JSON.stringify(a));
    a = await ask('كم عمر بنتي');
    check('record answers still work after the allowance', a.source === 'record', JSON.stringify(a));

    // Structured answers
    const tool = async m => { mode = m; calls = []; const r = await form('/parent/ai/session-questions', { bookingId: 'bk2_tgq', lang: 'en' }, t); return r.status === 200 ? r.json() : { status: r.status }; };
    a = await tool('ok');
    const f = calls[0]?.body.response_format?.json_schema;
    check('strict schema sent to Groq', f?.strict === true && f.schema.additionalProperties === false && f.schema.required.length === 2 && !JSON.stringify(f).includes('maxItems'), JSON.stringify(f));
    check('list cut to 5 on the server', a.questions?.length === 5 && a.source === 'ai', JSON.stringify(a));
    a = await tool('badjson');
    check('unreadable JSON falls through to Ollama', a.source === 'ai' && calls.at(-1)?.groq === false && !!calls.at(-1).body.format, JSON.stringify(a));
    const t0 = Date.now(); a = await tool('hang');
    check('slow Groq times out to Ollama', a.source === 'ai' && Date.now() - t0 < 8000, JSON.stringify(a));
  } catch (e) { check('finished without an error', false, e.stack); }
  finally { check('test data deleted', sql(CLEAN).endsWith('0')); fake.close(); fake.closeAllConnections(); }
  console.log(`RESULT ${pass} passed, ${fail} failed`); process.exitCode = fail ? 1 : 0;
})();
