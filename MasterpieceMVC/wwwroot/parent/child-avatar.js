/* Local profile presentation only. Never attached to messages, reports or AI requests. */
(()=>{
'use strict';
const animals=['bear','bunny','cat','fox','star','moon'],colors=['#f6d9e6','#d5eafb','#d9eee3','#f7e3c7','#e4def7','#f6edb9'];
const sheet=document.createElement('link');sheet.rel='stylesheet';sheet.href=new URL('child-avatar.css',document.currentScript.src).href;document.head.append(sheet);
const say=(en,ar)=>document.documentElement.lang==='ar'?ar:en;
const text=en=>document.documentElement.lang==='ar'?(window.RafiqHomeArabic?.[en]||en):en;
const line='#5b4a42';
const drawings={ // each on an 80 x 80 card: ears or shape behind, then the face
 bear:'<g fill="#c99566"><circle cx="20" cy="25" r="11"/><circle cx="60" cy="25" r="11"/><ellipse cx="40" cy="44" rx="28" ry="25"/></g><g fill="#eccba4"><circle cx="20" cy="25" r="5.5"/><circle cx="60" cy="25" r="5.5"/><ellipse cx="40" cy="52" rx="12" ry="9"/></g>',
 bunny:'<g fill="#fff"><ellipse cx="29" cy="20" rx="8" ry="17"/><ellipse cx="51" cy="20" rx="8" ry="17"/><ellipse cx="40" cy="48" rx="26" ry="23"/></g><g fill="#f7bfcd"><ellipse cx="29" cy="21" rx="3.6" ry="11"/><ellipse cx="51" cy="21" rx="3.6" ry="11"/></g>',
 cat:'<g fill="#8f9bb3"><path d="M14 40 16 12 36 25ZM66 40 64 12 44 25Z"/><ellipse cx="40" cy="45" rx="28" ry="24"/></g><path fill="#f3c5cf" d="m19 28 1-9 8 6ZM61 28l-1-9-8 6Z"/><ellipse cx="40" cy="54" rx="11" ry="8" fill="#e8ecf4"/>',
 fox:'<g fill="#e88a4a"><path d="M12 40 13 9 36 25ZM68 40 67 9 44 25Z"/><ellipse cx="40" cy="44" rx="28" ry="24"/></g><path fill="#fff4e8" d="M14 50c7-3 17-1 26 9 9-10 19-12 26-9-4 11-14 18-26 18S18 61 14 50Z"/>',
 star:'<path fill="#f8cb54" stroke="#f8cb54" stroke-width="8" stroke-linejoin="round" d="m40 12 8.5 18.5 20 2.5-14.5 14 3.5 20L40 57.5 22.5 67 26 47 11.5 33l20-2.500Z"/>',
 moon:'<path fill="#a99be0" d="M50 9a32 32 0 1 0 22 46A27 27 0 0 1 50 9Z"/>'};
function illustration(kind){
 const at={star:[40,42],moon:[31,46]}[kind]||[40,44],[x,y]=at,gap=kind==='moon'?8:10;
 const nose=['bear','cat','fox','bunny'].includes(kind)?`<ellipse cx="${x}" cy="${y+(kind==='fox'?11:6)}" rx="3" ry="2.2" fill="${kind==='bunny'?'#ee92a6':line}"/>`:'';
 const mouth=y+(nose?(kind==='fox'?15:10):5);
 return `<svg viewBox="0 0 80 80" aria-hidden="true" style="width:80%;height:80%">${drawings[kind]}<g fill="${line}"><circle cx="${x-gap}" cy="${y}" r="3"/><circle cx="${x+gap}" cy="${y}" r="3"/></g><g fill="#f2849a" opacity=".5"><circle cx="${x-gap-6}" cy="${y+8}" r="3.5"/><circle cx="${x+gap+6}" cy="${y+8}" r="3.5"/></g>${nose}<path d="M${x-4} ${mouth}q4 4 8 0" fill="none" stroke="${line}" stroke-width="2" stroke-linecap="round"/></svg>`;
}
function render(el,child){
 if(!el)return;el.replaceChildren();el.style.overflow='hidden';el.style.borderRadius='50%';
 if(/^data:image\/(jpeg|png|webp|gif);base64,/i.test(child?.photo||'')){
  const img=document.createElement('img');img.src=child.photo;img.alt=child.name||text('Your child');img.style.cssText='width:100%;height:100%;object-fit:cover;display:block;border-radius:inherit';el.append(img);
 }else if(animals.includes(child?.avatar)){el.style.backgroundColor=colors.includes(child.avatarColor)?child.avatarColor:colors[0];el.innerHTML=illustration(child.avatar);}
 else{el.style.removeProperty('background-color');el.textContent=Array.from(child?.name||'?')[0].toUpperCase();}
}
let activeDialog=null;
function pick(child,onSave){
 if(activeDialog?.open)return;
 const dialog=document.createElement('dialog');activeDialog=dialog;dialog.className='child-avatar-dialog';dialog.setAttribute('aria-labelledby','avatarPickerTitle');
const drawn=child.gender==='female'?'is-girl':child.gender==='male'?'is-boy':'';
 const icon=d=>'<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">'+d+'</svg>';
 dialog.dataset.noTranslate='';
 dialog.innerHTML=`<form method="dialog"><header class="av-head"><div><h2 id="avatarPickerTitle"></h2><p>${say('Only you and the family members you invite can see it.','بس إنتو واللي بتعزموهم من العيلة بتشوفوها.')}</p></div><button value="cancel" class="av-close" aria-label="${say('Close','إغلاق')}">✕</button></header>
 <div class="av-stage"><canvas width="256" height="256" tabindex="0" aria-label="${say('Photo crop: drag or use the arrow keys to move it','قص الصورة: اسحبوها أو حرّكوها بالأسهم')}"></canvas><div class="av-preview"></div><label class="av-zoom"><span>${say('Drag to move, slide to zoom','اسحبوا لتحريكها، وكبّروها من هون')}</span><input type="range" min="1" max="3" step="0.01" value="1" aria-label="${say('Zoom','تكبير')}"></label></div>
 <div class="av-choices"><div class="av-upload"><button type="button" data-upload>${icon('<path d="M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3M12 15V4M7.5 8.5 12 4l4.5 4.5"/>')}${say('Upload a photo','ارفعوا صورة')}</button><button type="button" data-camera>${icon('<path d="m8 6 1.5-2h5L16 6h4v13H4V6Z"/><circle cx="12" cy="12.5" r="3.5"/>')}${say('Take a photo','صوّروا هلأ')}</button></div><input type="file" accept="image/*" data-file hidden><input type="file" accept="image/*" capture="user" data-capture hidden>
 <fieldset><legend>${say('Or pick a character','أو اختاروا شخصية')}</legend><div class="av-options"></div></fieldset><fieldset data-colors><legend>${say('Background color','لون الخلفية')}</legend><div class="av-colors"></div></fieldset><p class="av-status" role="status"></p></div>
 <footer class="av-actions"><button value="cancel">${say('Cancel','إلغاء')}</button><button type="button" data-save>${say('Save','حفظ')}</button></footer></form>`;
 dialog.querySelector('h2').textContent=say('A picture for ','صورة لـ ')+(child.name||say('your child','طفلكم'));
 document.body.append(dialog);
 const q=s=>dialog.querySelector(s),canvas=q('canvas'),ctx=canvas.getContext('2d'),preview=q('.av-preview'),zoom=q('[type=range]'),status=q('.av-status'),save=q('[data-save]');
 let photo=child.photo||null,avatar=child.avatar||null,color=child.avatarColor||colors[0],img=null,offset={x:0,y:0},drag=null,loading=0,removed=false,stream=null;
 const video=document.createElement('video'),capture=document.createElement('button');video.autoplay=true;video.playsInline=true;video.muted=true;video.hidden=true;capture.type='button';capture.className='av-shoot';capture.textContent=say('Take it','التقطوا الصورة');capture.hidden=true;q('.av-stage').append(video,capture);
 function stopCamera(){stream?.getTracks().forEach(track=>track.stop());stream=null;video.srcObject=null;video.hidden=true;capture.hidden=true;if(dialog.open)update();}
 capture.onclick=()=>{if(!video.videoWidth)return;const shot=document.createElement('canvas');shot.width=video.videoWidth;shot.height=video.videoHeight;shot.getContext('2d').drawImage(video,0,0);shot.toBlob(blob=>{stopCamera();if(blob)load(blob);},'image/jpeg',.9);};
 function draw(){if(!img)return;const scale=Math.max(256/img.width,256/img.height)*Number(zoom.value),w=img.width*scale,h=img.height*scale;offset.x=Math.max(-(w-256)/2,Math.min((w-256)/2,offset.x));offset.y=Math.max(-(h-256)/2,Math.min((h-256)/2,offset.y));ctx.fillStyle='#fff';ctx.fillRect(0,0,256,256);ctx.drawImage(img,128-w/2+offset.x,128-h/2+offset.y,w,h);}
 function update(){canvas.hidden=!img;preview.hidden=!!img;q('.av-zoom').hidden=!img;const filming=!video.hidden;if(filming){canvas.hidden=true;preview.hidden=true;}
  const plain=!img&&!photo&&!avatar;preview.className='av-preview'+(plain&&drawn?' av-face '+drawn:'');if(!img)render(preview,{name:child.name,photo,avatar,avatarColor:color});q('[data-colors]').hidden=!avatar||!!img;q('[data-default]').setAttribute('aria-pressed',String(plain&&!filming));dialog.querySelectorAll('[data-avatar]').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.avatar===avatar&&!photo&&!img)));dialog.querySelectorAll('[data-color]').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.color===color)));}
 async function load(file){
  const request=++loading;status.textContent='';
  if(!file||!file.type.startsWith('image/')){status.textContent=say('Please choose an image.','اختاروا ملف صورة.');return;}
  if(file.size>8*1024*1024){status.textContent=say('Please choose a photo under 8 MB.','اختاروا صورة أصغر من 8 ميجابايت.');return;}
  const url=URL.createObjectURL(file);save.disabled=true;
  try{const candidate=new Image();candidate.src=url;await candidate.decode();if(request!==loading||!dialog.open)return;img=candidate;photo=null;avatar=null;removed=false;offset={x:0,y:0};zoom.value='1';draw();update();}catch{if(request===loading)status.textContent=say('This image could not be opened. Please choose another.','ما قدرنا نفتح هالصورة. جرّبوا غيرها.');}finally{URL.revokeObjectURL(url);if(request===loading)save.disabled=false;}
 }
 // The drawn baby (or the first letter) is the first choice; picking it takes a saved photo away.
 const plainButton=document.createElement('button');plainButton.type='button';plainButton.dataset.default='';plainButton.className=drawn?'av-face '+drawn:'';plainButton.style.backgroundColor='rgba(var(--av-rgb),.12)';plainButton.textContent=Array.from(child.name||'?')[0].toUpperCase();plainButton.setAttribute('aria-label',say('Default picture','الصورة الأساسية'));plainButton.onclick=()=>{loading++;save.disabled=false;img=null;photo=null;avatar=null;removed=true;stopCamera();update();};q('.av-options').append(plainButton);
 for(const kind of animals){const b=document.createElement('button');b.type='button';b.dataset.avatar=kind;b.setAttribute('aria-label',text(kind));b.innerHTML=illustration(kind);b.style.backgroundColor=colors[animals.indexOf(kind)];b.onclick=()=>{stopCamera();loading++;save.disabled=false;img=null;photo=null;if(avatar!==kind)color=colors[animals.indexOf(kind)];avatar=kind;removed=false;update();};q('.av-options').append(b);}
 for(const value of colors){const b=document.createElement('button');b.type='button';b.dataset.color=value;b.style.backgroundColor=value;b.setAttribute('aria-label',text(['Pink','Blue','Mint','Peach','Lavender','Yellow'][colors.indexOf(value)]));b.onclick=()=>{color=value;update();};q('.av-colors').append(b);}
 q('[data-upload]').onclick=()=>{stopCamera();q('[data-file]').click();};q('[data-camera]').onclick=async()=>{
  if(!navigator.mediaDevices?.getUserMedia){q('[data-capture]').click();return;}
  stopCamera();try{const media=await navigator.mediaDevices.getUserMedia({video:{facingMode:'user'},audio:false});if(!dialog.open){media.getTracks().forEach(track=>track.stop());return;}stream=media;video.srcObject=media;img=null;video.hidden=false;capture.hidden=false;update();capture.focus();}catch{status.textContent=say('Camera unavailable. You can upload a photo instead.','الكاميرا مش متاحة. بتقدروا ترفعوا صورة.');}
 };
 for(const input of dialog.querySelectorAll('[type=file]'))input.onchange=()=>{if(input.files[0])load(input.files[0]);input.value='';};
 zoom.oninput=draw;
 canvas.onpointerdown=e=>{if(!img)return;drag={x:e.clientX,y:e.clientY};canvas.setPointerCapture(e.pointerId);};
 canvas.onpointermove=e=>{if(!drag)return;const ratio=256/canvas.getBoundingClientRect().width;offset.x+=(e.clientX-drag.x)*ratio;offset.y+=(e.clientY-drag.y)*ratio;drag={x:e.clientX,y:e.clientY};draw();};
 canvas.onpointerup=canvas.onpointercancel=()=>{drag=null;};
 canvas.onkeydown=e=>{const delta={ArrowLeft:[-4,0],ArrowRight:[4,0],ArrowUp:[0,-4],ArrowDown:[0,4]}[e.key];if(delta&&img){e.preventDefault();offset.x+=delta[0];offset.y+=delta[1];draw();}};
 save.onclick=()=>{try{
  const current=window.RafiqSetup.readChildren().find(c=>c.id===child.id);if(!current)throw Error(text('This child profile could not be found.'));
  const updated={...current};delete updated.photo;delete updated.avatar;delete updated.avatarColor;
  if(!removed){if(img)updated.photo=canvas.toDataURL('image/jpeg',.8);else if(photo)updated.photo=photo;else if(avatar){updated.avatar=avatar;updated.avatarColor=color;}}
  window.RafiqSetup.writeChildren([updated]);document.dispatchEvent(new Event('rafiq-child-change'));onSave?.(updated);dialog.close('save');
 }catch(error){status.textContent=error.message||say('We could not save this photo. Please try again.','ما قدرنا نحفظ الصورة. جرّبوا كمان مرة.');}};
 dialog.addEventListener('close',()=>{loading++;stopCamera();dialog.remove();activeDialog=null;document.body.classList.remove('child-avatar-open');},{once:true});
 dialog.addEventListener('click',e=>{if(e.target!==dialog)return;const r=dialog.getBoundingClientRect();if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)dialog.close('cancel');});
 update();document.body.classList.add('child-avatar-open');dialog.showModal();q('[data-save]').focus({preventScroll:true});dialog.scrollTop=0;
}
window.RafiqChildAvatar={render,pick};
function sync(){try{const list=window.RafiqSetup?.readChildren()||[],id=window.RafiqFamily?.selected(),child=list.find(c=>c.id===id)||list[0];if(!child)return;for(const id of ['childAvatar','sidebarChildAvatar'])render(document.getElementById(id),child);}catch{}}
document.addEventListener('DOMContentLoaded',()=>queueMicrotask(sync));document.addEventListener('rafiq-child-change',sync);window.addEventListener('pageshow',sync);window.addEventListener('storage',e=>{if(e.key==='rafiqChildren'||e.key==='rafiqCurrentChildId')sync();});
sync();
})();
