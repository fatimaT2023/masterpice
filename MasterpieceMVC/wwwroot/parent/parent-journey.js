/* Explain the parent's next action without replacing each page's controller. */
document.addEventListener('DOMContentLoaded',()=>{
 'use strict';
 const page=location.pathname.split('/').pop(),main=document.querySelector('main');if(!main)return;
 const routes={
  'Activities':['Activities together','Choose an idea. Today’s free activity is available from Home; additional activities are included in Plus.'],
  'Milestones':['Follow my child’s growth','Read about this stage, save one observation, then find it in your saved observations below.'],
  'Screening':['Discuss a concern','Describe what worries you. Your summary is saved before you choose whether to contact a specialist.'],
  'Specialists':['Specialist support · 1 of 4','Choose a specialist and review their experience, fee and availability. Choosing a profile does not book a session.'],
  'Booking':['Specialist support · 2 of 4','Choose the session details, review the price and confirm. After confirmation, open your appointment details.'],
  'Bookings':['Specialist support · 3 of 4','Open your appointment to see its details or message the specialist. After the session, the report appears when the specialist submits it.'],
  'SpecialistReport':['Specialist support · 4 of 4','Read the report, record your personal follow-up, or ask the specialist a question. Your follow-up stays separate from their original report.'],
  'Health':['Health records','Choose the record you want to add. After saving, review it in this child’s health record.'],
  'Album':['Memories','Add a memory, then find it in this child’s album.'],
  'Messages':['My specialists','Read your follow-up conversations and reply after the specialist accepts.'],
  'ChildProfile':['Child profile','Review this child’s information or edit it, then return to Home to choose your next action.'],
  'Subscription':['My plan','Compare Free and Plus before choosing. Your saved records remain accessible after a plan ends.'],
  'Settings':['Account settings','Choose the setting to change and use its save action. Return to Home when you are done.'],
  'AiAssistant':['Ask Rafiq','Ask an educational question. If you want to discuss a developmental concern, use the concern journey from Home.']
 };
 if(page==='ParentDashboard'){
  // Older links to the activity on Home open its own page.
  if(location.hash==='#dailyMoment'||new URLSearchParams(location.search).has('activity'))location.replace('DailyActivity');
  return;
 }
 if(['Messages','Milestones','ChildProfile','AiAssistant','Specialists','Booking','Album','Screening','DailyActivity','Health'].includes(page))return;
 const route=routes[page];if(!route)return;
 const guide=document.createElement('section');guide.className='parent-journey-guide';guide.setAttribute('aria-label','Your path');
 const home=document.createElement('a');home.href='ParentDashboard';home.textContent='← Home: choose what you need';
 const heading=document.createElement('strong'),copy=document.createElement('p');heading.textContent=route[0];copy.textContent=route[1];guide.append(home,heading,copy);
 const header=main.querySelector('header');if(header)header.after(guide);else main.prepend(guide);
 const exit=document.createElement('nav');exit.className='parent-journey-exit';exit.setAttribute('aria-label','Continue your journey');
 const exits=[['ParentDashboard','Return to Home']];
 if(['Activities','Milestones','Screening','SpecialistReport'].includes(page))exits.push(['Milestones?filter=all#savedObservations','Open my child’s saved observations']);
 for(const [href,label] of exits){const link=document.createElement('a');link.href=href;link.textContent=label;exit.append(link);}
 main.append(exit);
});
