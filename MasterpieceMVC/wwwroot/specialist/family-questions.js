/* Shows the questions the family prepared for this appointment (saved with Rafiq's help on their bookings page).
   Used on the booking details page and the report form; reads the selected booking from the server data. */
(function () {
  'use strict';
  const isAr = () => document.documentElement.lang === 'ar';
  function show() {
    const id = sessionStorage.getItem('rafiqSelectedSpecialistBooking');
    let booking = null;
    try { booking = (JSON.parse(RafiqData.getItem('rafiqBookings')) || []).find(b => b.id === id); } catch (e) { booking = null; }
    document.getElementById('familyQuestionsCard')?.remove();
    if (!booking || !booking.familyQuestions) return;
    const anchor = document.getElementById('bookingReason')?.closest('.reason-box') || document.querySelector('.report-main');
    if (!anchor) return;
    const card = document.createElement('section');
    card.id = 'familyQuestionsCard';
    card.className = 'ai-tool';
    card.dataset.noTranslate = '';
    const title = document.createElement('h3');
    title.textContent = isAr() ? 'أسئلة العائلة لهالجلسة' : "The family's questions for this session";
    const text = document.createElement('p');
    text.style.whiteSpace = 'pre-line';
    text.dir = 'auto';
    text.setAttribute('data-user-content', '');
    text.textContent = booking.familyQuestions;
    card.append(title, text);
    if (anchor.classList.contains('report-main')) anchor.prepend(card); else anchor.after(card);
  }
  document.addEventListener('DOMContentLoaded', () => {
    show();
    new MutationObserver(show).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  });
})();
