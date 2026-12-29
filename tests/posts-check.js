// Posts on a specialist's profile, their likes and comments, certificates, and the look they chose for it, tried on the running site (http://localhost:5391) with the seeded accounts and a temporary administrator.
// Everything it writes is deleted at the end.   node tests/posts-check.js
const fs = require('fs'), path = require('path'), { execFileSync } = require('child_process');
const BASE = process.env.BASE || 'http://localhost:5391', site = path.join(__dirname, '../MasterpieceMVC'), ADMIN = 'd7m_posts@rafiq.test', TAG = 'posts-check';
const seed = JSON.parse(fs.readFileSync(path.join(site, 'appsettings.Development.json'), 'utf8').replace(/^\uFEFF/, '')).Seed;
const sql = q => execFileSync('sqlcmd', ['-S', '.', '-d', 'RafiqDB', '-E', '-I', '-b', '-h', '-1', '-W', '-Q', 'set nocount on; ' + q], { encoding: 'utf8' }).trim();
let good = 0, bad = 0; const check = (name, ok, seen = '') => { ok ? good++ : bad++; console.log((ok ? 'ok   ' : 'FAIL ') + name + (ok ? '' : '  ' + seen)); };

function browser() {
  const jar = new Map();
  const send = async (url, options = {}) => {
    const r = await fetch(BASE + url, { redirect: 'manual', ...options, headers: { cookie: [...jar].map(x => x.join('=')).join('; ') } });
    for (const c of r.headers.getSetCookie()) { const [pair] = c.split(';'), i = pair.indexOf('='); jar.set(pair.slice(0, i), pair.slice(i + 1)); } return r;
  };
  const text = async url => (await send(url)).text();
  const token = html => (html.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/) || html.match(/"token":"([^"]+)"/) || [])[1];
  const post = async (page, url, fields) => {
    const body = new FormData(); body.set('__RequestVerificationToken', token(await text(page))); for (const [k, v] of Object.entries(fields)) v instanceof Blob ? body.set(k, v, 'picture.png') : body.set(k, v);
    const r = await send(url, { method: 'POST', body }); return { status: r.status, to: r.headers.get('location') || '', html: await r.text() };
  };
  return { send, text, post, login: (Email, Password) => post('/Account/Login', '/Account/Login', { Email, Password }) };
}
const mine = () => sql(`select ClientId from SpecialistPosts where Title like '${TAG}%'`);
// The look is plain ASCII in the database (other letters are \u....), so it can be put aside and put back.
const look = () => sql("select isnull(cast(LookJson as varchar(1000)),'') from Specialists where ClientId='specialist_1'"), setLook = json => sql(`update Specialists set LookJson=${json ? "'" + json.replace(/'/g, "''").replace(/"/g, "'+char(34)+'") + "'" : 'null'} where ClientId='specialist_1'`);
const adminId = `(select Id from AspNetUsers where Email='${ADMIN}')`;
function clean() {
  const posts = `(select PostId from SpecialistPosts where Title like '${TAG}%')`;
  sql(`delete n from Notifications n join PostComments c on n.Link like '%#c-' + c.ClientId where c.PostId in ${posts}; delete PostReactions where PostId in ${posts}; delete PostComments where PostId in ${posts} and ParentId is not null; delete PostComments where PostId in ${posts};  delete SpecialistPosts where Title like '${TAG}%'; delete AdminActions where UserId in ${adminId}; delete Notifications where UserId in ${adminId}; delete FamilyMembers where UserId in ${adminId}; delete Families where UserId in ${adminId}; delete AspNetUserRoles where UserId in ${adminId}; delete AspNetUsers where Email='${ADMIN}'`);
}

