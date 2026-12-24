/* Shared parent navigation; legacy IDs keep existing page controllers compatible. */
(() => {
'use strict';
Object.assign(window.RafiqHomeArabic=window.RafiqHomeArabic||{},{'My child':'طفلي','Support areas':'مجالات الدعم','Activities and tools':'الأنشطة والأدوات','Tracking':'المتابعة'});
const groups=[['My child',[['child-profile.html','Child profile',''],['health.html','Health and vaccines',''],['album.html','Memories','']],'child-profile.html'],['Play and observe',[['activities.html','Activities',''],['milestones.html','Growth journal','']],'activities.html'],['Support and specialists',[['support-areas.html','Support areas',''],['screening.html','I have a concern',''],['specialists.html','Find a specialist','']],'support-areas.html'],['Appointments and reports',[['bookings.html','Appointments and reports',''],['support-practice.html','Practice at home','']],'bookings.html']];
// Primary groups open their first page; their sections stay in the page tab strip.

function navigationBadges(account,storage=RafiqData,now=new Date()){const read=key=>{try{const a=JSON.parse(storage.getItem(key)||'[]');return Array.isArray(a)?a:[];}catch{return [];}};const accessible=id=>window.RafiqFamily?.canAccessId(id,account)===true;const care=read('rafiqCareConnections'),threads=read('rafiqDirectConversations').filter(t=>accessible(t.childId)&&care.some(c=>c.threadId===t.id&&c.childId===t.childId&&c.specialistId===t.specialistId&&c.parentId===t.parentId&&['pending','active'].includes(c.status)));let messages=0;for(const thread of threads)messages+=(thread.messages||[]).filter((m,i)=>(m.senderRole!=='parent'||m.senderId!==account)&&(Number.isInteger(thread.readCounts?.['parent:'+account])?i>=thread.readCounts['parent:'+account]:m.createdAt>(thread.readAt?.['parent:'+account]||''))).length;messages+=read('rafiqNotifications').filter(n=>n.type!=='message'&&n.title==='Your specialist reviewed a shared entry'&&accessible(n.childId)&&!n.readBy?.[account]&&threads.some(t=>new URLSearchParams(String(n.link||'').split('?')[1]||'').get('thread')===t.id)).length;
const alerts=new Set();for(const r of read('rafiqSpecialistReports').filter(r=>accessible(r.childId)&&!r._deletedAt)){const key=String(r.id||r.bookingId)+'|'+String(r.createdAt||r.reportDate||'');if(!read('rafiqTodaySeenReports_'+r.childId).includes(key))alerts.add(r.bookingId||key);}for(const booking of read('rafiqBookings').filter(b=>accessible(b.childId)&&['confirmed','upcoming','scheduled','accepted'].includes(b.status)&&!['pending','failed','refunded','refund_pending'].includes(b.sessionPayment?.status))){const match=String(booking.time||'').match(/^(\d{1,2}):(\d{2})\s*(AM|PM)?$/i);let date=new Date(booking.date+'T23:59:00');if(match){let hours=Number(match[1]);if(match[3])hours=hours%12+(match[3].toUpperCase()==='PM'?12:0);date.setHours(hours,Number(match[2]),0,0);}if(date>=now&&date-now<=86400000)alerts.add(booking.id);}return {messages,appointments:alerts.size};}
window.RafiqParentNavigation={groups,badges:navigationBadges};
const mount=document.getElementById('parentSidebarMount'); if(!mount)return;
if(!window.RafiqChildAvatar&&!document.querySelector('script[data-child-avatar]')){const script=document.createElement('script');script.src=new URL('child-avatar.js',document.currentScript.src).href;script.dataset.childAvatar='';document.head.append(script);}
const page=location.pathname.split('/').pop(), dashboard=page==='parent-dashboard.html', prefix=dashboard?'sidebarChild':'child';
const active=({'support-detail.html':'support-areas.html','milestones.html':'activities.html','specialist-report.html':'bookings.html','booking.html':'support-areas.html','specialist-profile.html':'support-areas.html','specialists.html':'support-areas.html','follow-up-request.html':'bookings.html','daily-activity.html':'activities.html','play-on-screen.html':'activities.html','health.html':'child-profile.html','album.html':'child-profile.html','screening.html':'support-areas.html','about-me.html':'child-profile.html','support-tools.html':'support-areas.html','support-journey.html':'support-areas.html','support-visit.html':'support-areas.html','support-practice.html':'bookings.html','start-guide.html':'support-areas.html'})[page]||page;
const isCurrent=href=>href==='activities.html'?(page==='activities.html'||page==='daily-activity.html'):href.split('?')[0]===active;
const link=([href,title,description])=>`<a href="${href}"${isCurrent(href)?' aria-current="page"':''}><strong>${title}</strong><span>${description}</span></a>`;
mount.outerHTML=`<header class="parent-navigation" id="sidebar"><div class="parent-navigation-top">
<a class="parent-brand rafiq-unified-brand" href="parent-dashboard.html" aria-label="Rafiq today" data-rafiq-brand="true"><span class="rafiq-unified-mark" aria-hidden="true"></span><span class="rafiq-unified-name">RAFIQ</span></a>
<div class="child-switcher"><button type="button" class="parent-child-control" id="childSwitcherButton" aria-expanded="false" aria-controls="childDropdown"><span class="parent-child-button"><span class="parent-child-avatar" id="${prefix}Avatar">?</span><span class="parent-child-copy"><strong id="${prefix}Name">Your child</strong><span id="${prefix}Age">Choose a child</span></span></span><span class="parent-child-toggle"><svg class="parent-chevron" width="14" height="14" viewBox="0 0 24 24" fill="none" aria-hidden="true" focusable="false"><path d="m7 10 5 5 5-5" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/></svg></span></button><div id="childDropdown" class="parent-child-dropdown" hidden><div id="childDropdownList"></div><a href="onboarding.html" class="child-menu-add">+ Add another child</a></div></div>
<div class="parent-header-actions"><details class="parent-account"><summary>My account <svg class="parent-chevron" width="14" height="14" viewBox="0 0 24 24" fill="none" aria-hidden="true" focusable="false"><path d="m7 10 5 5 5-5" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/></svg></summary><div class="parent-nav-panel">${link(['settings.html','Settings','Account, language & privacy'])}${link(['subscription.html','My plan and payments','View your subscription options'])}${link(['../public/help-center.html?from=parent','Help Center','Guides & registration support'])}<button id="logoutButton" type="button">Log out</button></div></details></div>
<nav class="parent-primary-nav" id="parentPrimaryNav" aria-label="Parent navigation"><a class="parent-today${dashboard?' is-active':''}" href="parent-dashboard.html"${dashboard?' aria-current="page"':''}>Home</a><a class="parent-records-link" data-nav-group="child" href="child-profile.html">My child</a><a class="parent-records-link" data-nav-group="play" href="activities.html">Play and observe</a><a class="parent-records-link" data-nav-group="specialists" href="support-areas.html">Support and specialists</a><a class="parent-records-link parent-appointments-link" href="bookings.html">Appointments and reports</a><a class="parent-messages-link" href="messages.html"${active==='messages.html'?' aria-current="page"':''}>Messages</a></nav></div><button id="sidebarClose" type="button" hidden tabindex="-1">Close</button></header>`;
document.body.classList.add('has-parent-navigation');
const header=document.getElementById('sidebar');document.body.prepend(header);
// Parent-only helpers; no shared/Specialist/Admin files are changed.
if(!document.querySelector('script[src*="next-step-toast.js"]')){const ns=document.createElement('script');ns.src=new URL('next-step-toast.js',document.currentScript.src).href;document.head.append(ns);const nc=document.createElement('link');nc.rel='stylesheet';nc.href=new URL('next-step-toast.css',document.currentScript.src).href;document.head.append(nc);}if(!document.querySelector('script[src*="lang-polish.js"]')){const lp=document.createElement('script');lp.src=new URL('lang-polish.js',document.currentScript.src).href;document.head.append(lp);}const cycleStyle=document.createElement('link');cycleStyle.rel='stylesheet';cycleStyle.href=new URL('parent-cycle-ui.css',document.currentScript.src).href;document.head.append(cycleStyle);const helpStyle=document.createElement('link');helpStyle.rel='stylesheet';helpStyle.href=new URL('help-bubble.css',document.currentScript.src).href;document.head.append(helpStyle);const helpScript=document.createElement('script');helpScript.src=new URL('help-bubble.js',document.currentScript.src).href;helpScript.async=false;document.head.append(helpScript);const navbarStyle=document.createElement('link');navbarStyle.rel='stylesheet';navbarStyle.href=new URL('parent-navbar.css',document.currentScript.src).href;document.head.append(navbarStyle);document.addEventListener('DOMContentLoaded',()=>document.head.append(navbarStyle));
const cycleScript=document.createElement('script');cycleScript.src=new URL('parent-cycle-ui.js',document.currentScript.src).href;cycleScript.async=false;document.head.append(cycleScript);
const discoveryLabels=[['parent-dashboard.html','Home','الرئيسية'],['child-profile.html','My child','طفلي'],['support-areas.html','Support','الدعم','Support and specialists','الدعم والمختصون'],['activities.html','Play and observe','نلعب ونلاحظ'],['milestones.html','Observations and growth','الملاحظات والنمو'],['specialists.html','Specialists','المختصون'],['bookings.html','Appointments','المواعيد','Appointments and reports','المواعيد والتقارير'],['messages.html','Messages','الرسائل']].map(([href,en,ar,fullEn,fullAr])=>{const a=[...header.querySelectorAll('.parent-primary-nav a')].find(a=>a.getAttribute('href')===href);if(!a)return null;const span=document.createElement('span');span.dataset.noTranslate='';a.textContent='';a.append(span);return {a,span,en,ar,fullEn:fullEn||en,fullAr:fullAr||ar};}).filter(Boolean);
const translateDiscovery=()=>discoveryLabels.forEach(({a,span,en,ar,fullEn,fullAr})=>{const isAr=document.documentElement.lang==='ar';span.textContent=isAr?ar:en;a.title=isAr?fullAr:fullEn;});translateDiscovery();document.addEventListener('DOMContentLoaded',translateDiscovery);new MutationObserver(translateDiscovery).observe(document.documentElement,{attributes:true,attributeFilter:['lang']});
header.querySelectorAll('.parent-primary-nav a').forEach(a=>{if(isCurrent(a.getAttribute('href'))&&!a.hash){a.setAttribute('aria-current','page');a.classList.add('is-active');a.closest('.parent-nav-explore')?.classList.add('is-active');}});
 // Opt in only this parent Navbar; no sounds on page load or other controls.
 if(window.RafiqUISounds)window.RafiqUISounds.attachNavigation(header);
 else{
  const soundScript=document.createElement('script');
  soundScript.src=new URL('../shared/ui-sounds.js',document.currentScript.src).href;
  soundScript.onload=()=>window.RafiqUISounds?.attachNavigation(header);
  document.head.append(soundScript);
 }

// Decorative line icons keep the existing links and menu controllers intact.
const navIcon=paths=>`<svg class="parent-nav-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false">${paths}</svg>`;
const icons=[
 ['.parent-appointments-link','<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M7 2v6m10-6v6M3 11h18m-11 4 2 2 4-4"/>'],
 ['.parent-primary-nav a[href="milestones.html"]','<path d="M4 3v17h17M8 16v-4m5 4V8m5 8V5"/>'],
 ['.parent-today','<path d="m3 10 9-7 9 7v10a1 1 0 0 1-1 1h-5v-7H9v7H4a1 1 0 0 1-1-1z"/>'],
 ['.parent-messages-link','<path d="M21 11.5a8.5 8.5 0 0 1-8.5 8.5H4l-2 2V11.5A8.5 8.5 0 0 1 10.5 3h2a8.5 8.5 0 0 1 8.5 8.5Z"/><path d="M7 10h10M7 14h6"/>'],
 ['[data-nav-group="child"]','<rect x="5" y="4" width="14" height="17" rx="2"/><path d="M9 4V2h6v2M9 10h6M9 14h6"/>'],
 ['[data-nav-group="play"]','<rect x="5" y="5" width="14" height="16" rx="2"/><path d="M9 5V3h6v2M9 11h6M9 15h6"/>'],
 ['[data-nav-group="specialists"]','<path d="M6 3v5a6 6 0 0 0 12 0V3M4 3h4m8 0h4M12 14v3a4 4 0 0 0 8 0v-2"/><circle cx="20" cy="12" r="3"/>'],
 ['.parent-account>summary','<circle cx="12" cy="7" r="4"/><path d="M5 21v-2a7 7 0 0 1 14 0v2"/>']
];
icons.forEach(([selector,paths])=>header.querySelector(selector)?.insertAdjacentHTML('afterbegin',navIcon(paths)));
// A disclosure keeps the full navigation accessible without a tall mobile header.
const nav=header.querySelector('.parent-primary-nav'),mobile=window.matchMedia('(max-width: 760px)');
const menuButton=document.createElement('button');menuButton.type='button';menuButton.className='parent-menu-toggle';menuButton.setAttribute('aria-controls','parentPrimaryNav');
menuButton.innerHTML=navIcon('<path d="M4 6h16M4 12h16M4 18h16"/>');header.querySelector('.parent-navigation-top').append(menuButton);
const accountSummary=header.querySelector('.parent-account>summary');for(const node of [...accountSummary.childNodes])if(node.nodeType===3&&node.textContent.trim()){const label=document.createElement('span');label.className='parent-account-label';node.replaceWith(label);label.append(node);}
function setNavigation(open=false){nav.hidden=mobile.matches&&!open;menuButton.setAttribute('aria-expanded',String(mobile.matches&&open));header.classList.toggle('parent-menu-open',mobile.matches&&open);}
function navigationLanguage(){const ar=document.documentElement.lang==='ar';menuButton.setAttribute('aria-label',ar?'قائمة التنقّل':'Navigation menu');const exploreLabel=header.querySelector('.parent-nav-explore-label');if(exploreLabel)exploreLabel.textContent=ar?'استكشفوا أكثر':'Explore more';accountSummary.setAttribute('aria-label',ar?'حسابي':'My account');nav.setAttribute('aria-label',ar?'تنقّل الأهل':'Parent navigation');}
menuButton.addEventListener('click',()=>{setNavigation(nav.hidden);header.querySelectorAll('details[open]').forEach(item=>{item.open=false;});document.getElementById('childDropdown').hidden=true;});mobile.addEventListener('change',()=>setNavigation());
document.addEventListener('click',event=>{if(mobile.matches&&!header.contains(event.target))setNavigation();});
document.addEventListener('keydown',event=>{if(event.key==='Escape'&&mobile.matches&&!nav.hidden){setNavigation();menuButton.focus();}});
nav.addEventListener('click',event=>{if(event.target.closest('a')&&mobile.matches)setNavigation();});
navigationLanguage();setNavigation();new MutationObserver(navigationLanguage).observe(document.documentElement,{attributes:true,attributeFilter:['lang']});
const accountPanel=header.querySelector('.parent-account>.parent-nav-panel');
accountPanel.classList.add('parent-account-card');
accountPanel.insertAdjacentHTML('afterbegin',`<div class="parent-account-card-heading"><span class="parent-account-emblem" aria-hidden="true">${navIcon('<circle cx="12" cy="7" r="4"/><path d="M5 21v-2a7 7 0 0 1 14 0v2"/>')}</span><div><strong>My account</strong><p>Account, language & privacy</p></div></div>`);
const accountIcons=[
 '<path d="M4 7h16M4 17h16"/><circle cx="9" cy="7" r="3"/><circle cx="15" cy="17" r="3"/>',
 '<rect x="3" y="5" width="18" height="14" rx="3"/><path d="M3 10h18M7 15h4"/>',
 '<circle cx="12" cy="12" r="9"/><path d="M9.5 9a2.5 2.5 0 0 1 5 0c0 2-2.5 2-2.5 4M12 17h.01"/>'
];
accountPanel.querySelectorAll(':scope > a').forEach((item,index)=>{
 const copy=document.createElement('div');copy.className='parent-account-item-copy';
 while(item.firstChild)copy.append(item.firstChild);
 item.append(copy);
 item.insertAdjacentHTML('afterbegin',`<span class="parent-account-item-icon">${navIcon(accountIcons[index])}</span>`);
 item.insertAdjacentHTML('beforeend',navIcon('<path d="m9 6 6 6-6 6"/>'));
});
accountPanel.querySelector('#logoutButton').insertAdjacentHTML('afterbegin',navIcon('<path d="M9 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h4M10 12h11m-4-4 4 4-4 4"/>'));
// Keep the guide available from every parent page, including returning visits.
(window.RafiqArabicTemplates=window.RafiqArabicTemplates||[]).push({en:'{0} unread messages and recommendations',ar:'{0} رسائل وتوصيات غير مقروءة'},{en:'{0} appointment and report updates',ar:'{0} تحديثات للمواعيد والتقارير'});
const registerGuideCopy=()=>Object.assign(window.RafiqHomeArabic=window.RafiqHomeArabic||{}, {'How to use Rafiq':'كيف تستخدموا رفيق','Learn about the services anytime':'تعرّفوا على الخدمات بأي وقت','Messages':'الرسائل','My child’s records':'سجلات طفلي','Account, language & privacy':'الحساب واللغة والخصوصية','Your account, children and preferences.':'حسابكم وأطفالكم وتفضيلاتكم.','← Home':'→ الرئيسية','My child':'طفلي','Play and observe':'نلعب ونلاحظ','Support and specialists':'الدعم والمختصون','Support areas':'مجالات الدعم','Activities':'الأنشطة','About my child':'بطاقة طفلي','Memories':'الذكريات','Practice at home':'نطبّق بالبيت','Activity and growth':'الأنشطة والنمو','Specialists':'المختصون','My specialists':'مختصّيني','Child profile':'ملف الطفل','Health and vaccines':'الصحة والمطاعيم','Growth journal':'سجل النمو','Activity with my child':'نشاط مع طفلي','I have a concern':'عندي قلق','Find a specialist':'البحث عن مختص','Appointments and reports':'المواعيد والتقارير','My plan and payments':'خطتي والمدفوعات','My account':'حسابي','Ask Rafiq':'اسألوا رفيق','Review your child’s information':'راجعوا معلومات طفلكم','Follow-up conversations with your specialists':'محادثات المتابعة مع مختصّيكم'});registerGuideCopy();document.addEventListener('DOMContentLoaded',registerGuideCopy);
const permanentGuide=document.createElement('a');permanentGuide.href='guide.html';permanentGuide.className='parent-guide-link';permanentGuide.innerHTML='<span class="parent-account-item-icon">'+navIcon(accountIcons[2])+'</span><div class="parent-account-item-copy"><strong>How to use Rafiq</strong><span>Learn about the services anytime</span></div>'+navIcon('<path d="m9 6 6 6-6 6"/>');accountPanel.insertBefore(permanentGuide,accountPanel.querySelector('#logoutButton'));
// Language switch inside "My account": same storage keys as Settings, works on every parent page.
const langRow=document.createElement('div');langRow.className='parent-account-language';langRow.setAttribute('role','group');langRow.dataset.noTranslate='';
const langTitle=document.createElement('span');langTitle.className='parent-account-language-title';
const langButtons=[['ar','العربية'],['en','English']].map(([code,label])=>{const b=document.createElement('button');b.type='button';b.dataset.lang=code;b.textContent=label;b.lang=code;b.addEventListener('click',()=>{const current=document.documentElement.lang==='en'?'en':'ar';if(current===code)return;try{const owner=RafiqData.identity('rafiqParentUserId');if(owner)RafiqData.setItem('rafiqLanguage_'+owner,code);RafiqData.setItem('rafiqLanguage',code);}catch{}if(window.RafiqLanguage?.setLanguage)window.RafiqLanguage.setLanguage(code);else location.reload();paintLang();});return b;});
langRow.append(langTitle,...langButtons);
function paintLang(){const ar=document.documentElement.lang!=='en';langTitle.textContent=ar?'اللغة':'Language';langRow.setAttribute('aria-label',ar?'لغة الموقع':'Site language');langButtons.forEach(b=>{const on=(b.dataset.lang==='en')!==ar;b.setAttribute('aria-pressed',String(on));b.classList.toggle('is-on',on);});}
paintLang();new MutationObserver(paintLang).observe(document.documentElement,{attributes:true,attributeFilter:['lang']});
accountPanel.insertBefore(langRow,accountPanel.querySelector('#logoutButton'));
// The children menu, shared with Home: picture, name, age, and a tick on the child being viewed.
// Picking a child keeps the parent on the same page, except pages opened for one appointment, report or conversation.
const perChildPages=['parent-dashboard.html','child-profile.html','health.html','album.html','activities.html','daily-activity.html','milestones.html','support-areas.html','specialists.html','specialist-profile.html','booking.html','bookings.html','specialist-report.html','support-practice.html','follow-up-request.html','messages.html','screening.html','ai-assistant.html'];
window.RafiqChildMenu=(children,currentId)=>{
 const list=document.getElementById('childDropdownList'),kept=['specialist-profile.html','booking.html','follow-up-request.html'].includes(page)&&new URLSearchParams(location.search).get('specialist');
 const isDrawn=c=>!c.photo&&!c.avatar&&['male','female'].includes(c.gender);
 const draw=()=>{const now=children.find(c=>c.id===currentId),chip=header.querySelector('.parent-child-avatar');if(now&&chip){chip.classList.toggle('is-boy',isDrawn(now)&&now.gender==='male');chip.classList.toggle('is-girl',isDrawn(now)&&now.gender==='female');}
  const ar=document.documentElement.lang==='ar';list.replaceChildren(...children.map(item=>{
  const button=document.createElement('button'),face=document.createElement('span'),copy=document.createElement('span'),name=document.createElement('strong'),age=document.createElement('small');
  button.type='button';button.className='dropdown-child-button';button.dataset.noTranslate='';face.className='child-menu-face';copy.className='child-menu-copy';
  if(isDrawn(item))face.classList.add(item.gender==='male'?'is-boy':'is-girl');else if(window.RafiqChildAvatar)window.RafiqChildAvatar.render(face,item);else face.textContent=(item.name||'?').charAt(0).toUpperCase();
  name.textContent=item.name||(ar?'طفلكم':'Your child');name.dir='auto';
  const a=window.RafiqSetup.childContext(item).chronological;age.textContent=a?window.RafiqChildAge(a,ar):'';
  copy.append(name,age);button.append(face,copy);
  if(item.id===currentId){button.classList.add('active');button.setAttribute('aria-current','true');}
  button.addEventListener('click',()=>{if(item.id===currentId){document.getElementById('childDropdown').hidden=true;return;}if(window.RafiqFamily)window.RafiqFamily.select(item.id);else RafiqData.setItem('rafiqCurrentChildId',item.id);location.assign((perChildPages.includes(page)?page:'parent-dashboard.html')+'?child='+encodeURIComponent(item.id)+(kept?'&specialist='+encodeURIComponent(kept):''));});
  return button;}));};
 draw();new MutationObserver(draw).observe(document.documentElement,{attributes:true,attributeFilter:['lang']});document.addEventListener('rafiq-child-change',()=>{const fresh=window.RafiqSetup.readChildren();children=children.map(c=>fresh.find(x=>x.id===c.id)||c);draw();});
};
// Short age for people: "3 years, 9 months".
window.RafiqChildAge=(a,ar)=>{const y=Math.floor(a.totalMonths/12),m=a.totalMonths%12;
 if(!ar)return [y?y+(y===1?' year':' years'):'',m||!y?m+(m===1?' month':' months'):''].filter(Boolean).join(', ');
 const word=(n,one,two,few,many)=>n===1?one:n===2?two:n<=10?n+' '+few:n+' '+many;
 return [y?word(y,'سنة','سنتين','سنوات','سنة'):'',m?word(m,'شهر','شهرين','أشهر','شهر'):(!y?'أقل من شهر':'')].filter(Boolean).join(' و');};
const dropdown=document.getElementById('childDropdown'),switcher=document.getElementById('childSwitcherButton'),menus=[...header.querySelectorAll('details')];
const closeMenus=except=>menus.forEach(item=>{if(item!==except)item.open=false;});
const logoutDialog=document.createElement('dialog');
logoutDialog.className='parent-logout-dialog';
logoutDialog.setAttribute('aria-labelledby','logoutDialogTitle');
logoutDialog.setAttribute('aria-describedby','logoutDialogDescription');
logoutDialog.innerHTML=`<form method="dialog"><span class="parent-logout-emblem">${navIcon('<path d="M9 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h4M10 12h11m-4-4 4 4-4 4"/>')}</span><h2 id="logoutDialogTitle"></h2><p id="logoutDialogDescription"></p><div class="parent-logout-actions"><button type="submit" value="cancel" class="parent-logout-cancel" autofocus></button><button type="submit" value="confirm" class="parent-logout-confirm"></button></div></form>`;
document.body.append(logoutDialog);
logoutDialog.addEventListener('close',()=>{
 document.body.classList.remove('parent-logout-open');
 if(logoutDialog.returnValue==='confirm'){window.RafiqLogout();}
});
logoutDialog.addEventListener('click',event=>{if(event.target!==logoutDialog)return;const box=logoutDialog.getBoundingClientRect();if(event.clientX<box.left||event.clientX>box.right||event.clientY<box.top||event.clientY>box.bottom)logoutDialog.close('cancel');});
menus.forEach(item=>item.addEventListener('toggle',()=>{if(item.open){closeMenus(item);dropdown.hidden=true;}}));
document.addEventListener('click',event=>{
if(!header.contains(event.target))closeMenus();
if(!dashboard){if(event.target.closest('#childSwitcherButton')){dropdown.hidden=!dropdown.hidden;if(!dropdown.hidden)closeMenus();}else if(!event.target.closest('.child-switcher'))dropdown.hidden=true;}
if(event.target.closest('#logoutButton, #privacyLogoutButton')){
 event.preventDefault();event.stopImmediatePropagation();
 if(logoutDialog.open)return;
 const arabic=document.documentElement.lang==='ar';
 logoutDialog.querySelector('h2').textContent=arabic?'تسجيل الخروج؟':'Log out of Rafiq?';
 logoutDialog.querySelector('p').textContent=arabic?'هل أنت متأكد أنك تريد إنهاء جلستك الحالية؟':'Are you sure you want to end your current session?';
 logoutDialog.querySelector('.parent-logout-cancel').textContent=arabic?'إلغاء':'Cancel';
 logoutDialog.querySelector('.parent-logout-confirm').textContent=arabic?'تسجيل الخروج':'Log out';
 logoutDialog.returnValue='';
 document.body.classList.add('parent-logout-open');
 logoutDialog.showModal();
}
},true);
new MutationObserver(()=>{switcher.setAttribute('aria-expanded',String(!dropdown.hidden));if(!dropdown.hidden)closeMenus();}).observe(dropdown,{attributes:true,attributeFilter:['hidden']});
document.addEventListener('keydown',event=>{if(event.key!=='Escape')return;const open=menus.find(item=>item.open);if(open){open.open=false;open.querySelector('summary').focus();}if(!dropdown.hidden){dropdown.hidden=true;switcher.focus();}});
function renderNavigationBadges(){const account=RafiqData.identity('rafiqParentUserId');if(!account)return;const counts=navigationBadges(account);document.querySelectorAll('.parent-nav-badge').forEach(n=>n.remove());function badge(selector,count,label){if(!count)return;document.querySelectorAll(selector).forEach(target=>{const b=document.createElement('span');b.className='parent-nav-badge';b.textContent=String(count);b.setAttribute('aria-label',count+' '+label);target.append(b);});}badge('[data-nav-group="specialists"],.parent-primary-nav a[href="messages.html"],.parent-records-tabs a[href="messages.html"]',counts.messages,'unread messages and recommendations');badge('.parent-primary-nav a[href="bookings.html"],.parent-records-tabs a[href="bookings.html"]',counts.appointments,'appointment and report updates');}
window.addEventListener('storage',renderNavigationBadges);window.addEventListener('focus',renderNavigationBadges);window.addEventListener('rafiq:conversation',renderNavigationBadges);window.addEventListener('rafiq:care-updated',renderNavigationBadges);window.addEventListener('rafiqNotificationsChanged',renderNavigationBadges);document.addEventListener('DOMContentLoaded',renderNavigationBadges);
document.addEventListener('DOMContentLoaded',()=>{
const tabCurrent=href=>href.split('?')[0]===page||(href==='activities.html'&&page==='daily-activity.html')||(href==='bookings.html'&&page==='specialist-report.html')||(href==='specialists.html'&&['booking.html','specialist-profile.html'].includes(page))||(href==='support-areas.html'&&['support-detail.html','support-discovery.html','support-journey.html','support-visit.html','support-tools.html','start-guide.html'].includes(page))||(href==='bookings.html'&&page==='follow-up-request.html');
const currentGroup=groups.find(([,items])=>items.some(item=>tabCurrent(item[0])));
if(currentGroup){
 const [title,items,station]=currentGroup;
 document.querySelectorAll('.parent-primary-nav a[href="'+station+'"]').forEach(a=>{a.classList.add('is-active');if(!a.hasAttribute('aria-current'))a.setAttribute('aria-current','true');});
 const tabs=document.createElement('nav');
 tabs.className='parent-records-tabs';
 tabs.setAttribute('aria-label',title);
 const tabIcons={'child-profile.html':'<circle cx="12" cy="8" r="4"/><path d="M4.5 20a7.5 7.5 0 0 1 15 0"/>','health.html':'<path d="M12 20s-7.5-4.6-7.5-10.2A4.3 4.3 0 0 1 12 7.200a4.3 4.3 0 0 1 7.5 2.600C19.5 15.4 12 20 12 20Z"/>','album.html':'<path d="M4 5h16v14H4z"/><circle cx="9" cy="10" r="1.5"/><path d="m5 18 5-5 3 3 3-3 4 4"/>','activities.html':'<path d="M4 13h7v7H4zM13 13h7v7h-7zM8.5 4h7v7h-7z"/>','milestones.html':'<path d="M4 19h16M6 15l4-4 3 3 5-7"/>','support-areas.html':'<path d="M4 5h7v7H4zM13 5h7v7h-7zM4 14h7v6H4zM13 14h7v6h-7z"/>','screening.html':'<circle cx="12" cy="12" r="8.5"/><path d="M9.7 9.500a2.4 2.4 0 1 1 3.5 2.100c-.8.4-1.2.9-1.2 1.900M12 16.500v.01"/>','specialists.html':'<circle cx="11" cy="11" r="6.5"/><path d="m16 16 4 4"/>','bookings.html':'<path d="M4 6h16v14H4zM8 3v5M16 3v5M4 11h16"/>','support-practice.html':'<path d="m4 11 8-7 8 7M6 10v10h12V10"/>'};
 tabs.innerHTML=items.map(([href,label])=>`<a href="${href}"${tabCurrent(href)?' aria-current="page"':''}>${navIcon(tabIcons[href]||'')}<span class="parent-tab-label">${label}</span></a>`).join('');tabs.dataset.noTranslate='';const tabLabels=[...tabs.querySelectorAll('a')].map(x=>x.textContent);const paintTabs=()=>{const ar=document.documentElement.lang==='ar',dict=window.RafiqHomeArabic||{};tabs.querySelectorAll('a').forEach((x,i)=>{x.querySelector('.parent-tab-label').textContent=ar?(dict[tabLabels[i]]||tabLabels[i]):tabLabels[i];});};paintTabs();new MutationObserver(paintTabs).observe(document.documentElement,{attributes:true,attributeFilter:['lang']});
 (document.querySelector('main.main-content')||document.querySelector('main'))?.prepend(tabs);
}
renderNavigationBadges();
// Existing controllers still bind these controls during the gradual migration.
if(!document.getElementById('menuButton')){const button=document.createElement('button');button.id='menuButton';button.hidden=true;button.type='button';header.append(button);}
if(!document.getElementById('sidebarOverlay')){const overlay=document.createElement('div');overlay.id='sidebarOverlay';overlay.hidden=true;document.body.append(overlay);}
if(dashboard)return;
try{const stored=window.RafiqSetup.readChildren(),children=Array.isArray(stored)?stored:[],id=(page==='child-profile.html'?new URLSearchParams(location.search).get('child'):null)||(window.RafiqFamily ? window.RafiqFamily.selected() : RafiqData.getItem('rafiqCurrentChildId')),child=children.find(item=>item.id===id)||children[0];
if(child){(window.RafiqFamily ? window.RafiqFamily.select(child.id) : RafiqData.setItem('rafiqCurrentChildId',child.id));
const visitPages=['milestones.html','challenges.html','screening.html','health.html','album.html','ai-assistant.html','specialists.html','bookings.html'];
if(visitPages.includes(page))RafiqData.setItem('rafiqLastVisit_'+child.id,JSON.stringify({page,visitedAt:new Date().toISOString()}));
document.getElementById('childAvatar').textContent=(child.name||'?').charAt(0).toUpperCase();document.getElementById('childName').textContent=child.name||'Your child';document.getElementById('childAge').textContent=window.RafiqSetup.formatAge(window.RafiqSetup.childContext(child).chronological)||'Review date of birth';}else document.getElementById('childName').textContent='Add your child';
window.RafiqChildMenu(children,child?.id);
}catch{/* Keep navigation usable when browser storage is unavailable. */}
});
})();
