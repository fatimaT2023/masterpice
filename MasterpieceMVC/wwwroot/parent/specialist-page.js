/* The profile itself is drawn in Razor (Views/Shared/_SpecialistProfile.cshtml). Here: the child the family came from,
   and the questions to ask, for a child in the autism support space. */
document.addEventListener('DOMContentLoaded', () => {
  'use strict';
  try {
    const wanted = new URLSearchParams(location.search).get('child'), children = window.RafiqSetup.readChildren(), child = children.find(c => c.id === (wanted || window.RafiqFamily.selected()));
    if (!child) return; if (wanted) window.RafiqFamily.select(child.id);
    const ask = document.getElementById('ppAsk'); if (!ask || !window.RafiqSupportStart.enabled(child)) return;
    ask.querySelector('a').href = 'StartGuide?child=' + encodeURIComponent(child.id) + '#questions'; ask.hidden = false;
  } catch { /* The profile is complete without this. */ }
});
