'use strict';
const canMove='@CANMOVE@'==='true';
let movePermit='';
const words={
 checkingGroups:['Vérification des segments liés sur la caméra','Checking linked segments on the camera'],
 partialMove:['Copies vérifiées. Aucune suppression. Il manque le segment indiqué. Sélectionne toutes les parties pour déplacer cet enregistrement.','Copies verified. Nothing deleted. The indicated segment is missing. Select every part to move this recording.'],
 partialDelete:['Aucune suppression. Sélectionne toutes les parties de cet enregistrement.','Nothing deleted. Select every part of this recording.'],
 unsafeMove:['Copies vérifiées. Aucune suppression. Impossible de confirmer les segments liés sur la caméra.','Copies verified. Nothing deleted. Could not confirm linked segments on the camera.'],
 unsafeDelete:['Aucune suppression. Impossible de confirmer les segments liés sur la caméra.','Nothing deleted. Could not confirm linked segments on the camera.'],
 controlUnavailable:['Copie vérifiée sur l’ordinateur. La caméra ne répond plus aux commandes. Ce clip reste sur la caméra.','Copy verified on your computer. The camera stopped responding to commands. This clip remains on the camera.'],
 deleteUnavailable:['La caméra ne répond plus aux commandes. Aucune demande de suppression envoyée pour ce clip.','Camera controls timed out. No delete request was sent for this clip.'],
 resumeReady:['Pour reprendre, sélectionne ce clip et relance le transfert dans ce dossier.','To resume, select this clip and retry in this folder.'],
 mediaMissing:['Fichier ou LRV introuvable sur la caméra. Actualise la liste avant de réessayer.','File or LRV missing on the camera. Refresh the list before retrying.'],
 retrying:['Lecture interrompue, nouvel essai…','Read interrupted, retrying…'],
 resumeLost:['Transfert en pause. Garde LunaConnect ouvert, reconnecte la caméra et relance le transfert vers le même dossier.','Transfer paused. Keep LunaConnect open, reconnect the camera and retry in the same folder.'],
 interrupted:['Lecture interrompue. Vérifie le Wi-Fi et réessaie.','Read interrupted. Check Wi-Fi and try again.'],
 newFolder:['Nouveau dossier','New folder'],folderName:['Nom du dossier','Folder name'],createFolder:['Créer','Create'],
 invalidFolder:['Choisis un nom valide, sans chemin, sans point au début ou à la fin et sans espace aux extrémités.','Enter a valid name without a path, leading or trailing dots, or spaces at either end.'],
 folderExists:['Ce nom est déjà utilisé. Choisis un autre nom.','This name is already in use. Choose another name.'],
 folderChanged:['Destination modifiée ou occupée. Ferme cette fenêtre et réessaie.','Destination changed or busy. Close this dialog and try again.'],
 folderFailed:['Création impossible. Vérifie le nom, les droits d’écriture et la disponibilité du dossier parent.','Could not create the folder. Check the name, write permissions and parent folder.'],
 networkNeeded:['Connecte le PC au Wi-Fi de ta Luna Ultra, puis réessaie.','Join your Luna Ultra Wi-Fi network and try again.'],
 expired:['Confirmation expirée ou sélection modifiée. Vérifie le lot puis recommence.','Confirmation expired or selection changed. Review the selection and try again.'],
 copyOnly:['Édition copie uniquement. Les originaux restent sur la caméra.','Copy-only edition. Originals stay on the camera.'],
 language:['Langue','Language'],copy:['Copier','Copy'],copied:['Éléments copiés et vérifiés','Items copied and verified'],
 clips:['Clips vidéo','Video clips'],video:['Vidéo seule (MP4)','Video only (MP4)'],lrv:['Vidéo + LRV','Video + LRV'],allClip:['Tous les fichiers du clip','All clip files'],
 lrvHelp:canMove?['Le LRV est un aperçu vidéo léger. Déplacer le MP4 seul supprime aussi son LRV de la caméra. Copier conserve les deux fichiers.','The LRV is a low-resolution preview. Moving just the MP4 also deletes its LRV from the camera. Copying keeps both files on the camera.']:['Le LRV est un aperçu vidéo léger. Les originaux restent sur la caméra.','The LRV is a low-resolution preview. Originals stay on the camera.'],
 discard:['Suppression sans copie sur le PC','Delete without copying to the PC'],
 refreshNeeded:['Actualise la galerie pour vérifier les fichiers associés restants.','Refresh the gallery to check the remaining companion files.'],
 delete:['Supprimer','Delete'],confirmDelete:['Supprimer définitivement','Delete permanently'],
 deleteWarning:['Ces fichiers seront supprimés définitivement de la caméra, sans copie sur le PC.','These files will be permanently deleted from the camera without a copy on the PC.'],
 deleted:['Éléments supprimés de la caméra','Items deleted from the camera'],
 deleteUncertain:['Suppression non confirmée. Reconnecte la caméra et vérifie les fichiers restants.','Deletion unconfirmed. Reconnect the camera and check which files remain.'],
 deleteFailed:['Suppression interrompue. Actualise la galerie avant de réessayer.','Deletion interrupted. Refresh the gallery before trying again.'],
 captured:['Prise de vue','Captured'],play:['Lire la vidéo','Play video'],quality:['Source vidéo','Video source'],
 proxy:['Aperçu LRV','LRV preview'],original:['Original','Original'],
 playFailed:['Lecture impossible. Vérifie la connexion et les codecs vidéo disponibles.','Cannot play this video. Check your connection and available video codecs.'],
 onlyProxy:['Les LRV seuls sont masqués. Choisis « Vidéo + LRV » pour les afficher.','Standalone LRV files are hidden. Choose “Video + LRV” to show them.'],
 pc:['Ce PC','This PC'],destination:['Dossier de destination','Destination folder'],choose:['Parcourir…','Browse…'],explore:['Ouvrir dans l’Explorateur','Open in Explorer'],
 up:['Dossier parent','Parent folder'],home:['Revenir au dossier par défaut','Return to default folder'],refresh:['Actualiser','Refresh'],settings:['Paramètres','Settings'],commands:['Commandes (Ctrl + K)','Commands (Ctrl + K)'],close:['Fermer','Close'],search:['Rechercher sur la caméra','Search camera files'],
 wifi:['Réseaux Wi-Fi de Windows','Windows Wi-Fi networks'],connect:['Se connecter','Connect'],offline:['Hors connexion','Disconnected'],online:['Connectée en Wi-Fi','Connected via Wi-Fi'],scanning:['Lecture des stockages…','Reading storage…'],
 pairTitle:['Connecter ta Luna Ultra','Connect your Luna Ultra'],step1:['Sur la caméra, ouvre Réglages → Paramètres Wi-Fi et active le Wi-Fi.','On the camera, open Settings → Wi-Fi Settings and turn Wi-Fi on.'],step2:['Dans Windows, choisis le réseau de la Luna et saisis le mot de passe affiché sur la caméra.','In Windows, select the Luna network and enter the password shown on the camera.'],step3:['Vérifie le nom du réseau et confirme la connexion. Si besoin, clique sur « Se connecter ».','Check the network name and confirm. If needed, click Connect.'],
 internal:['Mémoire interne','Internal storage'],sd:['Carte SD','SD card'],all:['Tout','All'],selectAll:['Tout sélectionner','Select all'],clear:['Tout désélectionner','Deselect all'],empty:['Aucun média dans cette vue.','No media in this view.'],nothing:['Ce dossier est vide.','This folder is empty.'],localError:['Dossier inaccessible. Choisis une autre destination.','Folder unavailable. Choose another destination.'],
 move:['Déplacer vers le PC','Move to PC'],confirm:['Confirmer le déplacement','Confirm move'],stop:['Arrêter','Stop'],cancel:['Annuler','Cancel'],selection:['Sélection','Selected'],safety:['Vérification SHA-256 sur le PC','SHA-256 verification on PC'],double:['SHA-256 et relecture intégrale de la caméra','SHA-256 and full camera reread'],question:['Le lot entier sera vérifié avant suppression définitive sur la caméra. Sélectionne toutes les parties des vidéos découpées.','The entire batch will be verified before permanent deletion from the camera. Select all parts of split videos.'],files:['Fichiers','Files'],target:['Vers','To'],
 default:['Dossier par défaut du PC','Default PC folder'],defaultPick:['Choisir le dossier par défaut…','Choose default folder…'],verification:['Vérification du transfert','Transfer verification'],strict:['Relire aussi l’original sur la caméra','Also reread the original on the camera'],strictHelp:canMove?['Cette option ajoute une seconde lecture Wi-Fi aux copies. Elle est systématique pour les déplacements.','This adds a second Wi-Fi read for copies. Moves always include this check.']:['Cette option ajoute une seconde lecture complète en Wi-Fi.','This adds a second full read over Wi-Fi.'],
 appearance:['Apparence','Appearance'],light:['Clair','Light'],dark:['Sombre','Dark'],system:['Système','System'],still:['Désactiver les animations','Disable animations'],accent:['Couleur d’accent','Accent color'],
 connectError:['Caméra inaccessible. Vérifie le réseau Wi-Fi de la Luna et ferme la connexion avec le téléphone.','Camera unreachable. Check the Luna Wi-Fi connection and disconnect the phone.'],indexError:['La caméra ne fournit pas de liste exploitable. Actualise la connexion.','Could not read the camera index. Refresh the connection.'],
 lost:['Connexion perdue. Reconnecte la caméra pour actualiser les fichiers.','Connection lost. Reconnect to refresh camera files.'],saveError:['Impossible d’enregistrer les paramètres.','Could not save settings.'],writeError:['Destination inaccessible. Vérifie le dossier du PC.','Destination unavailable. Check the PC folder.'],
 receiving:['Transfert','Transferring'],reread:['Relecture Wi-Fi','Wi-Fi reread'],verifying:['Vérification sur le PC','Verifying on PC'],removing:['Suppression et contrôle','Deleting and checking'],stopped:['Opération arrêtée.','Operation stopped.'],mismatch:['Vérification impossible ou contenu différent. Original conservé.','Verification failed or content changed. Original preserved.'],
 failed:['Opération interrompue. Vérifie la connexion et l’espace disponible avant de réessayer.','Operation interrupted. Check the connection and available space before retrying.'],uncertain:['Copie vérifiée sur le PC. Suppression non confirmée. Actualise la caméra avant de réessayer.','Verified copy on PC. Deletion unconfirmed. Refresh the camera before retrying.'],
 completed:['Éléments déplacés et vérifiés','Items moved and verified'],noThumb:['Aperçu indisponible','Preview unavailable'],zoom:['Agrandir l’aperçu','Enlarge preview'],at:['Aperçu à 10 %','Preview at 10%'],first:['Choisis au moins un média','Select at least one item'],folder:['Dossier','Folder'],pending:['Arrêt après l’opération en cours…','Stopping after the current operation…'],photo:['Photo','Photo']
};
const paths={
 folderPlus:'M2 6q0-2 2-2h5l3 3h8q2 0 2 2v9q0 2-2 2H4q-2 0-2-2z M12 10v7m-3.5-3.5h7',
 play:'M7 4l13 8-13 8z',trash:'M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7m4-7v7',
 pc:'M4 4h16q2 0 2 2v10q0 2-2 2H4q-2 0-2-2V6q0-2 2-2M12 18v3m-5 0h10',
 camera:'M8 6l2-3h4l2 3h4q2 0 2 2v10q0 2-2 2H4q-2 0-2-2V8q0-2 2-2z M16 13a4 4 0 1 1-8 0 4 4 0 1 1 8 0',
 folder:'M2 7V5q0-1 2-1h5l3 3h8q2 0 2 2v9q0 2-2 2H4q-2 0-2-2z M2 9h20',up:'M12 20V4m-7 7 7-7 7 7',left:'M21 12H3m7-7-7 7 7 7',close:'M5 5l14 14m0-14L5 19',
 home:'M3 11l9-8 9 8v9H15v-7H9v7H3z',refresh:'M20 9a8.6 8.6 0 1 0 0 6m0-11v5h-5',search:'M17 10a7 7 0 1 1-14 0 7 7 0 1 1 14 0m-2 5 6 6',wifi:'M2 8q10-9 20 0M5 12q7-6 14 0m-11 4q4-4 8 0m-4 4v-.5',
 settings:'M4 6h9m4 0h3m-16 6h3m4 0h9M4 18h9m4 0h3M17 6a2 2 0 1 1-4 0 2 2 0 1 1 4 0M11 12a2 2 0 1 1-4 0 2 2 0 1 1 4 0M17 18a2 2 0 1 1-4 0 2 2 0 1 1 4 0',
 command:'M9 9H6a3 3 0 1 1 3-3v12a3 3 0 1 1-3-3h12a3 3 0 1 1-3 3V6a3 3 0 1 1 3 3Z',
 video:'M3 4h18v16H3zM10 8l6 4-6 4z',file:'M5 3h9l5 5v13H5zM14 3v6h5',zoom:'M3 9V3h6m6 0h6v6M3 15v6h6m6 0h6v-6'
};
const $=id=>document.getElementById(id), all=q=>[...document.querySelectorAll(q)];
const icon=k=>'<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="'+paths[k]+'"/></svg>';
const send=(action,data={})=>chrome.webview.postMessage({action,...data,pageKey:'@PAGEKEY@'});
const el=(tag,cls='',text='')=>{let e=document.createElement(tag);e.className=cls;e.textContent=text;return e};
const show=(id,on)=>$(id).hidden=!on, set=(id,text)=>$(id).textContent=text;
let prefs={language:'fr',theme:'light',accent:'#007aff'},folder='',rows=[],items=[],filter='all',online=false,busy=false,moving=false,asking=false,available=false,done=0,total=0;
let copying=false,deleting=false;
let selected=new Set(),pending=new Set(),pics=new Map(),history=[],localError=false;
const t=k=>words[k][prefs.language==='en'?1:0];
const time=s=>[...(s>=3600?[Math.floor(s/3600)]:[]),Math.floor(s/60)%60,Math.floor(s)%60].map(n=>String(n).padStart(2,'0')).join(':');
function size(n){let u=prefs.language==='fr'?['o','Ko','Mo','Go','To']:['B','KB','MB','GB','TB'],j=0;while(n>=1000&&j<4){n/=1000;j++}return n.toLocaleString(prefs.language,{maximumFractionDigits:1})+' '+u[j]}
function announce(text,warning=false){set('notice',text);$('notice').classList.toggle('warn',warning);show('notice',!!text)}
function theme(){
 const root=document.documentElement,dark=prefs.theme==='dark'||prefs.theme==='system'&&matchMedia('(prefers-color-scheme:dark)').matches;
 root.classList.toggle('dark',dark);root.classList.toggle('still',prefs.still);
 let a=prefs.accent;if(!/^#[0-9a-f]{6}$/i.test(a))a='#007aff';
 let rgb=a.slice(1).match(/../g).map(x=>parseInt(x,16)),mix=(rgb,c,f)=>rgb.map(x=>Math.round(x*(1-f)+c*f));
 const lum=c=>c.map(x=>x/255).map(x=>x<=.04045?x/12.92:((x+.055)/1.055)**2.4).reduce((sum,x,i)=>sum+x*[.2126,.7152,.0722][i],0);
 let actual=dark?mix(rgb,255,.4):rgb,ink=actual;
 while(dark?lum(ink)<.36:lum(ink)>.147)ink=mix(ink,dark?255:0,.08);
 const css=c=>'rgb('+c.join(',')+')';
 root.style.setProperty('--accent',css(actual));root.style.setProperty('--action',css(ink));root.style.setProperty('--on',lum(actual)>.179?'black':'white');
 root.style.setProperty('--soft','color-mix(in srgb,'+a+(dark?' 28%':' 12%')+',var(--card))');
 all('.swatch').forEach(e=>e.classList.toggle('active',e.title===a));
}
function translate(){
 document.documentElement.lang=prefs.language;
 $('clipDefault').setAttribute('aria-label',t('clips'));
 for(const selector of all('.clipMode')){
  selector.replaceChildren(...['video','lrv','all'].map(mode=>new Option(t(mode==='all'?'allClip':mode),mode)));
  selector.value=prefs.clipMode;
 }
 all('[data-t]').forEach(e=>e.textContent=t(e.dataset.t));
 all('[data-hint]').forEach(e=>{e.title=t(e.dataset.hint);e.setAttribute('aria-label',e.title)});
 $('query').placeholder=t('search');$('query').setAttribute('aria-label',t('search'));$('theme').setAttribute('aria-label',t('appearance'));$('accent').setAttribute('aria-label',t('accent'));
 statusView();renderLocal();render();theme();
}
function statusView(){
 show('guide',!online);show('filters',online);show('gallery',online);show('transfer',online||moving);
 set('status',t(online?'online':busy?'scanning':'offline')+(online?' · '+eligible().length:'')+(canMove?'':' · '+(prefs.language==='en'?'Copy only':'Copie seule')));$('status').classList.toggle('online',online);
 $('connect').lastElementChild.textContent=t(online?'refresh':'connect');
 for(let id of ['connect','wifi','pair','pick','up','home','local','settings','commands','query','selectAll','clipMode','clipDefault'])$(id).disabled=busy||asking;
 $('up').disabled||=!$('up').dataset.parent;
 $('newFolder').disabled=busy||asking||!available;
 all('#storage button,.check,.file[data-dir],.play').forEach(e=>e.disabled=busy||asking);
}
const observer=new IntersectionObserver(entries=>{
 for(const en of entries)if(en.target.isConnected){
   const id=en.target.dataset.preview;en.target.toggleAttribute('data-inview',en.isIntersecting);
   if(!en.isIntersecting){en.target.querySelectorAll('img,.time').forEach(e=>e.remove());continue}
   if(busy)continue;
   if(pics.has(id)) paint(en.target,pics.get(id));
   else if(!pending.has(id)){pending.add(id);send('thumb',{id})}
 }
},{rootMargin:'70px'});
let cacheBytes=0;
function forget(id){
 cacheBytes-=pics.get(id)?.image?.length||0;
 pics.delete(id);
}
function cachePicture(id,p){
 forget(id);pics.set(id,p);cacheBytes+=p?.image?.length||0;
 while(cacheBytes>24*1024*1024||pics.size>160)forget(pics.keys().next().value);
}
function paint(box,p){
 if(!box)return;
 if(!p){box.title=t('noThumb');if(box.classList.contains('picture'))box.replaceChildren(el('small','',t('noThumb')));return}
 let img=el('img');img.src=p.image;img.alt=p.duration?t('at'):t('photo');box.replaceChildren(img);
 if(p.duration&&box.classList.contains('picture'))box.append(el('span','time',time(p.duration)));
 box.title=p.duration?t('at')+' · '+time(p.position):t('photo');
}
function observe(box,id){box.dataset.preview=id;observer.observe(box)}
function zoom(id,name){
 let p=pics.get(id);if(!p){announce(t('noThumb'));return}
 let dlg=$('zoom');dlg.querySelector('img').src=p.image;dlg.querySelector('h2').textContent=name;
 dlg.querySelector('p').textContent=p.duration?t('at')+' · '+time(p.position)+' / '+time(p.duration):t('photo');dlg.showModal();
}
let playing=null,playRequest=0;
function unloadVideo(){
 const video=$('screen').querySelector('video');
 if(video){video.onerror=null;video.pause();video.removeAttribute('src');video.load();video.remove()}
}
function requestVideo(){
 unloadVideo();set('playStatus','');
 send('play',{id:playing.id,original:$('quality').value==='original',request:++playRequest});
}
function playClip(f){
 if(busy||asking||!online)return;
 playing=f;set('playerTitle',f.name);
 show('quality',f.hasProxy);$('quality').value=f.hasProxy?'proxy':'original';
 $('player').showModal();requestVideo();
}
function loadVideo(v){
 if(!$('player').open||v.request!==playRequest||playing?.id!==v.id)return;
 const video=el('video');
 video.controls=true;video.playsInline=true;video.setAttribute('aria-label',playing.name);
 video.setAttribute('controlslist','nodownload noremoteplayback');
 video.onerror=()=>{
  if(!$('player').open||v.request!==playRequest)return;
  if($('quality').value==='proxy'){$('quality').value='original';requestVideo()}
  else{set('playStatus',t('playFailed'));send('endPlay')}
 };
 $('screen').replaceChildren(video);video.src=v.url;
 video.play().catch(()=>{}); // Native controls remain available if autoplay is blocked.
}
$('quality').onchange=requestVideo;
$('player').onclose=()=>{playing=null;playRequest++;unloadVideo();send('endPlay')};
function captureLabel(value){
 // Keep the camera's wall clock, including when the PC is in another time zone.
 const [date,clock]=value.split('T'),[year,month,day]=date.split('-');
 return (prefs.language==='fr'?[day,month,year].join('/'):date)+' · '+clock;
}
function renderLocal(){
 let list=$('localList');list.querySelectorAll('[data-preview]').forEach(e=>observer.unobserve(e));list.replaceChildren();
 if(!rows.length)list.append(el('div','empty',t(localError?'localError':'nothing')));
 for(let f of rows){
   let media=/^\.(mp4|mov|lrv|jpg|jpeg|webp|png|insp|insv)$/i.test(f.ext);
   let r=el(f.dir||media?'button':'div','file'), tile=el('i','tile'), info=el('div','expand');
   tile.innerHTML=icon(f.dir?'folder':media?'video':'file');info.append(el('div','',f.name),el('small','',f.dir?t('folder'):size(f.bytes)));
   r.append(tile,info);r.title=f.name;
   if(f.dir){r.dataset.dir='1';r.onclick=()=>{if(!busy&&!asking)send('enter',{id:f.id})}}
   else if(media){observe(tile,f.id);r.onclick=()=>zoom(f.id,f.name)}
   list.append(r);
 }
}
const planned=f=>f.plans[prefs.clipMode];
function eligible(){return items.filter(f=>planned(f).length>0)}
function inView(f){return filter==='all'||(filter==='sd')===f.sd}
function visible(){let q=$('query').value.trim().toLowerCase();return eligible().filter(f=>inView(f)&&planned(f).some(n=>n.toLowerCase().includes(q)))}
function extensions(names){
 const counts=new Map();
 for(const name of names){const ext=name.split('.').pop().toUpperCase();counts.set(ext,(counts.get(ext)||0)+1)}
 return [...counts].map(([ext,n])=>n+' '+ext).join(' · ');
}
function render(){
 observer.disconnect();let g=$('gallery');g.replaceChildren();
 let list=visible();if(!list.length)g.append(el('div','empty',t(!$('query').value&&items.some(f=>inView(f)&&!planned(f).length)?'onlyProxy':'empty')));
 for(let f of list){
  let card=el('article','clip'),label=el('label'), pic=el('div','picture'),box=el('input','check'),cap=el('div','caption'),meta=el('div','meta');
  pic.innerHTML=icon(f.video?'video':'camera');observe(pic,f.id);box.type='checkbox';box.value=f.id;box.checked=selected.has(f.id);
  box.setAttribute('aria-label',f.name);box.disabled=busy||asking;box.onchange=()=>{box.checked?selected.add(f.id):selected.delete(f.id);summary()};
  meta.append(el('span','',t(f.sd?'sd':'internal')),el('span','',(f.video?'10 % · ':'')+planned(f).map(n=>n.split('.').pop().toUpperCase()).join(' + ')));
  if(f.captured){
   const stamp=el('time','captured',captureLabel(f.captured));stamp.dateTime=f.captured;
   stamp.title=t('captured');cap.append(stamp);
  }
  cap.append(el('div','clipName',f.name),meta);cap.title=planned(f).join('\n');label.append(pic,box,cap);
  let z=el('button','magnify');z.dataset.icon='zoom';z.innerHTML=icon('zoom');z.title=t('zoom');z.setAttribute('aria-label',z.title);z.onclick=()=>zoom(f.id,f.name);
  card.append(label,z);
  if(f.video){
   const play=el('button','magnify play');play.dataset.icon='play';play.innerHTML=icon('play');
   play.title=t('play');play.setAttribute('aria-label',play.title+' · '+f.name);
   play.disabled=busy||asking;play.onclick=()=>playClip(f);card.append(play);
  }
  g.append(card);
 }
 all('[data-preview]').forEach(b=>{observer.observe(b)});
 all('[data-filter]').forEach(b=>b.classList.toggle('active',b.dataset.filter===filter));summary();
}
function summary(){
 all('.check').forEach(b=>{b.checked=selected.has(b.value);b.closest('.clip').classList.toggle('chosen',b.checked)});
 let list=visible(),chosen=items.filter(f=>selected.has(f.id));set('selectAll',t(list.length&&list.every(f=>selected.has(f.id))?'clear':'selectAll'));
 let names=chosen.flatMap(asking&&deleting?f=>f.deletion:planned);
 show('delete',canMove&&!moving&&!asking);$('delete').disabled=busy||!chosen.length;
 show('deleteList',asking);
 set('confirm',t(deleting?'confirmDelete':'confirm'));
 $('copy').disabled=$('move').disabled=busy||!available||!names.length;
 $('confirm').disabled=!movePermit;
 show('copy',!moving&&!asking);show('clipOptions',!moving&&!asking);
 set('fileTypes',extensions(names));
 show('move',canMove&&!moving&&!asking);show('confirm',asking);show('cancel',asking);show('stop',moving);show('bar',moving);
 if(moving){set('summary',t(deleting?'delete':copying?'copy':'move')+' · '+done+' / '+total);return}
 set('summary',t('selection')+' · '+chosen.length+'    —    '+t('files')+' · '+names.length);
 if(asking&&deleting){
  set('safety',extensions(names));set('info',t('deleteWarning'));return;
 }
 set('safety',asking?t('target')+' '+folder:t(prefs.strict?'double':'safety'));
 const proxies=prefs.clipMode==='video'?chosen.map(f=>f.discardLrv).filter(Boolean):[];
 const warning=proxies.length?'\n'+t('discard')+' · '+extensions(proxies):'';
 set('info',asking?t('double')+'\n'+t('question')+'\n'+extensions(names)+warning:'');
}
function ask(flag,remove=false){
 if(!canMove)return;
 asking=flag;deleting=flag&&remove;movePermit='';
 $('deleteList').replaceChildren();
 if(asking){
  for(const id of selected){
   const f=items.find(item=>item.id===id);
   const names=deleting?f.deletion:[...planned(f),...(prefs.clipMode==='video'&&f.discardLrv?[f.discardLrv]:[])];
   const row=el('div');row.append(el('small','',t(f.sd?'sd':'internal')),document.createTextNode(names.join(' + ')));
   $('deleteList').append(row);
  }
  $('deleteList').scrollTop=0;
 }
 statusView();summary();
 if(flag){$('cancel').focus();send(deleting?'prepareDelete':'prepareMove',{ids:[...selected],folder,clipMode:prefs.clipMode})}
 else send('cancelMove');
}
function clearPending(){pending.clear();for(const [id,p] of pics)if(!p)forget(id)}
chrome.webview.addEventListener('message',({data:{type,value:v}})=>{
 switch(type){
  case 'preparedDelete':
  case 'prepared':if(canMove&&asking&&deleting===(type==='preparedDelete')){movePermit=v;summary()}break;
  case 'playback':loadVideo(v);break;
  case 'prefs':prefs=v;for(let key of ['theme','accent','language'])$(key).value=v[key];for(let key of ['strict','still'])$(key).checked=v[key];translate();if(!v.languageChosen)$('languages').showModal();break;
  case 'folder':folder=v.folder;set('folder',folder);set('standard',v.standard);$('up').dataset.parent=v.parent||'';available=false;localError=false;for(let r of rows)forget(r.id);rows=[];renderLocal();statusView();summary();break;
  case 'local':rows=v;available=true;localError=false;renderLocal();statusView();summary();break;
  case 'folderCreated':lockFolderForm(false);$('folderDialog').close();break;
  case 'folderError':lockFolderForm(false);set('folderProblem',t(v));$('folderName').focus();$('folderName').select();break;
  case 'localError':localError=true;available=false;renderLocal();summary();break;
  case 'scanning':busy=true;announce('');statusView();break;
  case 'resumeReady':announce(v+' · '+t('resumeReady'));break;
  case 'offline':$('player').close();movePermit='';online=false;asking=false;selected.clear();items=[];pics.clear();cacheBytes=0;clearPending();statusView();render();break;
  case 'shots':items=v;online=true;filter='all';$('query').value='';selected.clear();statusView();break;
  case 'idle':busy=false;statusView();render();break;
  case 'error':$('player').close();busy=moving=asking=deleting=false;movePermit='';announce(t(v),true);statusView();summary();break;
  case 'thumb':{
   pending.delete(v.id);const box=document.querySelector('[data-preview="'+v.id+'"]');
   if(box){cachePicture(v.id,v.picture||null);if(box.hasAttribute('data-inview'))paint(box,v.picture)}
   break;
  }
  case 'moving':busy=moving=true;asking=false;done=0;total=v.count;copying=v.copy;deleting=v.deleting;announce('');clearPending();$('stop').disabled=false;$('bar').value=0;set('safety',t(deleting?'removing':'receiving'));statusView();summary();break;
  case 'progress':if(moving){set('info',v.name);set('safety',t(v.phase)+(v.rate?' · '+size(v.rate)+'/s · '+size(v.done)+' / '+size(v.total):''));if(v.phase==='receiving'||v.phase==='reread')$('bar').value=v.done/v.total;else $('bar').removeAttribute('value')}break;
  case 'transferred':
   done=v.done;selected.delete(v.id);history.push(...v.names);
   if(!v.copy){
    items=items.filter(f=>f.id!==v.id);forget(v.id);
    if(v.remaining)items.push(v.remaining);
    document.querySelector('.check[value="'+v.id+'"]')?.closest('.clip').remove();
   }
   summary();break;
  case 'finished':busy=moving=asking=deleting=false;announce(t(v.deleting?'deleted':v.copy?'copied':'completed')+' · '+v.done+(v.error?' — '+(v.current?v.current+' · ':'')+t(v.error):''),!!v.error);statusView();render();break;
 }
});
for(let e of all('[data-icon]'))e.innerHTML=icon(e.dataset.icon);
function lockFolderForm(locked){
 for(const id of ['createFolder','cancelFolder','folderName'])$(id).disabled=locked;
}
$('newFolder').onclick=()=>{
 set('folderParent',folder);set('folderProblem','');$('folderName').value='';
 $('folderDialog').showModal();$('folderName').focus();
};
$('folderName').oninput=()=>set('folderProblem','');
$('folderDialog').oncancel=e=>{if($('createFolder').disabled)e.preventDefault()};
$('folderForm').onsubmit=e=>{
 e.preventDefault();
 if($('createFolder').disabled)return;
 const name=$('folderName').value;
 if(!name.trim()){set('folderProblem',t('invalidFolder'));$('folderName').focus();return}
 lockFolderForm(true);
 send('createFolder',{folder:$('folderParent').textContent,name});
};
for(let id of ['pick','up','home','local','explore','wifi','connect','default'])$(id).onclick=()=>send(id);
$('pair').onclick=()=>send('wifi');$('settings').onclick=()=>$('options').showModal();
$('selectAll').onclick=()=>{let list=visible(),on=list.every(f=>selected.has(f.id));for(let f of list)on?selected.delete(f.id):selected.add(f.id);summary()};
for(let b of all('[data-filter]'))b.onclick=()=>{filter=b.dataset.filter;selected.clear();render()};
$('query').oninput=()=>{selected.clear();render()};
$('move').onclick=()=>ask(true);$('cancel').onclick=()=>ask(false);
$('delete').onclick=()=>ask(true,true);
function startTransfer(action){
 if(busy||!selected.size||(action!=='delete'&&!available)||asking!==(action!=='copy'))return;
 busy=true;asking=false;statusView();summary();
 send(action,{ids:[...selected],folder,clipMode:prefs.clipMode,permit:movePermit});movePermit='';
}
$('confirm').onclick=()=>{if(canMove&&movePermit)startTransfer(deleting?'delete':'move')};
$('copy').onclick=()=>startTransfer('copy');
$('stop').onclick=()=>{$('stop').disabled=true;set('safety',t('pending'));send('stop')};
for(let b of all('[data-close]'))b.onclick=()=>b.closest('dialog').close();
$('commands').onclick=()=>{
 let panel=$('palette').querySelector('.panel');panel.replaceChildren();
 for(let [key,id] of [['wifi','wifi'],[online?'refresh':'connect','connect'],['choose','pick'],['newFolder','newFolder'],['home','home'],['selectAll','selectAll'],['copy','copy'],['move','move'],['delete','delete'],['settings','settings']]){
  if(!canMove&&['move','delete'].includes(id))continue;
  if(!online&&['selectAll','copy','move','delete'].includes(id))continue;
  let b=el('button','',t(key));b.disabled=$(id).disabled;b.onclick=()=>{$('palette').close();$(id).click()};panel.append(b)
 }
 $('palette').showModal()
};
document.addEventListener('keydown',e=>{
 if(document.querySelector('dialog[open]'))return;
 if(e.key==='Escape'&&asking)ask(false);
 if(busy||asking)return;
 if(e.ctrlKey&&e.shiftKey&&e.key.toLowerCase()==='n'){e.preventDefault();$('newFolder').click()}
 if(e.ctrlKey&&e.key==='k')$('commands').click();
 if(e.ctrlKey&&e.key==='f')$('query').focus();
 if(e.key==='F5')$('connect').click();
 if(e.ctrlKey&&e.key==='a'&&online&&e.target!==$('query')){e.preventDefault();$('selectAll').click()}
});
$('languages').oncancel=e=>e.preventDefault();
for(const lang of ['fr','en']){
 $(lang==='fr'?'firstFr':'firstEn').onclick=()=>{
  $('language').value=lang;prefs.languageChosen=true;
  $('languages').close();save();
 };
}
for(const selector of all('.clipMode'))selector.onchange=()=>{
 prefs.clipMode=selector.value;
 for(const f of items)if(!planned(f).length)selected.delete(f.id);
 save();
};
function save(){
 if(prefs.language!==$('language').value)announce('');
 for(let key of ['language','theme','accent'])prefs[key]=$(key).value;
 for(let key of ['still','strict'])prefs[key]=$(key).checked;
 send('settings',prefs);translate();
}
for(let id of ['theme','language','still','strict','accent'])$(id).onchange=()=>{
 if(!/^#[0-9a-f]{6}$/i.test($('accent').value))$('accent').value=prefs.accent;save()
};
for(let color of ['#007aff','#30b0c7','#ff9500','#af52de','#ff3b30','#636366']){
 let b=el('button','swatch');b.style.background=color;b.title=color;b.setAttribute('aria-label',color);
 b.onclick=()=>{$('accent').value=color;save()};$('colors').insertBefore(b,$('accent'))
}
matchMedia('(prefers-color-scheme:dark)').onchange=theme;
send('ready');