(async () => {
  clean(); sql("if object_id('tmp_posts_check') is not null drop table tmp_posts_check; select SpecialistId, Bio, ExperienceYears, SessionFee, OffersOnline, OffersInPerson, ProfileJson, PostsSeenAt into tmp_posts_check from Specialists where ClientId='specialist_1'"); const lookBefore = look(); setLook(''); const profile = '/Parent/SpecialistProfile?specialist=specialist_1', page = '/Specialist/Posts';
  const doctor = browser(), parent = browser(), admin = browser(), guest = browser();
  const pictures = path.join(site, 'App_Data/posts', sql("select SpecialistId from Specialists where ClientId='specialist_1'")), files = () => fs.existsSync(pictures) ? fs.readdirSync(pictures).length : 0, before = files();
  try {
    await Promise.all([doctor.login(seed.Specialist.Email, seed.Specialist.Password), parent.login(seed.Parent.Email, seed.Parent.Password)]);
    await browser().post('/Account/Register', '/Account/Register', { FullName: 'Posts Check', Email: ADMIN, Phone: '0791234567', Password: 'Day3Test2026', ConfirmPassword: 'Day3Test2026', Role: 'parent', Terms: 'true' });
    sql(`delete AspNetUserRoles where UserId in ${adminId}; insert AspNetUserRoles(UserId,RoleId) select ${adminId},Id from AspNetRoles where NormalizedName='ADMIN'`);
    await admin.login(ADMIN, 'Day3Test2026');

    const png = new Blob([Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64')], { type: 'image/png' });
    const form = { Type: 'tip', Title: TAG + ' <b>one</b>', Text: 'A text long enough to be saved.', Safe: 'true' };
    const refused = async (name, change) => { const r = await doctor.post(page, page, { ...form, ...change }); check('refused: ' + name, r.status === 200 && r.html.includes('is-problem') && !mine(), r.status); };
    await refused('no title', { Title: ' ' }); await refused('text too long', { Text: 'x'.repeat(1001) }); await refused('unknown kind', { Type: 'other' }); await refused('not confirmed safe', { Safe: 'false' });
    await refused('video without a link', { Type: 'video' }); await refused('javascript: link', { Type: 'video', Video: 'javascript:alert(1)' }); await refused('a file that is not a picture', { Picture: new Blob(['<svg onload=alert(1)>'], { type: 'image/png' }) });

    let r = await doctor.post(page, page, { ...form, Picture: png, Colour: 'plum', Figure: 'crawl" onload=1' }); const id = mine(); check('post saved with a picture', r.status === 302 && /^[0-9a-f]{32}$/.test(id) && files() === before + 1, r.status + ' ' + id);
    let html = await parent.text(profile); check('the family sees it, with the text made safe', html.includes('post-' + id) && html.includes('&lt;b&gt;one') && !html.includes('<b>one'));
    check('review shown without the family\'s name', html.includes('pp-said') && !/class="pp-said"[\s\S]*?<\/ul>/.exec(html)[0].includes(sql("select u.FullName from AspNetUsers u where u.Email='" + seed.Parent.Email + "'")));
    check('chosen colour kept, unknown figure dropped', sql(`select Colour + '|' + isnull(Figure,'-') from SpecialistPosts where ClientId='${id}'`) === 'plum|-');
    r = await parent.send('/files/post/' + id); check('the family opens the picture', r.status === 200 && r.headers.get('content-type') === 'image/png' && r.headers.get('x-content-type-options') === 'nosniff');
    check('a visitor cannot', (await guest.send('/files/post/' + id)).status !== 200);
    { const seen = await doctor.text(page), family = await parent.text(profile);
      check('the specialist writes on the same profile families see', ['class="pp-card"', 'id="post-' + id, 'id="part-reviews"', 'id="write"'].every(x => seen.includes(x)) && seen.includes('/Specialist/Posts?edit=' + id));
      check('families get no writing box, edit or delete', !/id="write"|pc-menu|\/Specialist\//.test(family) && !seen.includes('/Parent/'));
      check('edit opens the box with the post', /id="write" open/.test(await doctor.text(page + '?edit=' + id))); }
    check('a parent cannot open the writing page', (await parent.send(page)).status !== 200);
    r = await parent.post(profile, '/Admin/SetPost', { id: 'specialist_1', post: id, hide: 'true', reason: 'not allowed' }); check('a parent cannot hide a post', sql(`select count(*) from SpecialistPosts where ClientId='${id}' and HiddenAt is null`) === '1', r.status);
    r = await doctor.post(page, page, { ...form, Id: 'someone-elses-post' }); check('a post that is not theirs is refused', r.status === 200 && r.html.includes('is-problem'));
    r = await doctor.post(page, page, { ...form, Id: id, Title: TAG + ' two' }); check('edit keeps the picture', r.status === 302 && sql(`select Title + '|' + iif(MediaUrl is null,'0','1') from SpecialistPosts where ClientId='${id}'`) === TAG + ' two|1');

    const design = '/Specialist/ProfileLook', chosen = { Colour: 'coral', Cover: 'waves', Shape: 'arch', Place: 'top', Posts: 'feed', Tiles: 'one', First: 'papers', Welcome: ' Hello <i>all</i> ', Pinned: id };
    check('the look page shows a preview', /class="pp-room" inert/.test(await doctor.text(design)));
    r = await doctor.post(design, design, chosen); html = await parent.text(profile);
    check('the family sees the chosen look', r.status === 302 && ['colour="coral"', 'cover="waves"', 'shape="arch"', 'place="top"', 'posts="feed"', 'tiles="one"'].every(x => html.includes('data-' + x)) && /value="papers" checked/.test(html), r.status);
    check('welcome line made safe', html.includes('Hello &lt;i&gt;all&lt;/i&gt;') && !html.includes('<i>all'));
    check('the pinned post comes first', html.match(/data-post="([^"]+)"/)[1] === id);
    check('the price and reviews still show', html.includes('pp-nums') && html.includes('pp-sum'));
    r = await doctor.post(design, design, { ...chosen, Colour: 'red;}body{display:none', Pinned: 'someone-elses-post' }); html = await parent.text(profile);
    check('unknown colour and post become the usual', html.includes('data-colour="family"') && !html.includes('display:none') && look().includes('"Pinned":null'));
    r = await doctor.post(design, design, { ...chosen, Welcome: 'x'.repeat(91) }); check('refused: a long welcome line', r.status === 200 && r.html.includes('is-problem'));
    r = await doctor.post(design, design, { ...chosen, Cover: 'photo' }); check('refused: a picture cover without a picture', r.status === 200 && r.html.includes('is-problem'));
    r = await doctor.post(design, design, { ...chosen, Picture: new Blob(['<svg onload=alert(1)>'], { type: 'image/png' }) }); check('refused: a cover that is not a picture', r.status === 200 && r.html.includes('is-problem') && files() === before + 1);
    r = await doctor.post(design, design, { ...chosen, Picture: png }); check('cover picture saved', r.status === 302 && files() === before + 2 && (await parent.text(profile)).includes('data-cover="photo"'));
    await doctor.post(design, design, { ...chosen, Cover: 'photo', Picture: png }); check('a new cover replaces the old file', files() === before + 2);
    check('the family opens the cover, a visitor cannot', (await parent.send('/files/cover/specialist_1')).status === 200 && (await guest.send('/files/cover/specialist_1')).status !== 200);
    check('a parent cannot open the look page', (await parent.send(design)).status !== 200);
    await parent.post(profile, '/Admin/RemoveCover', { id: 'specialist_1' }); check('a parent cannot remove a cover', files() === before + 2);

    // ----- likes and comments -----
    const q = parts => '?post=' + id + '&' + parts, count = where => sql(`select count(*) from PostReactions r join SpecialistPosts p on p.PostId=r.PostId where p.ClientId='${id}' and ${where}`);
    const last = () => sql(`select top 1 c.ClientId from PostComments c join SpecialistPosts p on p.PostId=c.PostId where p.ClientId='${id}' order by c.CommentId desc`), all = () => +sql(`select count(*) from PostComments c join SpecialistPosts p on p.PostId=c.PostId where p.ClientId='${id}'`);
    const say = (who, from, fields) => who.post(from, '/PostTalk/Write', { Post: id, Named: 'false', ...fields }), motherName = sql("select FullName from AspNetUsers where Email='" + seed.Parent.Email + "'");
    r = await parent.post(profile, '/PostTalk/React' + q('kind=like'), {}); check('like', r.status === 302 && count("Kind='like'") === '1');
    await parent.post(profile, '/PostTalk/React' + q('kind=like'), {}); check('the same button takes it back', count("Kind='like'") === '0');
    await parent.post(profile, '/PostTalk/React' + q('kind=save'), {}); check('saved posts page', (await parent.text('/Parent/SavedPosts')).includes('talk-' + id));
    check('unknown reaction refused', (await parent.post(profile, '/PostTalk/React' + q('kind=love'), {})).status === 404);
    check('a visitor cannot like', !/^\/Parent/.test((await guest.post('/Account/Login', '/PostTalk/React' + q('kind=like'), {})).to) && count("Kind='like'") === '0');
    await say(parent, profile, { Text: ' ' }); await say(parent, profile, { Text: 'x'.repeat(501) }); check('empty and long comments refused', all() === 0);
    r = await say(parent, profile, { Text: 'He is not breathing' }); check('danger words: call 911, nothing posted', all() === 0 && (await parent.text(profile)).includes('911'));
    await say(parent, profile, { Text: 'An anonymous <b>question</b>' }); const c1 = last(), piece = (h, c) => h.slice(h.indexOf('id="c-' + c), h.indexOf('id="c-' + c) + 900);
    html = await parent.text(profile); check('anonymous comment, text made safe', piece(html, c1).includes('Family of a') && !piece(html, c1).includes(motherName) && html.includes('&lt;b&gt;question'));
    html = await doctor.text(page); check('the specialist does not see the name either', html.includes('c-' + c1) && !piece(html, c1).includes(motherName) && piece(html, c1).includes('pt-new'));
    check('new only until it was opened', !piece(await doctor.text(page), c1).includes('pt-new'));
    await say(parent, profile, { Text: 'With my name', Named: 'true' }); const c2 = last(); check('comment with the name', piece(await parent.text(profile), c2).includes(motherName));
    await say(doctor, page, { Text: 'An answer', Under: c1 }); const c3 = last(); html = await parent.text(profile); check('the specialist answers', piece(html, c3).includes('is-author') || html.includes('id="c-' + c3 + '" class="is-author'));
    check('the parent gets a notice', sql(`select count(*) from Notifications where Link like '%#c-${c3}'`) === '1'); sql(`delete Notifications where Link like '%#c-${c3}'`);
    await say(parent, profile, { Text: 'Under an answer', Under: c3 }); check('answers are one level deep', last() === c3);
    await doctor.post(page, '/PostTalk/Remove' + q('comment=' + c2), {}); check('nobody deletes another person\'s comment', all() === 3);
    await parent.post(profile, '/PostTalk/React' + q('kind=report&comment=' + c3), {}); check('report a comment', count("Kind='report'") === '1');
    check('nobody reports their own', (await parent.post(profile, '/PostTalk/React' + q('kind=report&comment=' + c1), {})).status === 404);
    html = await admin.text('/Admin/Comments?view=all'); check('the administrator sees who wrote', html.includes(motherName) && html.includes('An answer') && (await admin.text('/Admin/Comments')).includes('ad-flag'));
    check('a parent cannot open that page', (await parent.send('/Admin/Comments')).status !== 200);
    await admin.post('/Admin/Comments', '/Admin/SetComment', { id: c3, hide: 'false' }); check('a kept comment loses its reports', count("Kind='report'") === '0' && (await parent.text(profile)).includes('An answer'));
    await admin.post('/Admin/Comments', '/Admin/SetComment', { id: c2, hide: 'true', reason: 'Not kind to others.' }); check('hidden: only its writer reads why', (await parent.text(profile)).includes('Not kind to others.') && !(await doctor.text(page)).includes('With my name'));
    await parent.post(profile, '/PostTalk/Remove' + q('comment=' + c1), {}); html = await parent.text(profile); check('a deleted question leaves its answer', html.includes('This comment was deleted') && html.includes('An answer') && !html.includes('An anonymous'));

    // ----- review with a name, on the profile -----
    sql("update Reviews set ShowName=1, UserId=(select Id from AspNetUsers where Email='" + seed.Parent.Email + "') where ReviewId=(select min(ReviewId) from Reviews)");
    html = await parent.text(profile + '&part=reviews'); check('review with a name', /class="pp-said"[\s\S]*?<\/ul>/.exec(html)[0].includes(motherName) && /value="reviews" checked/.test(html));
    sql('update Reviews set ShowName=0, UserId=null where ReviewId=(select min(ReviewId) from Reviews)');
    r = await parent.post(profile, '/Parent/Review', { specialist: 'specialist_1', booking: 'sample_layan_request', stars: '5' }); check('no review before a session', sql("select count(*) from Reviews r join Bookings b on b.BookingId=r.BookingId where b.ClientId='sample_layan_request'") === '0');

    // the sample request plays a finished session for a moment, then everything goes back
    const lastNote = sql('select isnull(max(NotificationId),0) from Notifications'), rate = f => parent.post(profile, '/Parent/Review', { specialist: 'specialist_1', booking: 'sample_layan_request', ...f });
    const rated = "BookingId in (select BookingId from Bookings where ClientId='sample_layan_request')";
    sql("if object_id('tmp_posts_booking') is not null drop table tmp_posts_booking; select BookingId, Status, DataJson, UpdatedAt into tmp_posts_booking from Bookings where ClientId='sample_layan_request'; update Bookings set Status='completed' where ClientId='sample_layan_request'");
    try {
      check('the form is offered after a session', (await parent.text(profile + '&part=reviews')).includes('action="/Parent/Review"'));
      await rate({ stars: '9', text: 'x' }); check('stars are 1 to 5', sql('select count(*) from Reviews where ' + rated) === '0');
      await rate({ stars: '4', text: TAG + ' kind', named: 'true' }); html = await parent.text(profile + '&part=reviews'); const said = /class="pp-said"[\s\S]*?<\/ul>/.exec(html)[0];
      check('a real review with the name', sql('select concat(Rating,ShowName) from Reviews where ' + rated) === '41' && said.includes(motherName) && said.includes(TAG + ' kind'));
      await rate({ stars: '1' }); check('one review for a session', sql('select concat(count(*),max(Rating)) from Reviews where ' + rated) === '14');
    } finally { sql(`delete Reviews where ${rated}; delete Notifications where NotificationId > ${lastNote}; update b set Status=t.Status, DataJson=t.DataJson, UpdatedAt=t.UpdatedAt from Bookings b join tmp_posts_booking t on t.BookingId=b.BookingId; drop table tmp_posts_booking`); }

    // ----- profile details: one line for each part -----
    { const own = '/Specialist/Profile', now = await doctor.text(own), hid = n => (now.match(new RegExp('name="' + n + '"[^>]*>([^<]*)<')) || [])[1] || '', basic = { Bio: hid('Bio'), Experience: '8', Fee: '25', 'Types[0]': 'online', 'Languages[0]': 'ar' };
      check('details: a line for each part, closed', (now.match(/class="pd-row/g) || []).length === 10 && !/class="pd-row[^>]*\sopen/.test(now) && /pp-fill[\s\S]*2 of 8/.test(now));
      let x = await doctor.post(own, own, { ...basic, Bio: 'short' }); check('a problem keeps the text and opens the parts', x.status === 200 && x.html.includes('is-problem') && x.html.includes('>short<') && /class="pd-row[^>]*\sopen/.test(x.html));
      await doctor.post(own, own, { ...basic, Approach: TAG + ' approach', AgeGroups: '2-6', Duration: '45' }); const then = await doctor.text(own);
      check('saved parts count and reach families', /pp-fill[\s\S]*4 of 8/.test(then) && (await parent.text(profile)).includes(TAG + ' approach')); }

    // ----- certificates -----
    const [years, fee] = sql("select concat(ExperienceYears,'|',SessionFee) from Specialists where ClientId='specialist_1'").split('|'), own = '/Specialist/Profile', html0 = await doctor.text(own), field = n => (html0.match(new RegExp('name="' + n + '"[^>]*>([^<]*)<')) || [])[1] || '';
    const base = { Bio: field('Bio'), Experience: years, Fee: fee, 'Types[0]': 'online', 'Types[1]': 'in-person', 'Languages[0]': 'ar', 'Languages[1]': 'en' };
    r = await doctor.post(own, own, { ...base, 'Certificates[0].Title': TAG, 'Certificates[0].File': new Blob(['nope'], { type: 'image/png' }) }); check('a certificate must be a real picture', r.status === 200 && r.html.includes('is-problem'));
    r = await doctor.post(own, own, { ...base, 'Certificates[0].Title': TAG, 'Certificates[0].File': png }); html = await parent.text(profile); const paper = (html.match(/\/files\/certificate\/[\w\/.-]+/) || [])[0];
    check('certificate picture on the profile', r.status === 302 && !!paper && (await parent.send(paper)).status === 200, r.status + ' ' + paper);
    check('a visitor cannot open it, nor another file through it', (await guest.send(paper)).status !== 200 && (await parent.send(paper.replace(/[^/]+$/, 'x.png'))).status === 404);
    const filesNow = files(); await doctor.post(own, own, { ...base, 'Certificates[0].Title': TAG, 'Certificates[0].Url': paper, 'Certificates[0].Remove': 'true' }); check('removed with its file', files() === filesNow - 1 && !(await parent.text(profile)).includes(paper));

    // ----- what a browser really sends: every form needs its own address and token (this project adds neither by itself) -----
    const broken = h => (h.match(/<form\b[^>]*method="post"[\s\S]*?<\/form>/g) || []).filter(f => /\saction="(?!\/)/.test(f) || !f.includes('__RequestVerificationToken') || /\sasp-/.test(f)).map(f => f.slice(0, 120));
    for (const [who, url] of [[parent, profile], [parent, profile + '&part=reviews'], [parent, '/Parent/SavedPosts'], [doctor, page], [doctor, design], [doctor, own], [admin, '/Admin/Comments?view=all'], [admin, '/Admin/Comments?view=hidden'], [admin, '/Admin/SpecialistRecord?id=specialist_1']]) { const h = await who.text(url), b = broken(h); check('forms can be sent: ' + url, h.includes('method="post"') && b.length === 0, b.join(' | ')); }

    const record = '/Admin/SpecialistRecord?id=specialist_1'; html = await admin.text(record); check('the administrator sees the posts', html.includes(TAG + ' two'));
    await admin.post(record, '/Admin/SetPost', { id: 'specialist_1', post: id, hide: 'true', reason: '' }); check('hiding needs a reason', (await parent.text(profile)).includes('post-' + id));
    r = await admin.post(record, '/Admin/SetPost', { id: 'specialist_1', post: id, hide: 'true', reason: 'A child can be recognised.' });
    check('hidden from families', r.status === 302 && !(await parent.text(profile)).includes('post-' + id)); check('and its picture too', (await parent.send('/files/post/' + id)).status === 404);
    html = await doctor.text(page); check('the specialist sees the reason', html.includes('A child can be recognised.')); check('recorded in the log', sql(`select count(*) from AdminActions where ActionType='post-hidden' and UserId in ${adminId}`) === '1');
    await admin.post(record, '/Admin/SetPost', { id: 'specialist_1', post: id, hide: 'false' }); check('shown again', (await parent.text(profile)).includes('post-' + id));

    await admin.post(record, '/Admin/RemoveCover', { id: 'specialist_1' }); check('the administrator removes the cover', files() === before + 1 && (await parent.text(profile)).includes('data-cover="circles"') && sql(`select count(*) from AdminActions where ActionType='cover-removed' and UserId in ${adminId}`) === '1');
    r = await doctor.post(page, '/Specialist/DeletePost', { id }); check('deleted with its picture', r.status === 302 && !mine() && files() === before);
    html = await parent.text('/Parent/SpecialistProfile?specialist=nobody'); check('unknown specialist: a clear page', html.includes('pf-missing'));
  } finally { clean(); setLook(lookBefore); sql('update s set Bio=t.Bio, ExperienceYears=t.ExperienceYears, SessionFee=t.SessionFee, OffersOnline=t.OffersOnline, OffersInPerson=t.OffersInPerson, ProfileJson=t.ProfileJson, PostsSeenAt=t.PostsSeenAt from Specialists s join tmp_posts_check t on t.SpecialistId=s.SpecialistId; drop table tmp_posts_check'); }
  console.log(good + ' passed, ' + bad + ' failed'); process.exit(bad ? 1 : 0);
})().catch(e => { console.error(e); clean(); process.exit(1); });
