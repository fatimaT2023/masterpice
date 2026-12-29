/* The preview follows the choices before they are saved. The look itself is in shared/specialist-profile.css. */
(() => {
  'use strict';
  const form = document.getElementById('lookForm'), page = document.querySelector('.lk-page .pp'), welcome = page.querySelector('.pp-welcome');
  form.addEventListener('input', event => {
    const { name, value } = event.target;
    if (event.target.type === 'radio') page.dataset[name.toLowerCase()] = value;
    if (name === 'Welcome') { welcome.textContent = value; welcome.hidden = !value.trim(); }
    if (name === 'First') page.querySelector('#part-' + value).checked = true;
    if (name === 'Pinned') page.querySelectorAll(`[data-post="${value}"]`).forEach(post => post.parentElement.prepend(post));
  });
})();
