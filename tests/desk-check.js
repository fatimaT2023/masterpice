// Bookings, finance, support, comments, the assistant rules and the content of the administrator.
// Run from the root of the repository with the site on http://localhost:5391. Uses temporary accounts and removes them.
// "node tests/desk-check.js keep" leaves its data in place to look at the pages; "clean" removes it.
const { execFileSync } = require('child_process');
const B = 'http://localhost:5391', PASS = 'Day3Test2026', mail = n => `d7w_${n}@rafiq.test`;
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-b', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
let ok = 0, bad = 0;
const check = (name, yes, more = '') => { yes ? ok++ : bad++; console.log(yes ? 'ok  ' : 'FAIL', name, yes ? '' : more); };
const them = `(select Id from AspNetUsers where Email like 'd7w[_]%@rafiq.test')`, homes = `(select FamilyId from Families where UserId in ${them})`;
const clean = () => sql(`delete ConcernChecks where ChildId in (select ChildId from Children where FamilyId in ${homes}); delete AiChatMessages where UserId in ${them}; delete NoteReplies where ObservationId in (select ObservationId from Observations where ChildId in (select ChildId from Children where FamilyId in ${homes})); delete Observations where ChildId in (select ChildId from Children where FamilyId in ${homes}); delete TicketMessages where TicketId in (select TicketId from SupportTickets where UserId in ${them}); delete SupportTickets where UserId in ${them}; delete PostReactions where CommentId in (select CommentId from PostComments where UserId in ${them}); delete PostComments where UserId in ${them};
  delete Payments where UserId in ${them}; delete Notifications where ChildId in (select ChildId from Children where FamilyId in ${homes}); delete Bookings where UserId in ${them};
  delete Milestones where TextEn like 'D7W%'; delete Activities where TitleEn like 'D7W desk%'; delete Vaccines where NameEn like 'D7W%'; delete AiKnowledgeEntries where UserId in ${them}; delete AiSafetyRules where UserId in ${them}; delete AdminActions where UserId in ${them} or TargetUserId in ${them}; delete Notifications where UserId in ${them}; delete Subscriptions where FamilyId in ${homes};
  delete Children where FamilyId in ${homes}; delete FamilyMembers where UserId in ${them} or FamilyId in ${homes}; delete Families where UserId in ${them}; delete AspNetUserRoles where UserId in ${them}; delete AspNetUsers where Email like 'd7w[_]%@rafiq.test'`);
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

