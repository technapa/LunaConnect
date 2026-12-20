using Microsoft.Web.WebView2.Core;

namespace LunaConnect;

internal sealed partial class MainWindow
{
    // Only --check-ui reaches this method. Its camera is hardwired to loopback.
    async Task CheckUi()
    {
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
            string initial = folder;
            var custom = Directory.CreateDirectory(Path.Combine(data,"Défaut")).FullName;
            await SetFolder(custom,true);
            await SetFolder(initial,false);
            var saved = System.Text.Json.JsonSerializer.Deserialize<Settings>(
                File.ReadAllText(Path.Combine(data,"settings.json")),Json);
            if (saved?.Folder != custom || folder != initial) throw new Exception("default folder");
            await Js("$('home').click()");
            await Until("available && folder.endsWith('Défaut')");
            await Capture("welcome");
            await Connect();
            await Until("items.length>=2 && document.querySelectorAll('.picture img').length>=2");
            await Js("document.querySelector('[data-filter=sd]').click()");
            await Until("visible().length===2 && visible().every(f=>f.sd)");
            await Js("document.querySelector('[data-filter=all]').click();document.querySelector('.check').click()");
            foreach (var language in new[]{"fr","en"})
                foreach (var mode in new[]{"light","dark"})
                {
                    if (language=="en") Size = new Size(968,710);
                    await Js($"$('language').value='{language}';$('theme').value='{mode}';save()");
                    await Until("Math.abs($('searchBox').getBoundingClientRect().left+$('searchBox').offsetWidth/2-innerWidth/2)<1 && document.body.scrollWidth<=innerWidth");
                    await Capture(language+"-"+mode);
                }
            await Js("$('settings').click()");
            await Capture("settings");
            await Js("$('options').close();$('language').value='fr';$('theme').value='light';save();$('move').click()");
            await Until("asking && !$('confirm').hidden");
            await Capture("confirm");
            await Js("$('confirm').click()");
            await Until("!moving && history.length>0 && rows.length>0");
            await Capture("done");
            await Js("document.querySelector('[data-filter=sd]').click();$('selectAll').click();$('move').click();$('cancel').click()");
            await Until("!asking && history.length===1 && selected.size===2");
            await Js("$('strict').checked=true;save();$('move').click();$('confirm').click()");
            await Until("!moving && history.length===4 && rows.length===4 && items.length===1");
            await Capture("sd-done");
            File.WriteAllText(Path.Combine(data,"ok.txt"),await Js("JSON.stringify(history)"));
        } catch (Exception ex) { File.WriteAllText(Path.Combine(data,"error.txt"),ex.ToString()); }
        finally { Close(); }
    }
}
