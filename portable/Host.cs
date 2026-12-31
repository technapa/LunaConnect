using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace LunaConnect;

// Keep the same single-threaded state transitions as the Windows message pump.
// All disk, socket and child-process waits yield back to this loop.
internal sealed class EventLoop : SynchronizationContext
{
    readonly BlockingCollection<(SendOrPostCallback Run, object? State)> queue = new();
    public override void Post(SendOrPostCallback d, object? state) => queue.Add((d,state));
    public void Run()
    {
        SetSynchronizationContext(this);
        var window = new MainWindow();
        window.Start(this);
        while (!window.Closed) {
            var next = queue.Take();
            next.Run(next.State);
        }
    }

    static void Main(string[] args)
    {
        if (args is ["--build-info"]) {
#if UI_HARNESS
            const string edition = "Test";
#elif PRIVATE_MOVES
            const string edition = "Full";
#else
            const string edition = "Copy";
#endif
            Console.WriteLine($"LunaConnect {edition} {typeof(EventLoop).Assembly.GetName().Version!.ToString(3)}");
            return;
        }
        Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
        new EventLoop().Run();
    }
}

internal sealed partial class MainWindow
{
    internal bool Closed { get; private set; }
    TaskCompletionSource<string?>? dialog;
    readonly MovePermit permit = new();
    Link? approved;

    internal MainWindow()
    {
#if UI_HARNESS
        test = true;
        data = Directory.CreateTempSubdirectory("LunaTest-").FullName;
#else
        data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"LunaConnect");
#endif
        LoadSettings();
    }

    internal void Start(EventLoop loop)
    {
        string platform = OperatingSystem.IsMacOS() ? "macOS" : "Linux";
        string js = TextOf("bridge.js") + "\n" + TextOf("ui.js")
            .Replace("Dans Windows","Dans les réglages Wi-Fi").Replace("In Windows","In Wi-Fi settings")
            .Replace("de Windows","sous "+platform).Replace("Windows",platform)
            .Replace("l’Explorateur",OperatingSystem.IsMacOS() ? "le Finder" : "le gestionnaire de fichiers")
            .Replace("Open in Explorer",OperatingSystem.IsMacOS() ? "Show in Finder" : "Show in file manager")
            .Replace("Ce PC","Dossier local").Replace("This PC","Local folder")
            .Replace("du PC","local").Replace("le PC","l’ordinateur")
            .Replace("Default PC folder","Default local folder").Replace("the PC","the computer")
            .Replace("to PC","to computer").Replace("on PC","on computer");
        if (OperatingSystem.IsMacOS()) js = js.Replace("e.ctrlKey","(e.ctrlKey||e.metaKey)");
#if UI_HARNESS
        js += "\n" + TextOf("desktop.js");
#endif
        var doc = TextOf("index.html").Replace("@STYLE@", TextOf("style.css")
            .Replace("\"Segoe UI Variable Text\",\"Segoe UI\"","system-ui"))
            .Replace("@LOGO@",Convert.ToBase64String(Resource("LunaConnect.png")))
            .Replace("@JS@",js).Replace("@PAGEKEY@",pageKey)
#if PRIVATE_MOVES
            .Replace("@CANMOVE@","true");
#else
            .Replace("@CANMOVE@","false");
#endif
        Send("document",doc);
        _ = Task.Run(() => {
            while (Console.ReadLine() is string line)
                loop.Post(_ => Receive(line),null);
            loop.Post(_ => RequestClose(),null);
        });
    }

    void Receive(string line)
    {
        if (line == "!close") { RequestClose(); return; }
        if (closeAfter) return;
        if (line.StartsWith('!')) {
            try { dialog?.TrySetResult(JsonSerializer.Deserialize<string?>(line[1..])); }
            catch (JsonException) { dialog?.TrySetResult(null); }
            return;
        }
#if UI_HARNESS
        if (line.Contains("\"action\":\"testResult\"")) {
            using var report = JsonDocument.Parse(line);
            var result = report.RootElement;
            var saved = JsonSerializer.Deserialize<Settings>(File.ReadAllText(Path.Combine(data,"settings.json")),Json);
            bool pass = result.GetProperty("result").GetString()=="PASS" &&
                saved is { Language:"fr", LanguageChosen:true, Theme:"dark" } && saved.Folder==folder;
            Console.Error.WriteLine(pass ? "UI PASS · " + result.GetProperty("files") + " files" :
                "UI FAIL · " + (result.TryGetProperty("reason",out var why) ? why.GetString() : "settings"));
            if (!pass) Environment.ExitCode=1;
            RequestClose();
            return;
        }
#endif
        _ = Dispatch(line, "about:blank", "about:blank");
    }

    void RequestClose()
    {
        closeAfter = true;
        job.Cancel();
        dialog?.TrySetResult(null);
        if (!moving) Close();
    }

    void Close()
    {
        ready=false;
        StopPlayback();
        previews.Cancel();
        camera?.Dispose();
        pending.Dispose();
        Closed=true;
        Send("closed");
    }

    static void Send(string type, object? value = null) =>
        Console.WriteLine(JsonSerializer.Serialize(new {type,value},Json));

    async Task OnReady()
    {
        while (ready && !test) {
            Watch();
            await Task.Delay(1800);
        }
    }

    async Task<string?> Ask(string type, object info)
    {
        if (dialog != null) return null;
        dialog = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try {
            Send(type,info);
            return await dialog.Task;
        }
        finally { dialog=null; }
    }

    async Task Pick(bool standard)
    {
        busy=true;
        try {
#if UI_HARNESS
            var path = Directory.CreateDirectory(Path.Combine(data,"Défaut")).FullName;
#else
            var path = await Ask("pick",new { standard, folder=standard?prefs.Folder:folder, prefs.Language });
#endif
            if (path != null && Path.IsPathFullyQualified(path) && Directory.Exists(path))
                await SetFolder(path,standard);
        }
        finally { busy=false; }
    }

    static void OpenWifi() => Send("wifi");
    void Explore() => Send("explore",folder);
}
