/* Membership presentation; stored records remain readable on every plan. */
document.addEventListener('DOMContentLoaded',()=>{
 const api=window.RafiqMembership;if(!api)return;const page=location.pathname.split('/').pop();
 const note=document.createElement('p');note.className='membership-access-note';
 if(page==='Onboarding'&&!new URLSearchParams(location.search).has('edit')){note.textContent='Free includes 1 child profile. Plus supports up to 5. Existing profiles and records remain accessible after a plan ends.';document.getElementById('childForm')?.before(note);
  let children=[];try{children=window.RafiqSetup.readChildren();}catch{}
  if(!api.canAdd(children)){
   document.getElementById('childForm')?.classList.remove('membership-blocked');
   note.textContent=api.state().active?'Plus supports up to 5 child profiles. Existing profiles remain accessible.':'The free plan includes one child. Upgrade to Plus to add up to 5 children. Existing records stay accessible.';
   const actions=document.createElement('p'),upgrade=document.createElement('a'),back=document.createElement('a');upgrade.href='Subscription';upgrade.textContent='View plans';back.href='ChildProfile';back.textContent='Open existing child profile';actions.className='membership-actions';actions.append(upgrade,back);note.after(actions);
  }}
});
