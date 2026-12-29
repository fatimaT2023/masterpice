// Rafiq's answer right after an activity is saved (parent/play-together.js), clicked through in a real Edge window with a fake AI server.
//   1. start the site with: Ai__Groq__ApiKey=test-key Ai__Groq__Url=http://localhost:5399/openai/v1 --urls http://localhost:5391
//   2. node tests/play-advice-check.js            PICS=folder also saves pictures
// LIVE=1 BASE=http://localhost:5392 uses the site's own AI instead and prints its answers.
// It makes its own family (d7t_*@rafiq.test) and deletes it.
const http = require('http'), fs = require('fs'), os = require('os'), path = require('path'), { execFileSync, spawn } = require('child_process');
const BASE = process.env.BASE || 'http://localhost:5391', PASS = 'Day3Test2026', LIVE = !!process.env.LIVE, PICS = process.env.PICS;
let pass = 0, fail = 0;
const check = (n, ok, x = '') => { ok ? pass++ : fail++; console.log((ok ? 'ok   ' : 'FAIL ') + n + (ok ? '' : '  ' + x)); };
const wait = ms => new Promise(r => setTimeout(r, ms));
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
const CLEAN = `declare @u table(Id nvarchar(450)); insert @u select Id from AspNetUsers where Email like 'd7t[_]%@rafiq.test';
declare @c table(Id int); insert @c select ChildId from Children where ClientId='child_d7t';
delete NoteReplies where ObservationId in (select ObservationId from Observations where ChildId in (select Id from @c)); delete Observations where ChildId in (select Id from @c);
delete Notifications where UserId in (select Id from @u) or ChildId in (select Id from @c); delete ChildActivities where ChildId in (select Id from @c);
delete Children where ChildId in (select Id from @c);
delete FamilyMembers where UserId in (select Id from @u); delete Families where UserId in (select Id from @u);
delete AspNetUserRoles where UserId in (select Id from @u); delete AspNetUsers where Id in (select Id from @u);
select count(*) from AspNetUsers where Email like 'd7t[_]%'`;

let mode = 'ok', calls = [];
const answers = {
  en: { reply: 'What a warm moment you shared.', pattern: '', steps: ['Tomorrow, wait three seconds before you roll the ball, so he can ask for it.', 'Say one short word with every throw.'], activity: 'none', specialist: true },
  ar: { reply: 'لحظة حلوة عشتوها سوا.', pattern: '', steps: ['بكرا استنوا ثلاث ثواني قبل ما تدحرجوا الطابة، ليطلبها هو.', 'احكوا كلمة قصيرة مع كل رمية.'], activity: 'none', specialist: true }
};
const fake = http.createServer(async (q, s) => {
  let raw = ''; for await (const c of q) raw += c;
  calls.push(raw); await wait(700);
  if (mode === 'down') { s.writeHead(500); return s.end('{}'); }
  const arabic = /Arabic|العربية|Jordanian/.test(raw) && !/in English/.test(raw);
  s.writeHead(200, { 'content-type': 'application/json' }); s.end(JSON.stringify({ choices: [{ message: { content: JSON.stringify(answers[arabic ? 'ar' : 'en']) } }] }));
});

const jar = {};
async function req(url, opt = {}) {
  const r = await fetch(BASE + url, { ...opt, redirect: 'manual', headers: { ...(opt.headers || {}), cookie: Object.entries(jar).map(([k, v]) => k + '=' + v).join('; ') } });
  for (const c of r.headers.getSetCookie()) { const [kv] = c.split(';'), i = kv.indexOf('='); jar[kv.slice(0, i)] = kv.slice(i + 1); }
  return r;
}

