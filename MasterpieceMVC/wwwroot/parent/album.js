/* Memories: the child's photos, month by month. Photos are uploaded to the server
   (App_Data, served by /files/album/<id>) and shown only to the child's caregivers.
   The list arrives with the page (RafiqServerData, rafiqAlbum_<child id>); changes are normal MVC form posts. */
(() => {
  'use strict';
  const $ = id => document.getElementById(id);
  const ar = () => document.documentElement.lang !== 'en', say = (en, arabic) => ar() ? arabic : en, locale = () => ar() ? 'ar-JO-u-nu-latn' : 'en-GB';
  const make = (tag, cls, text) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text !== undefined) n.textContent = text; return n; };
  const today = () => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`; };
  const day = (date, options = { day: 'numeric', month: 'long', year: 'numeric' }) => new Date(date + 'T12:00:00').toLocaleDateString(locale(), options);
  const allowed = new Set(['image/jpeg', 'image/png', 'image/webp', 'image/gif']);
  const texts = {
    upload: ['Add photos', 'إضافة صور'], choose: ['Choose photos', 'اختاروا الصور'],
    limits: ['Up to 20 at a time, 15 MB each. Only your family can open them.', 'لحد 20 صورة بالمرة، و15 ميغا للصورة. بس عيلتكم بتقدر تفتحهم.'],
    when: ['When was it?', 'متى كانت؟'], story: ['The story behind it (optional)', 'شو حكايتها؟ (اختياري)'], title: ['Title (optional)', 'عنوان (اختياري)'],
    save: ['Save to the album', 'احفظوا بالألبوم'], edit: ['Edit', 'تعديل'], download: ['Download', 'تنزيل'], remove: ['Delete photo', 'حذف الصورة'],
    saveEdit: ['Save', 'حفظ'], cancel: ['Cancel', 'إلغاء'], removeAsk: ['Delete this photo?', 'نحذف هالصورة؟'],
    removeHelp: ['It will be deleted for the whole family and cannot be brought back. Download it first if you want a copy.', 'رح تنحذف عند كل العيلة وما بترجع. نزّلوها بالأول إذا بدكم نسخة.'], keep: ['Keep it', 'خلّوها']
  };
  let child, photos = [], shown = [], selectedId, previewUrls = [], busy = false;
  const release = urls => { urls.forEach(url => URL.revokeObjectURL(url)); return []; };
  // A title that is only the file's name (IMG_2034) says nothing to a parent.
  const titleOf = photo => { const file = String(photo.filename || '').replace(/\.[^.]+$/, ''); return !photo.title || photo.title === file || photo.title === 'A little memory' ? '' : photo.title; };
  const age = date => { const a = window.RafiqSetup.ageFromBirth(child.dateOfBirth, new Date(date + 'T12:00:00')); return a && window.RafiqChildAge ? window.RafiqChildAge(a, ar()) : ''; };
  function setStatus(message) { $('albumStatus').textContent = message; $('albumStatus').hidden = !message; }
  function problem(error) {
    const known = { 'Please sign in again.': 'سجّلوا الدخول من جديد.', 'This child is not linked to your account.': 'هالطفل مش مربوط بحسابكم.', 'This album is full (500 photos).': 'الألبوم امتلأ (500 صورة).' };
    return ar() ? known[error?.message] || (error?.shown ? error.message : 'ما زبطت العملية. جرّبوا كمان مرة.') : error?.message || 'That did not work. Please try again.';
  }
  const fail = (en, arabic) => Object.assign(new Error(say(en, arabic)), { shown: true });

  async function send(action, body) {
    if (child && window.RafiqFamily && !window.RafiqFamily.canAccessId(child.id)) throw new Error('This child is not linked to your account.');
    body.append('__RequestVerificationToken', window.RafiqServerData?.token || '');
    const response = await fetch('/parent/data/' + action, { method: 'POST', credentials: 'same-origin', body });
    if (response.redirected) throw new Error('Please sign in again.');
    if (!response.ok) throw new Error((await response.text()) || 'The album could not be updated. Please retry.');
    try { RafiqData.setItem('rafiqAlbumChanged', Date.now() + '_' + crypto.randomUUID()); } catch {}
    return response;
  }
  const notify = () => { try { window.RafiqFamily?.notify(child.id, 'Child memories updated', 'album.html'); } catch {} };
  const form = values => { const body = new FormData(); for (const [key, value] of Object.entries(values)) body.append(key, value); return body; };
  async function uploadPhoto(file, date, description) {
    const body = form({ childId: child.id, date, description }); body.append('photo', file, file.name);
    return (await send('album-upload', body)).json();
  }
  function loadPhotos() {
    let rows = [];
    try { rows = JSON.parse(RafiqData.getItem('rafiqAlbum_' + child.id) || '[]'); } catch { rows = []; }
    return Array.isArray(rows) ? rows.filter(p => p && p.childId === child.id && typeof p.url === 'string') : [];
  }

  // ---- the page ----
  function render() {
    document.querySelectorAll('[data-say]').forEach(n => { n.textContent = say(...texts[n.dataset.say]); });
    document.querySelectorAll('[data-close]').forEach(n => n.setAttribute('aria-label', say('Close', 'إغلاق')));
    document.querySelectorAll('.album-secondary[data-close]').forEach(n => n.removeAttribute('aria-label'));
    $('previousPhoto').setAttribute('aria-label', say('Previous photo', 'الصورة اللي قبل')); $('nextPhoto').setAttribute('aria-label', say('Next photo', 'الصورة اللي بعد'));
    $('uploadDescription').placeholder = say('What made this moment special?', 'شو خلّى هاللحظة حلوة؟');
    if (!child) return;
    const name = child.name || say('Your child', 'طفلكم'), count = photos.length;
    $('albumHero').hidden = false;
    $('albumTitle').textContent = say(name + '’s memories', 'ذكريات ' + name);
    document.title = $('albumTitle').textContent + ' | ' + say('RAFIQ', 'رفيق');
    $('photoCount').textContent = count;
    $('albumLead').textContent = !count ? say('A private album. Only your family can open it.', 'ألبوم خاص، بس عيلتكم بتقدر تفتحه.')
      : say(count === 1 ? '1 photo' : count + ' photos', count === 1 ? 'صورة وحدة' : count === 2 ? 'صورتين' : count + (count < 11 ? ' صور' : ' صورة')) + ' · ' + say('only your family can open them', 'بس عيلتكم بتقدر تفتحهم');
    $('openUpload').textContent = say('Add photos', 'إضافة صور');
    $('openUpload').hidden = !count;
    $('albumEmpty').hidden = !!count; if (!count) renderEmpty(name);
    $('albumToolbar').hidden = count < 7;   // nothing to search in a handful of photos
    $('albumSearch').placeholder = say('Search the memories', 'دوّروا بالذكريات'); $('albumSearch').setAttribute('aria-label', $('albumSearch').placeholder);
    $('albumSort').setAttribute('aria-label', say('Order', 'الترتيب')); $('albumSort').options[0].textContent = say('Newest first', 'الأحدث أول'); $('albumSort').options[1].textContent = say('Oldest first', 'الأقدم أول');
    renderGrid();
  }
  function renderEmpty(name) {
    const frames = make('div', 'al-frames'), art = [
      ['<circle cx="12" cy="12" r="9"/><path d="M8 14s1.500 2.500 4 2.500 4-2.500 4-2.500M9 9.500h.01M15 9.500h.01"/>', say('First smile', 'أول ضحكة')],
      ['<path d="M12 20s-7.500-4.600-7.500-10.200A4.300 4.300 0 0 1 12 7.200a4.300 4.300 0 0 1 7.500 2.600C19.500 15.400 12 20 12 20Z"/>', say('A sweet moment today', 'لحظة حلوة اليوم')],
      ['<path d="M4 20h16v-7H4zM6 13v-3h12v3M12 10V7M12 4.500v.01M4 16.500c1.300 1 2.700 1 4 0s2.700-1 4 0 2.700 1 4 0 2.700-1 4 0"/>', say('First birthday', 'أول عيد ميلاد')]];
    for (const [path, label] of art) {
      const frame = make('button', 'al-frame'), picture = make('span'); frame.type = 'button';
      picture.innerHTML = '<svg viewBox="0 0 24 24" width="46" height="46" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' + path + '</svg>';
      frame.append(picture, make('strong', '', label)); frame.onclick = openUpload; frames.append(frame);
    }
    const add = make('button', 'album-primary', say('Add the first photo', 'أضيفوا أول صورة')); add.type = 'button'; add.onclick = openUpload;
    $('albumEmpty').replaceChildren(frames, make('h2', '', say(name + '’s story starts here', 'هون بتبلّش حكاية ' + name)), add);
  }
  function renderGrid() {
    const grid = $('albumGrid'), query = $('albumSearch').value.trim().toLocaleLowerCase(), oldest = $('albumSort').value === 'oldest';
    grid.replaceChildren();
    shown = photos.filter(p => `${p.title} ${p.description}`.toLocaleLowerCase().includes(query)).sort((a, b) => (a.date.localeCompare(b.date) || String(a.createdAt).localeCompare(String(b.createdAt))) * (oldest ? 1 : -1));
    if (!shown.length && photos.length) grid.append(make('p', 'al-none', say('No memory matches this search.', 'ما في ذكرى بهالكلمات.')));
    let month, tiles;
    shown.forEach(photo => {
      if (photo.date.slice(0, 7) !== month) {
        month = photo.date.slice(0, 7);
        const section = make('section', 'cr-card al-month'), head = make('header'); tiles = make('div', 'al-grid');
        head.append(make('h2', '', day(photo.date, { month: 'long', year: 'numeric' })), make('span', '', age(photo.date))); section.append(head, tiles); grid.append(section);
      }
      const title = titleOf(photo), tile = make('button', 'al-tile'), image = make('img'), caption = make('span', 'al-caption'); tile.type = 'button';
      tile.setAttribute('aria-label', (title || say('Photo', 'صورة')) + ' · ' + day(photo.date));
      image.src = photo.url; image.alt = ''; image.loading = 'lazy';
      if (title) caption.append(make('strong', '', title));
      caption.append(make('small', '', day(photo.date, { day: 'numeric', month: 'long' })));
      tile.append(image, caption); tile.onclick = () => openMemory(photo.id); tiles.append(tile);
    });
  }

  // ---- windows ----
  function openUpload() { $('uploadDate').value = today(); $('uploadDate').max = today(); $('uploadDate').min = child.dateOfBirth || ''; $('uploadStatus').textContent = ''; $('uploadDialog').showModal(); }
  function editing(on) { $('memoryForm').hidden = !on; $('memoryView').hidden = on; $('previousPhoto').hidden = $('nextPhoto').hidden = on || shown.length < 2; if (on) $('memoryTitle').focus(); }
  function openMemory(id) {
    const photo = photos.find(p => p.id === id); if (!photo) return;
    selectedId = id;
    const title = titleOf(photo), years = age(photo.date);
    $('memoryImage').src = photo.url; $('memoryImage').alt = title || say('Photo from ', 'صورة من ') + day(photo.date);
    $('memoryHeading').textContent = title || day(photo.date); $('memoryWhen').textContent = [title ? day(photo.date) : '', years].filter(Boolean).join(' · ');
    $('memoryText').textContent = photo.description || ''; $('memoryText').hidden = !photo.description;
    $('memoryAuthor').textContent = photo.createdByName ? say('Added by ', 'أضافها: ') + photo.createdByName : '';
    $('memoryTitle').value = title; $('memoryDate').value = photo.date; $('memoryDate').max = today(); $('memoryDate').min = child.dateOfBirth || ''; $('memoryDescription').value = photo.description || '';
    $('downloadPhoto').href = photo.url; $('downloadPhoto').download = photo.filename || 'rafiq-photo.jpg';
    $('memoryStatus').textContent = ''; editing(false);
    if (!$('memoryDialog').open) { $('memoryDialog').showModal(); $('memoryHeading').focus(); }
  }
  function step(by) { if (busy || !$('memoryForm').hidden || shown.length < 2) return; const i = shown.findIndex(p => p.id === selectedId); openMemory(shown[(i + by + shown.length) % shown.length].id); }

  function validateFiles(files) {
    if (!files.length || files.length > 20) throw fail('Choose between 1 and 20 photos.', 'اختاروا من صورة لـ 20 صورة.');
    for (const file of files) {
      if (!allowed.has(file.type)) throw fail(`${file.name}: use JPEG, PNG, WebP or GIF.`, `${file.name}: لازم تكون JPEG أو PNG أو WebP أو GIF.`);
      if (!file.size || file.size > 15 * 1024 * 1024) throw fail(`${file.name}: the photo must be under 15 MB.`, `${file.name}: لازم تكون الصورة أقل من 15 ميغا.`);
    }
  }
  async function checkImage(file) {
    // Decode before storing so renamed or damaged non-image files are rejected.
    const url = URL.createObjectURL(file);
    try {
      await new Promise((resolve, reject) => { const image = new Image(); image.onload = resolve; image.onerror = () => reject(fail(`${file.name}: this image could not be opened.`, `${file.name}: ما قدرنا نفتح هالصورة.`)); image.src = url; });
    } finally { URL.revokeObjectURL(url); }
  }

  document.addEventListener('DOMContentLoaded', () => {
    document.querySelectorAll('[data-close]').forEach(button => button.onclick = () => { if (!busy) $(button.dataset.close).close(); });
    document.querySelectorAll('.cr-dialog').forEach(dialog => dialog.addEventListener('cancel', event => { if (busy) event.preventDefault(); }));
    $('uploadDialog').addEventListener('close', () => { previewUrls = release(previewUrls); $('uploadPreview').replaceChildren(); $('uploadForm').reset(); });
    $('albumSearch').oninput = renderGrid; $('albumSort').onchange = renderGrid;
    new MutationObserver(render).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });

    const children = window.RafiqSetup.readChildren() || [];
    child = children.find(c => c.id === (window.RafiqFamily ? window.RafiqFamily.selected() : RafiqData.getItem('rafiqCurrentChildId'))) || children[0];
    if (!child?.id) { child = null; $('noChild').hidden = false; render(); return; }
    photos = loadPhotos(); $('openUpload').disabled = false; render();

    $('openUpload').onclick = openUpload;
    $('previousPhoto').onclick = () => step(-1); $('nextPhoto').onclick = () => step(1);
    $('memoryDialog').addEventListener('keydown', event => { const by = { ArrowLeft: ar() ? 1 : -1, ArrowRight: ar() ? -1 : 1 }[event.key]; if (by) step(by); });
    $('editPhoto').onclick = () => { $('memoryStatus').textContent = ''; editing(true); };
    $('cancelEdit').onclick = () => openMemory(selectedId);
    $('photoFiles').onchange = () => {
      previewUrls = release(previewUrls); $('uploadPreview').replaceChildren(); $('uploadStatus').textContent = '';
      try {
        const files = [...$('photoFiles').files]; validateFiles(files);
        files.forEach(file => { const image = make('img'); image.src = URL.createObjectURL(file); previewUrls.push(image.src); image.alt = file.name; $('uploadPreview').append(image); });
      } catch (error) { $('uploadStatus').textContent = problem(error); }
    };
    $('uploadForm').onsubmit = async event => {
      event.preventDefault(); if (busy) return;
      const files = [...$('photoFiles').files], records = [];
      busy = true; $('savePhotos').disabled = true;
      try {
        validateFiles(files);
        for (const file of files) await checkImage(file);
        // One request per photo, so a problem with one file does not lose the others.
        for (const file of files) { $('uploadStatus').textContent = say('Saving ', 'منحفظ ') + (records.length + 1) + ' / ' + files.length + '…'; records.push(await uploadPhoto(file, $('uploadDate').value, $('uploadDescription').value.trim())); }
        busy = false; $('uploadDialog').close();
        setStatus(records.length === 1 ? say('The photo is saved.', 'انحفظت الصورة.') : say(records.length + ' photos are saved.', records.length === 2 ? 'انحفظت الصورتين.' : 'انحفظوا ' + records.length + ' صور.'));
      } catch (error) {
        $('uploadStatus').textContent = problem(error);
        if (records.length) { $('uploadStatus').textContent += ' ' + say(records.length + ' of ' + files.length + ' were saved. Choose only the remaining photos.', 'انحفظ ' + records.length + ' من ' + files.length + '. اختاروا بس الصور الباقية.'); $('photoFiles').value = ''; previewUrls = release(previewUrls); $('uploadPreview').replaceChildren(); }
      } finally { busy = false; $('savePhotos').disabled = false; }
      if (records.length) { photos.push(...records); render(); notify(); }
    };
    $('memoryForm').onsubmit = async event => {
      event.preventDefault(); if (busy) return;
      const photo = photos.find(p => p.id === selectedId); if (!photo) return;
      busy = true;
      try {
        const updated = { ...photo, title: $('memoryTitle').value.trim(), date: $('memoryDate').value, description: $('memoryDescription').value.trim() };
        if (!updated.title) updated.title = String(photo.filename || '').replace(/\.[^.]+$/, '').slice(0, 120) || 'A little memory';
        await send('album-photo', form({ id: updated.id, title: updated.title, date: updated.date, description: updated.description }));
        photos = photos.map(p => p.id === updated.id ? updated : p); render(); notify(); openMemory(updated.id); $('memoryStatus').textContent = say('Saved.', 'انحفظ.');
      } catch (error) { $('memoryStatus').textContent = problem(error); }
      finally { busy = false; }
    };
    $('deletePhoto').onclick = () => { if (busy) return; $('deleteStatus').textContent = ''; $('deleteDialog').showModal(); };
    $('confirmDelete').onclick = async () => {
      if (busy) return; busy = true; $('confirmDelete').disabled = true;
      try { await send('album-delete', form({ id: selectedId })); photos = photos.filter(p => p.id !== selectedId); render(); notify(); busy = false; $('deleteDialog').close(); $('memoryDialog').close(); setStatus(say('The photo is deleted.', 'انحذفت الصورة.')); }
      catch (error) { $('deleteStatus').textContent = problem(error); }
      finally { busy = false; $('confirmDelete').disabled = false; }
    };
  });
  window.addEventListener('pagehide', event => { if (!event.persisted) release(previewUrls); });
})();
