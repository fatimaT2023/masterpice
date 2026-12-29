/* Messages pages (families, and the RAFIQ team): a message is sent and new ones arrive without opening the page again. The server draws both (Views/Specialist/_MessagesParts). */
(() => {
  'use strict';
  const talk = document.getElementById('sdTalk'), form = document.getElementById('sdSend'), part = (name, root = document) => root.querySelector('[data-part=' + name + ']');
  const log = part('log'), inbox = part('inbox'); if (!inbox && !log) return;
  const down = () => { if (log) log.scrollTop = log.scrollHeight; };
  const shown = () => !!talk?.offsetParent; // on a phone only the list may be on screen
  async function put(answer) {
    if (!answer.ok || answer.redirected && !/\/Messages/.test(answer.url)) throw Error();
    const next = new DOMParser().parseFromString(await answer.text(), 'text/html'), near = log && log.scrollHeight - log.scrollTop - log.clientHeight < 80;
    if (!part('care', next)) throw Error();
    if (talk && shown() && part('care', next).textContent.trim() !== talk.dataset.care) return location.reload();
    for (const name of shown() ? ['inbox', 'log'] : ['inbox']) if (part(name) && part(name, next) && part(name).innerHTML !== part(name, next).innerHTML) part(name).innerHTML = part(name, next).innerHTML;
    const note = part('note', next); if (note.textContent.trim()) part('note').innerHTML = note.innerHTML;
    if (near) down();
    return !note.querySelector('.is-problem');
  }
  form?.addEventListener('submit', async event => {
    event.preventDefault(); const button = form.querySelector('button'), text = form.elements.text; button.disabled = true;
    try { if (await put(await fetch(form.action, { method: 'POST', body: new URLSearchParams([...new FormData(form), ['part', 'true']]) }))) { text.value = ''; form.querySelector('.tt-about')?.remove(); form.elements.id.value = crypto.randomUUID?.() || Date.now() + '-' + Math.random(); part('note').replaceChildren(); down(); } text.focus(); }
    catch { form.submit(); }
    button.disabled = false;
  });
  form?.elements.text.addEventListener('keydown', event => { if (event.key === 'Enter' && (event.ctrlKey || event.metaKey)) form.requestSubmit(); });
  const look = async () => { if (document.hidden) return; try { await put(await fetch((talk?.dataset.from || '/Specialist/Messages') + '?part=true' + (shown() ? '&' + (talk.dataset.key || 'thread') + '=' + encodeURIComponent(talk.dataset.thread) : ''))); } catch { /* It tries again. */ } };
  down(); look(); setInterval(look, 8000); document.addEventListener('visibilitychange', look);
})();
