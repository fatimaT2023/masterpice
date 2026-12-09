/* Child album. Photos are uploaded to the server and shown only to the child's caregivers. */
(() => {
  'use strict';
  const $ = id => document.getElementById(id);
  const today = () => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,'0')}-${String(d.getDate()).padStart(2,'0')}`; };
  const allowed = new Set(['image/jpeg','image/png','image/webp','image/gif']);
  const errorText = error => error?.message || 'The photos could not be saved or loaded. Please retry.';
  let child, photos = [], selectedId, gridUrls = [], previewUrls = [], memoryUrl, busy = false;
  const release = urls => { urls.forEach(url => URL.revokeObjectURL(url)); return []; };
  const setStatus = message => { $('albumStatus').textContent = message; };
  // Photos are saved on the server (App_Data, served by /files/album/<id> to the child's caregivers only).
  // The list arrives with the page (RafiqServerData → rafiqAlbum_<child id>); changes are normal MVC form posts.
  function canChange() { return !(child && window.RafiqFamily && !window.RafiqFamily.canAccessId(child.id)); }
  async function send(action, body) {
    if (!canChange()) throw new Error('This child is not linked to your account.');
    body.append('__RequestVerificationToken', window.RafiqServerData?.token || '');
    const response = await fetch('/parent/data/' + action, { method: 'POST', credentials: 'same-origin', body });
    if (response.redirected) throw new Error('Please sign in again.');
    if (!response.ok) throw new Error((await response.text()) || 'The album could not be updated. Please retry.');
    try { RafiqData.setItem('rafiqAlbumChanged', Date.now() + '_' + crypto.randomUUID()); window.RafiqFamily?.notify(child.id, 'Child memories updated', 'album.html'); } catch {}
    return response;
  }
  function loadPhotos() {
    let rows = [];
    try { rows = JSON.parse(RafiqData.getItem('rafiqAlbum_' + child.id) || '[]'); } catch { rows = []; }
    return Promise.resolve(Array.isArray(rows) ? rows.filter(p => p && p.childId === child.id && typeof p.url === 'string') : []);
  }
  async function uploadPhoto(file, date, description) {
    const body = new FormData();
    body.append('childId', child.id); body.append('date', date); body.append('description', description); body.append('photo', file, file.name);
    return (await send('album-upload', body)).json();
  }
  async function updatePhoto(photo) {
    const body = new FormData();
    body.append('id', photo.id); body.append('title', photo.title); body.append('date', photo.date); body.append('description', photo.description);
    await send('album-photo', body);
  }
  async function removePhoto(id) { const body = new FormData(); body.append('id', id); await send('album-delete', body); }
  function displayDate(date) { return new Date(date+'T12:00:00').toLocaleDateString(undefined,{year:'numeric',month:'short',day:'numeric'}); }
  function render() {
    gridUrls = release(gridUrls);
    const grid = $('albumGrid'); grid.replaceChildren();
    $('photoCount').textContent = photos.length;
    $('albumSize').textContent = `${(photos.reduce((sum,p) => sum + (Number(p.size) || 0),0)/1024/1024).toFixed(1)} MB in your album`;
    const query = $('albumSearch').value.trim().toLocaleLowerCase();
    const sort = $('albumSort').value;
    const rows = photos.filter(p => `${p.title} ${p.description}`.toLocaleLowerCase().includes(query)).sort((a,b) => sort === 'added' ? b.createdAt.localeCompare(a.createdAt) : sort === 'oldest' ? a.date.localeCompare(b.date) : b.date.localeCompare(a.date));
    $('albumEmpty').hidden = photos.length !== 0;
    if (!rows.length && photos.length) { const p = document.createElement('p'); p.textContent = 'No memories match your search.'; grid.append(p); }
    rows.forEach(photo => {
      const article = document.createElement('article'); article.className = 'album-card';
      const button = document.createElement('button'); button.type = 'button'; button.setAttribute('aria-label',`Open ${photo.title}`);
      const image = document.createElement('img'); image.src = photo.url; image.alt = photo.title; image.loading = 'lazy';
      const caption = document.createElement('div'); caption.className = 'album-caption';
      const title = document.createElement('h3'); title.textContent = photo.title;
      const date = document.createElement('time'); date.dateTime = photo.date; date.textContent = displayDate(photo.date);
      const description = document.createElement('p'); description.textContent = photo.description;
      caption.append(title,date,description);if(photo.createdByName){const author=document.createElement('small');author.textContent='Added by: '+photo.createdByName;caption.append(author);} button.append(image,caption); article.append(button); grid.append(article);
      button.onclick = () => openMemory(photo.id);
    });
  }
  async function refresh() { photos = await loadPhotos(); render(); }
  function openMemory(id) {
    const photo = photos.find(p => p.id === id && p.childId === child.id); if (!photo) return;
    selectedId = id;
    memoryUrl = photo.url;
    $('memoryImage').src = memoryUrl; $('memoryImage').alt = photo.title;
    $('memoryTitle').value = photo.title; $('memoryDate').value = photo.date; $('memoryDescription').value = photo.description;
    $('downloadPhoto').href = memoryUrl; $('downloadPhoto').download = photo.filename || (photo.title + '.jpg');
    $('memoryStatus').textContent = ''; $('memoryDialog').showModal();
  }
  function validateFiles(files) {
    if (!files.length || files.length > 20) throw new Error('Choose between 1 and 20 photos.');
    for (const file of files) {
      if (!allowed.has(file.type)) throw new Error(`${file.name}: use JPEG, PNG, WebP or GIF.`);
      if (!file.size || file.size > 15*1024*1024) throw new Error(`${file.name}: the photo must be between 1 byte and 15 MB.`);
    }
  }
  async function checkImage(file) {
    // Decode before storing so renamed or damaged non-image files are rejected.
    const url = URL.createObjectURL(file);
    try {
      await new Promise((resolve,reject) => { const image = new Image(); image.onload = resolve; image.onerror = () => reject(new Error(`${file.name}: this image could not be opened.`)); image.src = url; });
    } finally { URL.revokeObjectURL(url); }
  }
  document.addEventListener('DOMContentLoaded',async () => {
    document.querySelectorAll('[data-close]').forEach(button => button.onclick = () => { if (!busy) $(button.dataset.close).close(); });
    document.querySelectorAll('.album-dialog').forEach(dialog => dialog.addEventListener('cancel',event => { if (busy) event.preventDefault(); }));
    $('memoryDialog').addEventListener('close',() => { memoryUrl = null; $('memoryImage').removeAttribute('src'); });
    $('uploadDialog').addEventListener('close',() => { previewUrls = release(previewUrls); $('uploadPreview').replaceChildren(); $('uploadForm').reset(); });
    $('albumSearch').oninput = render; $('albumSort').onchange = render;

    try {
      const saved = window.RafiqSetup.readChildren();
      const children = Array.isArray(saved) ? saved : [];
      child = children.find(c => c.id === (window.RafiqFamily ? window.RafiqFamily.selected() : RafiqData.getItem('rafiqCurrentChildId'))) || children[0];
      if (!child?.id) { $('noChild').hidden = false; return; }
      const title = (child.name || 'My Child') + "'s Album";
      $('albumTitle').textContent = title; document.title = `${title} | RAFIQ`;
      await refresh();
      $('openUpload').disabled = false; $('heroUpload').disabled = false; $('albumToolbar').hidden = false;
    } catch(error) { setStatus(errorText(error)); return; }
    $('openUpload').onclick = () => { $('uploadDate').value = today(); $('uploadStatus').textContent = ''; $('uploadDialog').showModal(); };
    $('heroUpload').onclick = $('openUpload').onclick;
    $('photoFiles').onchange = () => {
      previewUrls = release(previewUrls); $('uploadPreview').replaceChildren(); $('uploadStatus').textContent = '';
      try {
        const files = [...$('photoFiles').files]; validateFiles(files);
        files.forEach(file => { const image = document.createElement('img'); image.src = URL.createObjectURL(file); previewUrls.push(image.src); image.alt = file.name; $('uploadPreview').append(image); });
      } catch(error) { $('uploadStatus').textContent = error.message; }
    };
    $('uploadForm').onsubmit = async event => {
      event.preventDefault(); if (busy) return;
      const files = [...$('photoFiles').files];
      try { validateFiles(files); } catch(error) { $('uploadStatus').textContent = error.message; return; }
      busy = true; $('savePhotos').disabled = true; $('uploadStatus').textContent = 'Checking and saving photos…';
      try {
        for (const file of files) await checkImage(file);
        const records = [];
        // One request per photo, so a problem with one file is reported by name.
        for (const file of files) records.push(await uploadPhoto(file, $('uploadDate').value, $('uploadDescription').value.trim()));
        // A refresh failure must not suggest that a committed upload should be repeated.
        photos.push(...records); render();
        busy = false; $('uploadDialog').close(); setStatus(`${records.length} photo${records.length === 1 ? '' : 's'} saved to the album.`);
      } catch(error) { $('uploadStatus').textContent = error?.message?.includes('could not be opened') ? error.message : errorText(error); }
      finally { busy = false; $('savePhotos').disabled = false; }
    };
    $('memoryForm').onsubmit = async event => {
      event.preventDefault(); if (busy) return;
      const photo = photos.find(p => p.id === selectedId); if (!photo) return;
      const title = $('memoryTitle').value.trim(); if (!title) { $('memoryStatus').textContent = 'Enter a title.'; return; }
      busy = true;
      try {
        const updated = {...photo,title,date:$('memoryDate').value,description:$('memoryDescription').value.trim()};
        await updatePhoto(updated); photos = photos.map(p => p.id === updated.id ? updated : p); render(); $('memoryStatus').textContent = 'Details saved.'; $('memoryImage').alt = title;
      } catch(error) { $('memoryStatus').textContent = errorText(error); }
      finally { busy = false; }
    };
    $('deletePhoto').onclick = () => { if (busy) return; $('deleteStatus').textContent = ''; $('deleteDialog').showModal(); };
    $('confirmDelete').onclick = async () => {
      if (busy) return; busy = true; $('confirmDelete').disabled = true;
      try { await removePhoto(selectedId); photos = photos.filter(p => p.id !== selectedId); render(); busy = false; $('deleteDialog').close(); $('memoryDialog').close(); setStatus('Photo deleted from the album.'); }
      catch(error) { $('deleteStatus').textContent = errorText(error); }
      finally { busy = false; $('confirmDelete').disabled = false; }
    };
  });
  window.addEventListener('pagehide',event => { if (event.persisted) return; release(previewUrls); });
})();