const mode = process.argv[2];
(async () => {
  clean();
  if (mode === 'clean') return console.log('left ' + sql("select count(*) from AspNetUsers where Email like 'd7w[_]%'"));
  try {
    for (const n of ['admin', 'family']) await new Person().join(n);
    const A = id('admin'), F = id('family');
    sql(`delete AspNetUserRoles where UserId='${A}'; insert AspNetUserRoles(UserId,RoleId) select '${A}',Id from AspNetRoles where NormalizedName='ADMIN'`);
    if (!sql(`select FamilyId from Families where UserId='${F}'`)) sql(`insert Families(Name,UserId,CreatedAt) values('Desk family','${F}',getutcdate())`);
    sql(`insert Children(ClientId,Name,DateOfBirth,Gender,FamilyId,BornEarly,ResponsibilityHold,CreatedAt,UpdatedAt) select 'child_d7w','Kid','2022-01-01','male',FamilyId,0,0,getutcdate(),getutcdate() from Families where UserId='${F}'`);
    const book = (key, days, state, pay) => sql(`insert Bookings(SessionDate,SessionTime,ConsultationType,Status,Price,CreatedAt,ChildId,UserId,SpecialistId,ClientId,DataJson,UpdatedAt)
      select cast(dateadd(day,${days},getdate()) as date),'03:0${key}','online','${state}',25,getutcdate(),ChildId,'${F}',(select top 1 SpecialistId from Specialists where VerificationStatus='approved' order by SpecialistId),'bk_d7w${key}','{}',getutcdate() from Children where ClientId='child_d7w';` +
      (pay ? `insert Payments(Amount,Currency,Status,CommissionRate,Commission,SpecialistNet,PayoutStatus,PaidAt,BookingId,UserId,Reference) select 25,'JOD','${pay[0]}',0.1,2.5,22.5,'${pay[1]}',getutcdate(),BookingId,'${F}','D7W${key}' from Bookings where ClientId='bk_d7w${key}'` : ''));
    book(1, 40, 'confirmed', ['paid', 'held']); book(2, 41, 'requested'); book(3, -2, 'completed', ['paid', 'pending']); book(4, -3, 'requested'); book(5, -1, 'cancelled', ['refund_pending', 'blocked']);
    const ticket = (n, subject, body) => sql(`insert SupportTickets(Category,Subject,Status,CreatedAt,UpdatedAt,UserId,ClientId,Email,Name,RequesterRole) values('booking',N'${subject}','new',getutcdate(),getutcdate(),'${F}','tk_d7w${n}','${mail('family')}','Accounts family','parent');
      insert TicketMessages(Body,CreatedAt,TicketId,UserId,AuthorRole) select N'${body}',getutcdate(),TicketId,'${F}','parent' from SupportTickets where ClientId='tk_d7w${n}'`);
    ticket(1, 'I cannot change my appointment', 'Hello, I booked for Thursday and I need another day. How do I change it?'); ticket(2, 'Payment question', 'Was my payment received?');
    sql(`insert PostComments(ClientId,PostId,UserId,Body,ShowName,CreatedAt) select 'pc_d7w',(select top 1 PostId from SpecialistPosts where HiddenAt is null order by PostId),'${F}','Desk words nobody else writes',1,getutcdate();
      insert PostReactions(PostId,CommentId,UserId,Kind,CreatedAt) select PostId,CommentId,'${F}','report',getutcdate() from PostComments where ClientId='pc_d7w'`);
    if (mode === 'keep') sql(`insert AiKnowledgeEntries(ClientId,Title,Content,Audience,IsActive,UpdatedAt,CreatedAt,UserId) values('k_d7w1',N'وقت الشاشة · Screen time',N'قبل عمر السنتين بنفضّل بدون شاشات، إلا مكالمات الفيديو مع العائلة. بعدها ساعة باليوم مع حدا من الأهل.','parents',1,getutcdate(),getutcdate(),'${A}'),('k_d7w2','Tantrums','Stay close and calm. Name the feeling in a few words, then offer two simple choices.','parents',0,getutcdate(),getutcdate(),'${A}');
      insert AiSafetyRules(ClientId,Title,TriggerText,Response,Action,Severity,IsActive,UpdatedAt,CreatedAt,UserId) values('s_d7w',N'ابتلاع بطارية · Swallowed battery',N'بلع بطارية'+char(10)+'swallowed a battery',N'توجّهوا إلى الطوارئ فورًا أو اتصلوا على 911.','emergency','critical',1,getutcdate(),getutcdate(),'${A}')`);
    if (mode === 'keep') sql(`insert Milestones(MilestoneKey,AgeMonths,Area,TextEn,TextAr,IsHidden) values('own-d7w',48,'social','D7W waits for a turn in a game',N'بيستنى دوره باللعبة',0);
      insert Activities(ActivityKey,TitleEn,TitleAr,MinAgeMonths,MaxAgeMonths,IsPaused,Skill,HowEn,HowAr,NeedsEn,NeedsAr) values('own-d7w','D7W desk market',N'سوق الخضرا بالبيت',48,72,0,'creativity','Put three vegetables on the table.'+char(10)+'Take turns to buy and sell.',N'حطّوا ثلاث حبات خضرا عالطاولة.'+char(10)+N'تناوبوا على البيع والشرا.','Three vegetables from the kitchen',N'ثلاث حبات خضرا من المطبخ');
      insert Vaccines(ScheduleKey,NameEn,NameAr,DueAgeMonths,DoseNumber,NoteEn,NoteAr,IsHidden) values('own-d7w','D7W desk dose',N'جرعة تجريبية',50,1,'Only a test',N'للتجربة فقط',0)`);
    if (mode === 'keep') return console.log('kept');

    const ad = new Person(); await ad.enter('admin');
    const list = '/Admin/BookingsManagement', state = k => sql(`select Status from Bookings where ClientId='bk_d7w${k}'`), pay = k => sql(`select Status+' '+PayoutStatus from Payments where Reference='D7W${k}'`);
    let p = await ad.go(list);
    check('every session has its menu', p.text.includes('id="do-bk_d7w1"') && p.text.includes('open=cancel'));
    p = await ad.go('/Admin/BookingRecord?id=bk_d7w1&open=cancel');
    check('the session page says what goes back', p.text.includes('The family paid 25 JOD') && p.text.includes('action="/Admin/CancelSession"'));
    check('a finished session cannot be cancelled', !(await ad.go('/Admin/BookingRecord?id=bk_d7w3')).text.includes('action="/Admin/CancelSession"'));
    await ad.send('/Admin/UsersManagement', '/Admin/CancelSession', { id: 'bk_d7w3', reason: 'Trying anyway' });
    check('and the server refuses too', state(3) === 'completed' && pay(3) === 'paid pending');
    await ad.send('/Admin/UsersManagement', '/Admin/CancelSession', { id: 'bk_d7w1', reason: 'no' });
    check('cancelling needs a reason', state(1) === 'confirmed');
    const pa = new Person(); await pa.enter('family');
    await pa.send('/Parent/HelpCenter', '/Admin/CancelSession', { id: 'bk_d7w1', reason: 'Not an administrator' });
    check('a parent cannot use it', state(1) === 'confirmed');
    await ad.send('/Admin/UsersManagement', '/Admin/CancelSession', { id: 'bk_d7w1', reason: 'The specialist is ill' });
    p = await ad.go('/Admin/BookingRecord?id=bk_d7w1');
    check('cancelled, the money waits to go back', state(1) === 'cancelled' && pay(1) === 'refund_pending blocked' && p.text.includes('The RAFIQ team') && p.text.includes('The specialist is ill'));
    check('the family has a notice', sql("select count(*) from Notifications where Type='cancelled' and Body like '%The specialist is ill%' and ChildId=(select ChildId from Children where ClientId='child_d7w')") === '1');
    await ad.send('/Admin/UsersManagement', '/Admin/CancelSession', { id: 'bk_d7w4', reason: 'Nobody answered it' });
    check('an unpaid one costs nothing', state(4) === 'cancelled' && sql("select count(*) from Payments where Reference='D7W4'") === '0');
    p = await ad.go('/Admin/BillingManagement');
    check('finance opens on what waits', p.text.includes('Record the refund') && p.text.includes('Adding up for the next transfer') && !p.text.includes('RecordTransfer'));
    await ad.send('/Admin/UsersManagement', '/Admin/RecordRefund', { session: 'bk_d7w1' });
    check('the refund is recorded', pay(1) === 'refunded void');

    p = await ad.go('/Admin/SupportRequests?ticket=tk_d7w1');
    check('a request leads to the account', p.text.includes('/Admin/UserAccount?id=' + F));
    await ad.send('/Admin/UsersManagement', '/Admin/ReplyTicket', { id: 'tk_d7w1', text: 'Open Bookings and choose another time.', solve: 'true' });
    await ad.send('/Admin/UsersManagement', '/Admin/ReplyTicket', { id: 'tk_d7w2', text: 'Yes, we have it.' });
    const tk = n => sql(`select Status from SupportTickets where ClientId='tk_d7w${n}'`);
    check('send and solve, or only send', tk(1) === 'resolved' && tk(2) === 'in_progress', tk(1) + ' ' + tk(2));

    p = await ad.go('/Admin/Comments?view=all&q=nobody else');
    check('comments can be searched', p.text.includes('Desk words') && (p.text.match(/<blockquote/g) || []).length === 1);
    check('a report shows on its comment', (await ad.go('/Admin/Comments?view=reported')).text.includes('1 report'));
    check('nothing found is said', (await ad.go('/Admin/Comments?view=all&q=zzzzqq')).text.includes('Nothing matches'));
    await ad.send('/Admin/UsersManagement', '/Admin/SetComment', { id: 'pc_d7w', hide: 'true', reason: 'Only a test' });
    check('hidden with its reason', (await ad.go('/Admin/Comments?view=hidden')).text.includes('Only a test'));

    const RULES = '/Admin/AiGovernance?view=rules', TOPICS = '/Admin/AiGovernance', one = q => sql(`select ${q}`);
    check('a suggestion fills the title', (await ad.go('/Admin/AiGovernance?edit=new&title=Sleep%20test')).text.includes('value="Sleep test"'));
    await ad.send(TOPICS, '/Admin/SaveTopic', { title: 'D7W topic', text: 'Words of the desk check only.', audience: 'admins', on: 'true' });
    await ad.send(TOPICS, '/Admin/SaveRule', { title: 'D7W rule', words: 'zzd7wword', response: 'An answer of the desk check.', level: 'professional', on: 'true' });
    const T = one("EntryId from AiKnowledgeEntries where Title='D7W topic'"), R = one("RuleId from AiSafetyRules where Title='D7W rule'");
    const trial = async () => (await ad.go(RULES + '&say=zzd7wword')).text.includes('data-by="rule"');
    check('a rule answers its words', await trial());
    // What the family reads everywhere is the rule's own text (exact words, so no model is asked).
    const page = await pa.go('/Parent/AiAssistant'), token = page.text.match(/"token":"([^"]+)"/)[1];
    const tell = async (path, fields) => { const f = new FormData(); f.set('__RequestVerificationToken', token); for (const [k, v] of Object.entries(fields)) f.set(k, v); try { return JSON.parse((await pa.go(path, f)).text); } catch { return {}; } };
    const heard = await tell('/parent/ai/concern-listen', { childId: 'child_d7w', text: 'He said zzd7wword today', lang: 'en' });
    check('"I have a concern" gives the rule', heard.rule === 'An answer of the desk check.' && heard.urgent === false, JSON.stringify(heard));
    sql(`insert Observations(ClientId,ObservationType,Text,CreatedAt,UpdatedAt,ChildId) select 'note_d7w','observation','He said zzd7wword today',getutcdate(),getutcdate(),ChildId from Children where ClientId='child_d7w'`);
    const noted = await tell('/parent/ai/note-reply', { noteId: 'note_d7w', lang: 'en' });
    check('a note gives the rule', noted.rule === 'An answer of the desk check.', JSON.stringify(noted));
    sql(`update AiSafetyRules set TriggerText=N'أكل دبوسة' where RuleId=${R}`);
    check('letters may be written another way', (await ad.go(RULES + '&say=' + encodeURIComponent('ابني اكل دبوسه'))).text.includes('data-by="rule"'));
    sql(`update AiSafetyRules set TriggerText='zzd7wword' where RuleId=${R}`);
    await ad.send(TOPICS, '/Admin/SetTopic', { id: T, on: 'false' }); await ad.send(TOPICS, '/Admin/SetRule', { id: R, on: 'false' });
    check('turned off from the list', one(`IsActive from AiKnowledgeEntries where EntryId=${T}`) === '0' && one(`IsActive from AiSafetyRules where RuleId=${R}`) === '0' && !(await trial()));
    await pa.send('/Parent/HelpCenter', '/Admin/SetRule', { id: R, on: 'true' });
    check('a parent cannot turn it on', one(`IsActive from AiSafetyRules where RuleId=${R}`) === '0');
    await ad.send(TOPICS, '/Admin/SetRule', { id: R, on: 'true' });
    check('and on again', await trial());
    await ad.send(TOPICS, '/Admin/DeleteTopic', { id: T }); await ad.send(TOPICS, '/Admin/DeleteRule', { id: R });
    check('deleted from the list', one("count(*) from AiKnowledgeEntries where Title='D7W topic'") === '0' && !(await trial()));

    // Content: what the administrator adds for an age reaches the families' pages.
    const save = x => ad.send(TOPICS, '/Admin/SaveContent', x), act = (what, x) => ad.send(TOPICS, '/Admin/' + what, x), at = a => ad.go('/Admin/ContentManagement?age=' + a).then(r => r.text);
    const values = async page => JSON.parse((await pa.go('/Parent/' + page)).text.match(/RafiqServerData\s*=\s*(\{.*?\});?\s*<\/script>/s)?.[1] || '{}').values || {};
    await save({ Kind: 'skill', English: 'D7W desk skill', Arabic: 'مهارة فحص', From: '48', Area: 'social' });
    await save({ Kind: 'play', English: 'D7W desk play', Arabic: 'لعبة فحص', From: '48', Before: '60', Area: 'thinking', MoreEnglish: 'First step\nSecond step', MoreArabic: 'الخطوة الأولى\nالخطوة الثانية' });
    await save({ Kind: 'vaccine', English: 'D7W desk dose', Arabic: 'جرعة فحص', From: '50' });
    check('a vaccine needs the tick', one("count(*) from Vaccines where NameEn='D7W desk dose'") === '0');
    await save({ Kind: 'vaccine', English: 'D7W desk dose', Arabic: 'جرعة فحص', From: '50', Checked: 'true' });
    const S = one("MilestoneKey from Milestones where TextEn='D7W desk skill'"), P = one("ActivityKey from Activities where TitleEn='D7W desk play'"), V = one("ScheduleKey from Vaccines where NameEn='D7W desk dose'");
    let four = await at(48);
    check('the three are at their age', ['skill', 'play', 'dose'].every(x => four.includes('D7W desk ' + x)) && !(await at(36)).includes('D7W desk'));
    check('a wrong age range is refused', (await save({ Kind: 'play', Key: P, English: 'D7W desk play', Arabic: 'لعبة فحص', From: '60', Before: '48', Area: 'thinking', MoreEnglish: 'First step', MoreArabic: 'الخطوة الأولى' })).status === 200 && one(`MinAgeMonths from Activities where ActivityKey='${P}'`) === '48');
    const shown = async () => { const v = await values('Health'); return [(await pa.go('/Parent/Milestones')).text.includes(S), v.rafiqPlayIdeas?.includes(P) && !v.rafiqPausedActivities?.includes(P), JSON.parse(v.rafiqVaccines || '[]').some(d => d.key === V && !d.off)].join(); };
    check('families get the three', await shown() === 'true,true,true', await shown());
    for (const [kind, key] of [['skill', S], ['play', P], ['vaccine', V]]) await act('SetContent', { kind, key, on: 'false', age: '48' });
    check('turned off, families do not', await shown() === 'false,false,false', await shown());
    const offList = (await ad.go('/Admin/ContentManagement?view=off')).text;
    check('they are in the list of what is off', ['skill', 'play', 'dose'].every(x => offList.includes('D7W desk ' + x)));
    await pa.send('/Parent/HelpCenter', '/Admin/DeleteContent', { kind: 'skill', key: S });
    check('a parent cannot delete content', one(`count(*) from Milestones where MilestoneKey='${S}'`) === '1');
    await act('DeleteContent', { kind: 'vaccine', key: 'bcg' });
    check('an original one is never deleted', one("count(*) from Vaccines where ScheduleKey='bcg'") === '1');
    for (const [kind, key] of [['skill', S], ['play', P], ['vaccine', V]]) await act('DeleteContent', { kind, key, age: '48' });
    check('the three are deleted', !(await at(48)).includes('D7W desk') && one("count(*) from Activities where TitleEn like 'D7W%'") === '0');
    const first = one("TitleEn from Activities where ActivityKey='moment-0-0'");
    try { await save({ Kind: 'play', Key: 'moment-0-0', English: 'D7W other name', Arabic: 'اسم ثاني', From: '0', Before: '4', Area: 'social', MoreEnglish: 'Another step', MoreArabic: 'خطوة ثانية' }); check('an original idea can change', (await values('Activities')).rafiqPlayIdeas?.includes('D7W other name')); }
    finally { await act('RestoreContent', { kind: 'play', key: 'moment-0-0', age: '0' }); }
    check('and come back', one("TitleEn from Activities where ActivityKey='moment-0-0'") === first && (await values('Activities')).rafiqPlayIdeas === '[]');
  } catch (e) { bad++; console.log('FAIL', e); }
  finally { if (mode !== 'keep') { clean(); console.log(`${ok} passed, ${bad} failed; left ${sql("select count(*) from AspNetUsers where Email like 'd7w[_]%'")}`); } }
})();
