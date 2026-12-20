using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace LunaConnect;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var window = new MainWindow(args);
        Application.Run(window);
    }
}

internal sealed record Settings
{
    public string Folder { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
    public string Language {get;set;} = "fr";
    public bool LanguageChosen {get;set;}
    public string ClipMode {get;set;} = "video";
    public string Theme {get;set;} = "light";
    public string Accent {get;set;} = "#007aff";
    public bool Still {get;set;}
    public bool Strict {get;set;}
    public bool Maximized {get;set;}
    public Rectangle Bounds {get;set;}
}

internal sealed partial class MainWindow : Form
{
    readonly WebView2 web = new() { Dock = DockStyle.Fill };
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly string data;
    readonly Settings prefs;
#if UI_HARNESS
    readonly bool test;
#else
    readonly bool test = false;
#endif
    string folder;
    Camera? camera;
    bool busy, moving, closeAfter, ready, attempted;
    CancellationTokenSource job = new(), previews = new();
    readonly SemaphoreSlim slots = new(2);
    readonly Dictionary<string, Shot> shots = new();
    readonly Dictionary<string, FileSystemInfo> local = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1800 };

    static byte[] Resource(string suffix)
    {
        var a = Assembly.GetExecutingAssembly();
        using var s = a.GetManifestResourceStream(a.GetManifestResourceNames().Single(n=>n.EndsWith(suffix)))!;
        using var mem = new MemoryStream();
        s.CopyTo(mem);
        return mem.ToArray();
    }
    static string TextOf(string name) => System.Text.Encoding.UTF8.GetString(Resource(name));

