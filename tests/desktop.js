// Embedded only into the isolated loopback build.
(async()=>{
 const wait = async (label,fn)=>{
   for(let i=0;i<240;i++){if(fn())return;await new Promise(r=>setTimeout(r,100))}
   throw Error(label+' '+$('notice').textContent+' '+items.length+' shots '+pics.size+' previews');
 };
 try{
   await wait('first launch',()=>available&&$('languages').open);
   $('firstEn').click();
   await wait('English',()=>document.documentElement.lang==='en'&&$('copy').textContent==='Copy');
   $('default').click();
   await wait('default folder',()=>available&&folder.endsWith('/Défaut'));
   $('up').click();
   await wait('parent',()=>available&&!folder.endsWith('/Défaut'));
   $('home').click();
   await wait('saved folder',()=>available&&folder.endsWith('/Défaut'));
   const base=folder;
   $('newFolder').click();
   $('folderName').value='../escape';$('createFolder').click();
   await wait('invalid folder',()=>$('folderProblem').textContent===t('invalidFolder')&&folder===base);
   $('folderName').value='Session 01';$('createFolder').click();
   await wait('new destination',()=>!$('folderDialog').open&&available&&folder===base+'/Session 01');
   $('home').click();
   await wait('unchanged default',()=>available&&folder===base&&rows.some(r=>r.dir&&r.name==='Session 01'));
   $('newFolder').click();$('folderName').value='Session 01';$('createFolder').click();
   await wait('duplicate folder',()=>$('folderProblem').textContent===t('folderExists')&&folder===base);
   $('cancelFolder').click();document.querySelector('.file[data-dir]').click();
   await wait('enter destination',()=>available&&folder===base+'/Session 01'&&!rows.length);
   $('connect').click();
   await wait('both stores',()=>!busy&&items.length===4&&items.filter(f=>f.sd).length===2);
   await wait('10% preview',()=>items.some(f=>{let p=pics.get(f.id);return f.video&&p?.duration>0&&Math.abs(p.position/p.duration-.1)<.001&&p.image.startsWith('data:image/jpeg;base64,')}));
   if(items[0].name==='VID_20261219_124010_001.mp4'){
     await wait('colour bars',()=>pics.get(items[0].id)?.duration===10);
     const img=new Image();
     img.src=pics.get(items[0].id).image;
     await img.decode();
     const ctx=document.createElement('canvas').getContext('2d');
     ctx.drawImage(img,0,0);
     const [red,green,blue]=ctx.getImageData(20,20,1,1).data;
     // The macOS colour profile maps the blue frame to e.g. (26,34,255).
     if(blue<220||red>64||green>64)throw Error('wrong frame '+[red,green,blue]);
     if(all('.captured')[0]?.textContent!=='2026-12-19 · 12:40:10')throw Error('camera date');
     all('.play')[0].click();
     const movie=()=>$('screen').querySelector('video');
     await wait('LRV playback',()=>movie()?.videoWidth===320&&movie().currentTime>0);
     movie().pause();movie().currentTime=6;
     await wait('seek',()=>!movie().seeking&&Math.abs(movie().currentTime-6)<.2);
     $('quality').value='original';$('quality').onchange();
     await wait('original playback',()=>movie()?.videoWidth===640&&movie().currentTime>0);
     $('player').close();
     await wait('stop playback',()=>!movie()&&!playing);
   }
   document.querySelector('[data-filter=sd]').click();
   const select=()=>document.querySelector('.check').click();
   select();$('copy').click();
   await wait('copy MP4',()=>!busy&&rows.length===1&&history.length===1&&items.length===4);
   $('clipMode').value='lrv';$('clipMode').onchange();select();$('copy').click();
   await wait('copy LRV',()=>!busy&&rows.length===2&&history.length===3&&history[0]===history[1]&&history[2].endsWith('.lrv'));
   $('language').value='fr';$('theme').value='dark';$('clipMode').value='video';$('clipMode').onchange();
   await wait('French',()=>document.documentElement.lang==='fr'&&$('copy').textContent==='Copier');
   if(canMove){
     document.querySelector('[data-filter=all]').click();
     select();$('move').click();
     await wait('LRV warning',()=>!!movePermit&&$('info').textContent.includes('LRV'));
     $('cancel').click();
     if(movePermit||items.length!==4)throw Error('cancel');
     $('move').click();
     await wait('confirmation',()=>!!movePermit);
     $('confirm').click();
     await wait('move',()=>!busy&&items.length===3&&rows.length===3&&history.length===4);
     const beforeMoveRefresh=items;
     $('connect').click();
     await wait('fresh catalogue',()=>!busy&&items!==beforeMoveRefresh&&items.length===3&&items.filter(f=>f.sd).length===2);
     document.querySelector('[data-filter=sd]').click();
     select();$('delete').click();
     await wait('delete pair',()=>!!movePermit&&$('safety').textContent==='1 MP4 · 1 LRV');
     $('confirm').click();
     await wait('deletion',()=>!busy&&items.length===2&&rows.length===3&&history.length===4);
     const beforeDeleteRefresh=items;
     $('connect').click();
     await wait('no remaining proxy',()=>!busy&&items!==beforeDeleteRefresh&&items.length===2&&!items.some(f=>f.name.endsWith('.lrv')));
   }else{
     if(!$('move').hidden||!$('delete').hidden)throw Error('removal enabled');
     select();
     send('move',{ids:[...selected],folder,clipMode:'video'});
     await wait('copy-only protection',()=>$('notice').textContent.includes('copie uniquement')&&items.length===4);
   }
   $('home').click();
   await wait('default preserved',()=>available&&folder===base&&rows.length===1&&rows[0].dir);
   send('testResult',{result:'PASS',canMove,files:history.length,folder});
 }catch(e){send('testResult',{result:'FAIL',reason:String(e),stack:e.stack})}
})();