(async () => {
  const port = 9571, dir = path.join(os.tmpdir(), 'edge-d7t-' + process.pid); let edge;
  sql(CLEAN);
  try {
    if (!LIVE) await new Promise(r => fake.listen(5399, r));
    const page = await (await req('/Account/Register')).text(), token = (page.match(/"token":"([^"]+)"/) || page.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/))[1];
    await req('/Account/Register', { method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams({ __RequestVerificationToken: token, FullName: 'Play Parent', Email: 'd7t_p@rafiq.test', Phone: '0791234567', Password: PASS, ConfirmPassword: PASS, Role: 'parent', Terms: 'true' }) });
    const id = sql(`select Id from AspNetUsers where Email='d7t_p@rafiq.test'`);
    sql(`if not exists(select 1 from Families where UserId='${id}') insert Families(Name,CreatedAt,UserId,BillingPaused) values('Play family',sysutcdatetime(),'${id}',0);
      insert Children(Name,DateOfBirth,Gender,BornEarly,CreatedAt,FamilyId,ClientId,UpdatedAt,ResponsibilityHold)
      select N'Sami',dateadd(month,-38,cast(getdate() as date)),'male',0,sysutcdatetime(),FamilyId,'child_d7t',sysutcdatetime(),0 from Families where UserId='${id}'`);

    edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--no-first-run', '--user-data-dir=' + dir, '--remote-debugging-port=' + port, 'about:blank'], { stdio: 'ignore' });
    for (let i = 0; i < 40; i++) { try { await fetch(`http://127.0.0.1:${port}/json/version`); break; } catch { await wait(250); } }
    const tab = await (await fetch(`http://127.0.0.1:${port}/json/new?about:blank`, { method: 'PUT' })).json(), ws = new WebSocket(tab.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
    let n = 0; const open = {}, errors = [];
    ws.onmessage = m => { const d = JSON.parse(m.data); if (d.method === 'Runtime.exceptionThrown') errors.push(d.params.exceptionDetails.exception?.description?.slice(0, 200)); open[d.id]?.(d); };
    const c = (method, params = {}) => new Promise(r => { open[++n] = d => r(d.result || {}); ws.send(JSON.stringify({ id: n, method, params })); });
    const ev = async e => { const r = await c('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true }); return r.result?.value ?? r.exceptionDetails?.exception?.description; };
    const until = async (e, ms = 12000) => { for (const end = Date.now() + ms; Date.now() < end;) { if (await ev(`!!(${e})`) === true) return true; await wait(120); } return false; };
    const size = (w, h) => c('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 1.5, mobile: w < 700 });
    const pic = async name => { if (!PICS) return; await wait(500); fs.writeFileSync(path.join(PICS, name + '.jpg'), Buffer.from((await c('Page.captureScreenshot', { format: 'jpeg', quality: 82 })).data, 'base64')); };
    const go = async url => { await c('Page.navigate', { url: BASE + url }); await wait(300); await until(`document.readyState==='complete'`); };
    await c('Page.enable'); await c('Runtime.enable'); await c('Network.enable'); await size(1440, 900);
    for (const [name, value] of Object.entries(jar)) await c('Network.setCookie', { name, value, url: BASE });
    const lang = l => ev(`(window.RafiqLanguage||window.RafiqHomeI18n).setLanguage('${l}')`), mood = m => c('Network.setCookie', { name: 'rafiqMode', value: m, url: BASE });
    const press = sel => ev(`document.querySelector(${JSON.stringify(sel)}).click()`);
    const finish = async () => { await go('/Parent/DailyActivity'); await until(`document.querySelector('.pt-card')`); await ev(`document.querySelector('.pt-card[data-screen=step]') && [...document.querySelectorAll('.pt-link')].at(-1).click()`); return until(`document.querySelector('.pt-card[data-screen=finish]')`); };
    const write = t => ev(`{const a=document.getElementById('playNote');a.value=${JSON.stringify(t)};a.dispatchEvent(new Event('input'))}`);
    const chip = k => ev(`{const b=document.querySelector('[data-noticed=${k}]');if(b.getAttribute('aria-pressed')!=='true')b.click()}`), unchip = () => ev(`document.querySelectorAll('.pt-chip[aria-pressed=true]').forEach(b=>b.click())`);
    const save = () => press('.pt-foot .screen-flow-primary'), text = () => ev(`document.querySelector('.gj-rafiq')?.innerText||''`), done = `document.querySelector('.pt-card[data-screen=done]')`, answered = `document.querySelector('.gj-rafiq li')`;

    check('the activity opens on the question', await finish(), await ev('location.pathname+document.body.innerText.slice(0,200)'));
    await lang('en'); await press('[data-outcome=tried]'); await chip('smiled'); await chip('led');
    check('the page says Rafiq reads it, before Save', /AI service/.test(await ev(`document.querySelector('.pt-card').innerText`)));
    if (LIVE) {
      for (const [l, t] of [['en', 'We rolled the ball. He said "ball" by himself, but when I asked him to say "I want the ball" he got upset and left.'], ['ar', 'لعبنا بالكرة، وحكى «طابة» لحاله، بس لما طلبت منه يحكي «بدي الطابة» زعل وترك اللعبة.']]) {
        await finish(); await lang(l); await wait(300); await press('[data-outcome=tried]'); await write(t); const at = Date.now(); await save();
        check(`${l}: the site's AI answers`, await until(answered, 30000), await text()); console.log((Date.now() - at) + ' ms\n' + await text()); await pic('live-' + l);
      }
    } else {
      await write('He said ball by himself.'); await pic('form'); await save();
      check('saved, and Rafiq is reading', await until(`document.querySelector('.gj-rafiq.is-waiting')`) && await ev(`!!${done}`));
      check('the answer appears by itself', await until(answered), await text());
      check('it has the steps, the specialist and the reminder', /three seconds/.test(await text()) && /Talk to a specialist/.test(await text()) && /not a diagnosis/.test(await text()), await text());
      check('Rafiq got the note and the ticked boxes, not the name', /He said ball/.test(calls[0]) && /smiled or laughed, led the play/.test(calls[0]) && !/Sami|d7t_p/.test(calls[0]), String(calls[0]).slice(-600));
      check('the note and the answer are in the database', sql(`select count(*) from NoteReplies r join Observations o on o.ObservationId=r.ObservationId join Children c on c.ChildId=o.ChildId where c.ClientId='child_d7t'`) === '1');
      await pic('done');
      await lang('ar'); await wait(400);
      check('in the other language there is a button instead', /شو بينصحنا رفيق/.test(await ev(`document.querySelector('.pt-card').innerText`)));
      await ev(`[...document.querySelectorAll('.pt-link')].at(-1).click()`); check('and it answers in Arabic', await until(answered) && /ثلاث ثواني/.test(await text()), await text()); await pic('done-ar');
      await size(390, 844); await pic('phone-ar'); check('nothing sticks out on a phone', await ev('document.documentElement.scrollWidth<=innerWidth'));
      await go('/Parent/Milestones'); check('the growth journal shows the same answer', await until(answered) && /ثلاث ثواني/.test(await text()), await text()); await size(1440, 900); await pic('journal');

      await lang('en'); calls = []; await finish(); await unchip(); await write(''); await save(); await until(done); await wait(900);
      check('nothing written or ticked: saved without asking the AI', calls.length === 0 && await text() === '');
      mode = 'down'; await finish(); await write('She did not like the noise.'); await save();
      check('when the AI is off the note is saved and can be tried again', await until(`document.querySelector('.gj-rafiq .gj-link')`, 20000) && /Your note is saved/.test(await text()) && sql(`select count(*) from Observations o join Children c on c.ChildId=o.ChildId where c.ClientId='child_d7t' and o.Text like '%noise%'`) === '1', await text());
      mode = 'ok'; await press('.gj-rafiq .gj-link'); check('trying again answers', await until(answered));
      calls = []; await finish(); await write('He is choking and cannot breathe'); await save();
      check('danger words: call 911, no AI asked', await until(`document.querySelector('.gj-rafiq.is-urgent')`) && /911/.test(await text()) && calls.length === 0, await text());
      await mood('dark'); await finish(); await chip('smiled'); await pic('form-dark'); await write('He laughed a lot today.'); await save(); check('dark mode answers too', await until(answered)); await pic('done-dark');
    }
    check('no script errors', errors.length === 0, errors.join(' | '));
  } catch (e) { check('finished without an error', false, e.stack); }
  finally { edge?.kill(); fake.close(); check('test family deleted', sql(CLEAN).endsWith('0')); await wait(400); try { fs.rmSync(dir, { recursive: true, force: true }); } catch { /* Edge may still hold a file. */ } }
  console.log(`${pass} passed, ${fail} failed`); process.exit(fail ? 1 : 0);
})();
