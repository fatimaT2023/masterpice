/* Preview access routing. Production must enforce approval on the server too. */
(()=>{'use strict';
 const read=(storage,key,fallback)=>{try{return JSON.parse(storage.getItem(key)||'null')??fallback;}catch{return fallback;}};
 const users=read(RafiqData,'rafiqUsers',[]),directory=read(RafiqData,'rafiqSpecialists',[]);
 const userId=RafiqData.identity('rafiqSpecialistRegistrationUserId');
 const user=Array.isArray(users)?users.find(u=>u?.id===userId&&u.role==='specialist'):null;
 const id=sessionStorage.getItem('rafiqSpecialistId')||(!user?RafiqData.getItem('rafiqCurrentSpecialistId'):null);
 const saved=read(RafiqData,'rafiqSpecialistProfile',null);
 const matches=p=>p&&(user?p.email?.toLowerCase()===user.email?.toLowerCase():id&&p.id===id);
 const profile=(Array.isArray(directory)?directory.find(matches):null)||(matches(saved)?saved:null);
 const disabled=(user&&window.RafiqAccountStatus?.inactive(user))||(profile&&window.RafiqAccountStatus?.inactive({...profile,role:'specialist'}));
 if(disabled){sessionStorage.clear();location.replace('../Account/Login?account=inactive');return;}
 const approved=profile?.status==='approved'&&profile.verificationStatus!=='rejected';
 window.RafiqSpecialistAccess={user,profile,approved};
 if(profile){RafiqData.setItem('rafiqSpecialistProfile',JSON.stringify(profile));RafiqData.setItem('rafiqCurrentSpecialistId',profile.id);sessionStorage.setItem('rafiqSpecialistId',profile.id);}
 // A link can name its appointment: BookingDetails?booking=RFQ-1 (also Consultation and ReportForm).
 const asked=new URLSearchParams(location.search).get('booking');if(asked)sessionStorage.setItem('rafiqSelectedSpecialistBooking',asked);
 const onboarding=location.pathname.endsWith('/SpecialistOnboarding');
 if(!onboarding&&!approved){document.documentElement.classList.add('specialist-access-redirect');location.replace('SpecialistOnboarding');}
 if(onboarding&&approved)location.replace('SpecialistDashboard');
})();