    internal MainWindow(string[] args)
    {
#if UI_HARNESS
        if (args is not ["--check-ui", _]) throw new InvalidOperationException();
        test = true;
        data = Path.GetFullPath(args[1]);
#else
        data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LunaConnect");
#endif
        Directory.CreateDirectory(data);
        try { prefs = JsonSerializer.Deserialize<Settings>(File.ReadAllText(Path.Combine(data,"settings.json")),Json) ?? new(); }
        catch { prefs = new(); }
        if (prefs.ClipMode is not ("video" or "lrv" or "all")) prefs.ClipMode = "video";
        if (prefs.Language is not ("fr" or "en")) { prefs.Language = "fr"; prefs.LanguageChosen = false; }
        if (test) prefs.Folder = Directory.CreateDirectory(Path.Combine(data,"Destination")).FullName;
        if (string.IsNullOrWhiteSpace(prefs.Folder) || !Path.IsPathFullyQualified(prefs.Folder))
            prefs.Folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        folder = prefs.Folder;
#if PRIVATE_MOVES
        Text = "LunaConnect";
#else
        Text = "LunaConnect · Copy";
#endif
        Icon = new Icon(new MemoryStream(Resource("LunaConnect.ico")));
        MinimumSize = new Size(850,590);
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1240,805);
        var b = prefs.Bounds;
        if (b.Width >= 850 && b.Height >= 590) {
            Size = b.Size;
            if (Screen.AllScreens.Any(s=>Rectangle.Intersect(s.WorkingArea,new Rectangle(b.X,b.Y,b.Width,50)).Width > 100)) {
                StartPosition=FormStartPosition.Manual; Bounds=b;
            }
        }
        if (!test && prefs.Maximized) WindowState = FormWindowState.Maximized;
        Controls.Add(web);
        Shown += Start;
        timer.Tick += (_,_) => Watch();
        FormClosing += (_, e) => {
            if (moving) { e.Cancel = true; closeAfter = true; job.Cancel(); return; }
            ready=false; timer.Stop(); previews.Cancel(); job.Cancel(); camera?.Dispose();
            prefs.Bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            if (WindowState != FormWindowState.Minimized) prefs.Maximized = WindowState == FormWindowState.Maximized;
            Save();
        };
    }

    void Save()
    {
        try {
            var path = Path.Combine(data,"settings.json");
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(prefs,Json));
            File.Move(path+".tmp",path,true);
        } catch { Send("error","saveError"); }
    }

    async void Start(object? sender, EventArgs e)
    {
        try {
            var env = await CoreWebView2Environment.CreateAsync(null,Path.Combine(data,"WebView"));
            if (IsDisposed) return;
            await web.EnsureCoreWebView2Async(env);
            var core = web.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsStatusBarEnabled = false;
            web.AllowExternalDrop = false;
            core.NavigationStarting += (_,a) => { if (ready || !(a.Uri.StartsWith("data:") || a.Uri=="about:blank")) a.Cancel = true; };
            core.FrameNavigationStarting += (_,a) => a.Cancel = true;
            core.PermissionRequested += (_,a) => a.State = CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (_,a) => a.Cancel = true;
            core.NewWindowRequested += (_,a) => a.Handled = true;
            core.WebMessageReceived += Message;
            web.NavigateToString(TextOf("index.html").Replace("@STYLE@", TextOf("style.css"))
                .Replace("@LOGO@",Convert.ToBase64String(Resource("LunaConnect.png"))).Replace("@JS@",TextOf("ui.js"))
                .Replace("@PAGEKEY@",pageKey)
#if PRIVATE_MOVES
                .Replace("@CANMOVE@","true")
#else
                .Replace("@CANMOVE@","false")
#endif
            );
        }
        catch (Exception ex) {
            if (test) File.WriteAllText(Path.Combine(data,"error.txt"),ex.ToString());
            else MessageBox.Show((prefs.Language == "en" ? "Unable to start. Check Microsoft Edge WebView2." :
                "Démarrage impossible. Vérifie Microsoft Edge WebView2.") + "\n" + ex.Message, Text);
            Close();
        }
    }

    void Send(string type, object? value = null)
    {
        if (ready && !IsDisposed && !web.IsDisposed && web.CoreWebView2 != null)
            web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new {type,value},Json));
    }

    readonly string pageKey = Guid.NewGuid().ToString("N");

    void Disconnect()
    {
        permit.Clear(); approved=null;
        camera?.Dispose(); camera=null; shots.Clear(); ResetPreviews();
        Send("offline");
    }

    void ResetPreviews() { previews.Cancel(); previews = new(); }

    async Task Connect()
    {
        if (busy) return;
        busy = true; job = new(); attempted=true;
        var previous = approved;
        Disconnect(); Send("scanning");
        try {
            var network = test ? null : CurrentNetwork();
            if (!test && network == null) { Send("error","networkNeeded"); return; }
            if (network != null && previous != network && !Approve(network)) return;
            approved = network;
            var current = new Camera(test, local:test ? IPAddress.Loopback : network?.Local,
                valid:network == null ? null : () => network == CurrentNetwork());
            camera=current;
            await current.Connect(job.Token);
            var result = await current.Read(job.Token);
            if (current != camera) return;
            current.RequireNetwork();
            foreach (var shot in result) shots.Add(Guid.NewGuid().ToString("N"),shot);
            Send("shots", shots.Select(p=>Describe(p.Key,p.Value)));
        }
        catch (Exception ex) { Disconnect(); Send("error",job.IsCancellationRequested ? "stopped" :
            ex is InvalidDataException or CameraRefusal ? "indexError" : "connectError"); }
        finally { busy = false; Send("idle"); }
    }

    int localVersion;
    async Task Local()
    {
        var dir = folder;
        int version = ++localVersion;
        local.Clear();
        string? parent=null;
        try { parent=Directory.GetParent(folder)?.FullName; } catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { }
        Send("folder",new {folder, standard=prefs.Folder, parent});
        try {
            var files = await Task.Run(()=> new DirectoryInfo(dir).EnumerateFileSystemInfos()
                .Where(f=>(f.Attributes & (FileAttributes.Hidden | FileAttributes.System))==0 && !f.Name.EndsWith(".part"))
                .OrderBy(f=>f is DirectoryInfo?0:1).ThenByDescending(f=>f.LastWriteTimeUtc)
                .Select(f=>(entry:f, bytes:(f as FileInfo)?.Length)).ToArray());
            if (version != localVersion) return;
            var rows = new List<object>();
            foreach (var (f,bytes) in files) {
                var id = Guid.NewGuid().ToString("N"); local[id]=f;
                rows.Add(new {id,name=f.Name,dir=f is DirectoryInfo,bytes,ext=f.Extension.ToLowerInvariant()});
            }
            Send("local", rows);
        } catch { if (version==localVersion) Send("localError"); }
    }

    async Task Pick(bool standard)
    {
        using var dialog = new FolderBrowserDialog { InitialDirectory=standard?prefs.Folder:folder, UseDescriptionForTitle=true,
            Description= prefs.Language=="fr" ? (standard?"Dossier par défaut":"Destination du transfert") :
                (standard?"Default folder":"Transfer destination") };
        if (dialog.ShowDialog(this)!=DialogResult.OK) return;
        await SetFolder(dialog.SelectedPath,standard);
    }

    async Task SetFolder(string path, bool standard)
    {
        folder = path;
        if (standard) { prefs.Folder=folder; Save(); }
        await Local();
    }

    async Task Thumbnail(string id)
    {
        var token = previews.Token;
        var source = camera;
        shots.TryGetValue(id,out var shot);
        local.TryGetValue(id,out var item);
        if (shot==null && item is not FileInfo) return;
        try {
            await slots.WaitAsync(token);
            try {
                Thumb picture;
                if (shot!=null && source!=null)
                {
                    try { picture = await Preview.Remote(source,shot.Preview,token); }
                    catch when (shot.Preview!=shot.Main && !token.IsCancellationRequested)
                    { picture = await Preview.Remote(source,shot.Main,token); }
                }
                else if (item is FileInfo f && local.ContainsKey(id))
                    picture = await Preview.Local(f.FullName,new Media(f.Name).Video,token);
                else return;
                if (!token.IsCancellationRequested) Send("thumb",new {id,picture});
            }
            finally { slots.Release(); }
        }
        catch { if (!token.IsCancellationRequested) Send("thumb",new {id}); }
    }

    static object Describe(string id, Shot shot) => new {
        id, name=shot.Main.Name, sd=shot.Main.Sd, video=shot.Main.Video,
        discardLrv=shot.ProxyToDiscard("video")?.Name,
        plans=new[]{"video","lrv","all"}.ToDictionary(mode=>mode,mode=>shot.ForTransfer(mode).Select(f=>f.Name).ToArray())
    };

    async Task TransferSelection(string[] ids, string expectedFolder, TransferAction action, string mode)
    {
        if (camera==null || !camera.Alive || expectedFolder!=folder || ids.Length==0 ||
            !Safety.ValidBatch(ids,expectedFolder,folder,mode,prefs.ClipMode,shots)) { Send("error","lost"); return; }
        busy=moving=true; job=new(); ResetPreviews();
        bool copy = action == TransferAction.Copy;
        Send("moving",new { count=ids.Length,copy });
        int done = 0;
        string? error = null;
        string current = "";
        try {
            var source = camera;
            source.RequireNetwork();
            var progress = new Progress<ProgressInfo>(p=> { if (moving) Send("progress",p); });
            var transfer = new Transfer(source, ((IProgress<ProgressInfo>)progress).Report);
            foreach (var id in ids) {
                var shot = shots[id];
                current=shot.Main.Name;
                job.Token.ThrowIfCancellationRequested();
                var targets = await Task.Run(()=>transfer.Run(shot,folder,prefs.Strict || !copy,action,mode,job.Token));
                done++;
                object? remaining = null;
                if (!copy) {
                    shots.Remove(id);
                    var proxy = shot.ProxyToDiscard(mode);
                    var excluded = shot.Files.Except(shot.ForTransfer(mode)).Where(f=>f!=proxy).ToArray();
                    if (excluded.Length > 0) {
                        // Recheck remaining companions before making them selectable again.
                        var present = new List<Media>();
                        try {
                            foreach (var file in excluded)
                                if (await source.Probe(file,job.Token) != null) present.Add(file);
                        }
                        catch (Exception ex) when (ex is IOException or HttpRequestException or
                            OperationCanceledException or InvalidDataException) {
                            // The move is already confirmed. Do not leave its old selection actionable.
                            error = job.IsCancellationRequested ? "stopped" : "refreshNeeded";
                            present.Clear();
                        }
                        if (present.Count > 0) {
                            string next = Guid.NewGuid().ToString("N");
                            shots[next]=new Shot(present.ToArray());
                            remaining=Describe(next,shots[next]);
                        }
                    }
                }
                Send("transferred",new {id,done,copy,remaining,names=targets.Select(Path.GetFileName)});
                if (error!=null) break;
            }
        }
        catch (DeleteUnconfirmed) { error="uncertain"; Disconnect(); }
        catch (Exception) when (camera == null || !camera.Alive) { error="lost"; Disconnect(); }
        catch (Exception ex) { error=job.IsCancellationRequested?"stopped":
            ex is InvalidDataException?"mismatch":ex is UnauthorizedAccessException or DirectoryNotFoundException?"writeError":"failed"; }
        finally {
            busy=moving=false;
            Send("finished",new {done,error,current,copy});
            if (closeAfter) Close(); else await Local();
        }
    }

    async void Message(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try {
            var json=e.WebMessageAsJson;
            if (json.Length > 4_000_000) return;
            using var doc = JsonDocument.Parse(json,new JsonDocumentOptions { MaxDepth=6 });
            var root=doc.RootElement;
            if (root.ValueKind!=JsonValueKind.Object || !root.TryGetProperty("pageKey",out var keyValue) ||
                keyValue.ValueKind!=JsonValueKind.String ||
                !Safety.TrustedPage(e.Source,web.CoreWebView2.Source,pageKey,keyValue.GetString())) return;
            string Read(string key) => root.GetProperty(key).GetString() ?? "";
            var action=Read("action");
            if (action=="ready" && !ready) {
                ready=true; Send("prefs",prefs); await Local();
#if UI_HARNESS
                await CheckUi();
#else
                timer.Start(); Watch();
#endif
                return;
            }
            if (!ready) return;
            if (action=="stop") { job.Cancel(); return; }
            if (busy) return;
            if (action is not ("move" or "thumb")) permit.Clear();
            switch(action)
            {
                case "wifi":
                    if (!test) Process.Start(new ProcessStartInfo("ms-availablenetworks:"){UseShellExecute=true});
                    attempted=false; break;
                case "connect": await Connect(); break;
                case "pick": await Pick(false); break;
                case "default": await Pick(true); break;
                case "home": folder=prefs.Folder; await Local(); break;
                case "up": folder=Directory.GetParent(folder)?.FullName ?? folder; await Local(); break;
                case "local": await Local(); break;
                case "enter":
                    if(local.TryGetValue(Read("id"),out var f) && f is DirectoryInfo)
                    { folder=f.FullName; await Local(); }
                    break;
                case "explore":
                    if (!test && Directory.Exists(folder)) Process.Start(new ProcessStartInfo("explorer.exe"){
                        ArgumentList={folder},UseShellExecute=false});
                    break;
                case "thumb": await Thumbnail(Read("id")); break;
                case "copy":
                    await TransferSelection(root.GetProperty("ids").Deserialize<string[]>()!, Read("folder"),
                        TransferAction.Copy,Read("clipMode"));
                    break;
#if PRIVATE_MOVES
                case "prepareMove":
                case "move":
                    var ids=root.GetProperty("ids").Deserialize<string[]>()!;
                    var target=Read("folder");
                    var mode=Read("clipMode");
                    if (camera==null || !camera.Alive || !Safety.ValidBatch(ids,target,folder,mode,prefs.ClipMode,shots))
                    { permit.Clear(); Send("error","lost"); break; }
                    if (action=="prepareMove")
                    {
                        Send("prepared",permit.Prepare(ids,target,mode).ToString("N"));
                        break;
                    }
                    if (!permit.Consume(Read("permit"),ids,target,mode)) { Send("error","expired"); break; }
                    await TransferSelection(ids,target,TransferAction.Move,mode);
                    break;
#else
                case "prepareMove":
                case "move": Send("error","copyOnly"); break;
#endif
                case "settings":
                    prefs.Language=Read("language")=="en"?"en":"fr";
                    prefs.LanguageChosen=true;
                    prefs.ClipMode=Read("clipMode") switch { "all"=>"all", "lrv"=>"lrv", _=>"video" };
                    prefs.Theme=Read("theme"); prefs.Accent=Read("accent");
                    prefs.Strict=root.GetProperty("strict").GetBoolean();
                    prefs.Still=root.GetProperty("still").GetBoolean();
                    Save(); break;
            }
        }
        catch (Exception ex) {
            permit.Clear();
            if (test) File.WriteAllText(Path.Combine(data,"error.txt"),ex.ToString());
            Send("error","failed");
        }
    }
}
