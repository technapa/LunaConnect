using Microsoft.Web.WebView2.Core;

namespace LunaConnect;

internal sealed partial class MainWindow
{
    // Only --check-ui reaches this method. Its camera is hardwired to loopback.
    async Task CheckUi()
    {
        // The layout assertions below use CSS pixels, even on a scaled Windows display.
        web.ZoomFactor = 96d / DeviceDpi;
        async Task<string> Js(string js) => await web.ExecuteScriptAsync(js);
        async Task Until(string expression)
        {
            for(int i=0;i<120;i++) {
                if (await Js(expression)=="true") return;
                await Task.Delay(150);
            }
            throw new Exception(expression + " " + await Js("document.body.innerText"));
        }
        async Task Capture(string name)
        {
            await Task.Delay(320);
            await using var target = File.Create(Path.Combine(data,name+".png"));
            await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,target);
        }
        try {
            await Until("available && Object.values(words).every(v=>v.length===2&&v.every(s=>s.length>0))");
            await Until("$('languages').open && prefs.clipMode==='video'");
            await Js("for(let i=0;i<200;i++)cachePicture('trial-'+i,{image:'x'.repeat(180000)})");
            await Until("cacheBytes<=24*1024*1024 && pics.size<=160 && !pics.has('trial-0')");
            await Js("for(let id of [...pics.keys()])forget(id)");
            await Capture("language");
            await Js("$('firstEn').click()");
            await Until("!$('languages').open && document.documentElement.lang==='en' && $('copy').textContent==='Copy'");
            string initial = folder;
            var custom = Directory.CreateDirectory(Path.Combine(data,"Défaut")).FullName;
            await SetFolder(custom,true);
            await SetFolder(initial,false);
            var saved = System.Text.Json.JsonSerializer.Deserialize<Settings>(
                File.ReadAllText(Path.Combine(data,"settings.json")),Json);
            if (saved?.Folder != custom || folder != initial || !saved.LanguageChosen || saved.Language!="en") throw new Exception("default folder");
            await Js("$('home').click()");
            await Until("available && folder.endsWith('Défaut')");
            await Js("$('newFolder').click();$('folderName').value='../outside';$('createFolder').click()");
            await Until("$('folderDialog').open && $('folderProblem').textContent===t('invalidFolder')");
            await Js("$('folderName').value='Séance 01';$('folderName').oninput()");
            await Capture("new-folder");
            await Js("$('createFolder').click()");
            await Until("available && !$('folderDialog').open && folder.endsWith('Séance 01')");
            if(folder!=Path.Combine(custom,"Séance 01") || !Directory.Exists(folder) || prefs.Folder!=custom)
                throw new Exception("new folder");
            await Js("$('home').click()");
            await Until("available && rows.length===1 && rows[0].dir && rows[0].name==='Séance 01'");
            await Js("$('newFolder').click();$('folderName').value='Séance 01';$('createFolder').click()");
            await Until("$('folderProblem').textContent===t('folderExists') && folder.endsWith('Défaut')");
            await Js("$('cancelFolder').click();document.querySelector('.file[data-dir]').click()");
            await Until("available && folder.endsWith('Séance 01') && !rows.length");
            await Capture("welcome");
            await Connect();
            await Until("items.length>=2 && document.querySelectorAll('.picture img').length>=2");
            if (File.Exists(Path.Combine(data,"camera-actions"))) {
                await Until("all('.captured').length===4 && all('.captured')[0].textContent==='2026-12-19 · 12:40:10' && all('.play').length===3");
                await Js("all('.play')[0].click()");
                await Until("$('player').open && $('quality').value==='proxy' && $('screen').querySelector('video')?.videoWidth===320 && $('screen').querySelector('video').currentTime>0");
                await Js("let testVideo=$('screen').querySelector('video');testVideo.pause();testVideo.currentTime=6");
                await Until("testVideo.paused && !testVideo.seeking && testVideo.currentTime===6");
                await Capture("play");
                await Js("$('quality').value='original';$('quality').onchange()");
                await Until("$('screen').querySelector('video')?.videoWidth===640 && $('screen').querySelector('video').currentTime>0");
                await Js("$('player').close()");
                await Until("playing===null && !$('screen').childElementCount && !selected.size");
                if (player!=null) throw new Exception("playback relay not released");
                await Js("all('.check')[0].click();all('.check')[1].click()");
#if PRIVATE_MOVES
                await Js("$('move').click()");
                await Until("!!movePermit");
                await Js("send('delete',{ids:[...selected],clipMode:prefs.clipMode,permit:movePermit})");
                await Until("!asking && $('notice').textContent.includes('expired') && items.length===4");
                await Js("$('delete').click()");
                await Until("!!movePermit && document.activeElement===$('cancel') && $('deleteList').textContent.includes('Internal storage') && $('deleteList').textContent.includes('SD card') && $('safety').textContent==='2 MP4 · 2 LRV'");
                await Js("$('cancel').click();$('language').value='fr';save()");
                await Until("!asking && selected.size===2 && items.length===4 && all('.captured')[0].textContent==='19/12/2026 · 12:40:10'");
                await Js("$('delete').click()");
                await Until("!!movePermit && $('deleteList').textContent.includes('LRV_20261219_124010_001.lrv') && $('info').textContent.includes('sans copie')");
                await Capture("delete");
                await Js("$('confirm').click()");
                await Until("!busy && items.length===2 && !selected.size && $('notice').textContent.includes('supprimés')");
                await Connect();
                await Until("!busy && items.length===2 && items.every(f=>!f.hasProxy&&!f.name.endsWith('.lrv')) && !history.length && !rows.length");
                await Js("$('selectAll').click();$('delete').click()");
                await Until("!!movePermit && $('deleteList').textContent.includes('.jpg') && !$('deleteList').textContent.includes('.lrv')");
                await Js("$('confirm').click()");
                await Until("online && !busy && !items.length && !rows.length && !history.length");
#else
                await Js("send('delete',{ids:[...selected],clipMode:prefs.clipMode})");
                await Until("$('delete').hidden && $('notice').textContent.includes('Copy-only') && items.length===4");
#endif
                File.WriteAllText(Path.Combine(data,"ok.txt"),"Camera actions OK");
                return;
            }
            await Js("document.querySelector('[data-filter=sd]').click()");
            await Until("visible().length===2 && visible().every(f=>f.sd)");
            await Js("document.querySelector('.check').click()");
            await Until("$('fileTypes').textContent==='1 MP4' && !$('copy').disabled");
            await Js("$('copy').click()");
            await Until("!moving && history.length===1 && rows.length===1 && items.length===4 && $('notice').textContent.includes('copied')");
            await Capture("copied");
            await Js("$('clipMode').value='lrv';$('clipMode').onchange();document.querySelector('.check').click()");
            await Until("$('fileTypes').textContent==='1 MP4 · 1 LRV'");
            await Js("$('copy').click()");
            await Until("!moving && history.length===3 && rows.length===2 && history[0]===history[1] && items.length===4 && history[2].endsWith('.lrv')");
            await Js("document.querySelector('[data-filter=all]').click();document.querySelectorAll('.check')[1].click()");
            foreach (var language in new[]{"fr","en"})
                foreach (var mode in new[]{"light","dark"})
                {
                    if (language=="en") Size = new Size(968,710);
                    await Js($"$('language').value='{language}';$('theme').value='{mode}';save()");
                    await Until("Math.abs($('searchBox').getBoundingClientRect().left+$('searchBox').offsetWidth/2-innerWidth/2)<1 && document.body.scrollWidth<=innerWidth");
                    await Until("all('.clip').every(c=>c.scrollHeight<=c.clientHeight+1) && document.querySelectorAll('.picture img').length===4");
                    await Capture(language+"-"+mode);
                }
            await Js("$('settings').click()");
            await Capture("settings");
#if !PRIVATE_MOVES
            await Js("$('options').close();send('move',{ids:[...selected],folder,clipMode:prefs.clipMode})");
            await Until("!canMove && $('move').hidden && $('notice').textContent.includes('Copy-only') && items.length===4 && rows.length===2");
            File.WriteAllText(Path.Combine(data,"ok.txt"),"Copy-only mode rejected move, 2 files saved, MP4 reused");
#else
            await Js("$('options').close();send('move',{ids:[...selected],folder,clipMode:prefs.clipMode,permit:'invalid'})");
            await Until("!moving && $('notice').textContent.includes('expired') && history.length===3 && items.length===4");
            await Js("$('clipDefault').value='video';$('clipDefault').onchange();$('options').close();$('move').click()");
            await Until("asking && !!movePermit && $('info').textContent.includes('Delete without copying to the PC · 1 LRV')");
            await Js("$('cancel').click();$('language').value='fr';$('theme').value='light';save();$('move').click()");
            await Until("asking && !!movePermit && !$('confirm').hidden && $('info').textContent.includes('Suppression sans copie sur le PC · 1 LRV') && $('fileTypes').textContent==='1 MP4'");
            await Capture("confirm");
            await Js("$('confirm').click()");
            await Until("!moving && history.length===4 && rows.length===2 && history[3]===history[0] && eligible().length===3 && items.length===3");
            await Connect();
            await Until("!busy && items.length===3 && items.filter(f=>f.sd).length===1 && !items.some(f=>f.name.endsWith('.lrv'))");
            await Capture("done");
            await Js("document.querySelector('[data-filter=sd]').click();$('selectAll').click();$('move').click();$('cancel').click()");
            await Until("!asking && history.length===4 && selected.size===1");
            await Js("$('clipMode').value='lrv';$('clipMode').onchange()");
            await Until("selected.size===1 && visible().length===1 && !visible()[0].name.endsWith('.lrv')");
            await Js("$('strict').checked=true;save();$('move').click()");
            await Until("!!movePermit && !$('confirm').disabled");
            await Js("$('confirm').click()");
            await Until("!moving && history.length===5 && rows.length===3 && items.length===2 && eligible().length===2");
            if (prefs.ClipMode!="lrv" || prefs.Language!="fr" || !prefs.LanguageChosen) throw new Exception("settings");
            await Js("document.querySelector('[data-filter=all]').click()");
            await Until("visible().length===2 && visible().every(f=>!f.sd)");
            await Capture("sd-done");
            await Js("document.querySelector('.check').click();$('move').click()");
            await Until("asking && !!movePermit && $('info').textContent.includes('1 MP4 · 1 LRV') && !$('info').textContent.includes(t('discard'))");
            await Js("$('confirm').click()");
            await Until("!moving && history.length===7 && rows.length===5 && items.length===1 && !items[0].video");
            var persisted = System.Text.Json.JsonSerializer.Deserialize<Settings>(
                File.ReadAllText(Path.Combine(data,"settings.json")),Json);
            if (persisted is not {LanguageChosen:true, Language:"fr", ClipMode:"lrv", Strict:true})
                throw new Exception("persisted settings");
            await Js("prefs.languageChosen=false;prefs.language='en';prefs.clipMode='video'");
            Send("prefs",persisted);
            await Until("prefs.language==='fr' && !$('languages').open && $('clipMode').value==='lrv'");
            File.WriteAllText(Path.Combine(data,"ok.txt"),await Js("JSON.stringify(history)"));
#endif
        } catch (Exception ex) { File.WriteAllText(Path.Combine(data,"error.txt"),ex.ToString()); }
        finally { Close(); }
    }
}
