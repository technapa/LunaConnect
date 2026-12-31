using System.Net;
using System.Reflection;
using System.Text.Json;

namespace LunaConnect;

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
#if WINDOWS
    public bool Maximized {get;set;}
    public Rectangle Bounds {get;set;}
#endif
}

internal sealed partial class MainWindow
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly string data;
    Settings prefs = new();
    readonly bool test = false;
    string folder = "";
    Camera? camera;
    readonly PendingDownload pending = new();
    PreviewRelay? player;
    bool busy, moving, closeAfter, ready, attempted;
    CancellationTokenSource job = new(), previews = new();
    readonly SemaphoreSlim slots = new(2);
    readonly Dictionary<string, Shot> shots = new();
    readonly Dictionary<string, FileSystemInfo> local = new();
    static byte[] Resource(string suffix)
    {
        var a = Assembly.GetExecutingAssembly();
        using var s = a.GetManifestResourceStream(a.GetManifestResourceNames().Single(n=>n.EndsWith(suffix)))!;
        using var mem = new MemoryStream();
        s.CopyTo(mem);
        return mem.ToArray();
    }
    static string TextOf(string name) => System.Text.Encoding.UTF8.GetString(Resource(name));

    void LoadSettings()
    {
        Directory.CreateDirectory(data);
        try { prefs = JsonSerializer.Deserialize<Settings>(File.ReadAllText(Path.Combine(data,"settings.json")),Json) ?? new(); }
        catch { prefs = new(); }
        if (prefs.ClipMode is not ("video" or "lrv" or "all")) prefs.ClipMode = "video";
        if (prefs.Language is not ("fr" or "en")) { prefs.Language = "fr"; prefs.LanguageChosen = false; }
        if (test) prefs.Folder = Directory.CreateDirectory(Path.Combine(data,"Destination")).FullName;
        if (string.IsNullOrWhiteSpace(prefs.Folder) || !Path.IsPathFullyQualified(prefs.Folder))
            prefs.Folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        folder = prefs.Folder;
    }

    void Save()
    {
        try {
            var path = Path.Combine(data,"settings.json");
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(prefs,Json));
            File.Move(path+".tmp",path,true);
        } catch { Send("error","saveError"); }
    }

    readonly string pageKey = Guid.NewGuid().ToString("N");

    void Disconnect()
    {
        permit.Clear(); approved=null;
        camera?.Dispose(); camera=null; shots.Clear(); ResetPreviews();
        Send("offline");
    }

    void StopPlayback()
    {
        var old = player;
        player = null;
        if (old != null) _ = old.DisposeAsync().AsTask();
    }

    void ResetPreviews() { StopPlayback(); previews.Cancel(); previews = new(); }

    void Play(string id, bool original, int request)
    {
        StopPlayback();
        if (camera is not {Alive:true} || !shots.TryGetValue(id,out var shot) || !shot.Main.Video)
        { Send("error","lost"); return; }
        camera.RequireNetwork();
        var media = original ? shot.Main : shot.PairedLrv ?? shot.Main;
        player = new PreviewRelay(camera,media,previews.Token,playback:true);
        Send("playback",new {id,request,url=player.Url});
    }

    async Task Connect()
    {
        if (busy) return;
        busy = true; job = new(); attempted=true;
        var previous = approved;
        Disconnect(); Send("scanning");
        try {
            var network = test ? null : CurrentNetwork();
            if (!test && network == null) { Send("error","networkNeeded"); return; }
            if (network != null && previous != network && !await Approve(network)) return;
            approved = network;
            var current = new Camera(test, local:test ? IPAddress.Loopback : network?.Local,
                valid:network == null ? null : () => MatchNetwork(network,CurrentNetwork()));
            camera=current;
            await current.Connect(job.Token);
            var result = await current.Read(job.Token);
            if (current != camera) return;
            current.RequireNetwork();
            foreach (var shot in result) shots.Add(Guid.NewGuid().ToString("N"),shot);
            Send("shots", shots.Select(p=>Describe(p.Key,p.Value)));
            if (pending.Name is { } name && result.Any(s=>s.Files.Any(f=>pending.Matches(f,folder))))
                Send("resumeReady",name);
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
                .Where(f=>(f.Attributes & (FileAttributes.Hidden | FileAttributes.System))==0 && (f is DirectoryInfo || !f.Name.EndsWith(".part")))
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

    async Task SetFolder(string path, bool standard)
    {
        folder = path;
        if (standard) { prefs.Folder=folder; Save(); }
        await Local();
    }

    bool creatingFolder;
    async Task CreateFolder(string expected, string name)
    {
        if (busy || expected != folder) { Send("folderError","folderChanged"); return; }
        creatingFolder = true;
        try {
            var result = await Task.Run(() => {
                var error = LocalFolder.Create(expected,name,out var created);
                return (error,created);
            });
            if (!ready) return;
            if (result.error != null) { Send("folderError",result.error); return; }
            await SetFolder(result.created!,false);
            Send("folderCreated");
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) {
            Send("folderError","folderFailed");
        }
        finally { creatingFolder = false; }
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
        id, name=shot.Main.Name, sd=shot.Main.Sd, video=shot.Main.Video, captured=shot.Main.Captured,
        hasProxy=shot.PairedLrv!=null, deletion=shot.ForDeletion().Select(f=>f.Name).ToArray(),
        discardLrv=shot.ProxyToDiscard("video")?.Name,
        plans=new[]{"video","lrv","all"}.ToDictionary(mode=>mode,mode=>shot.ForTransfer(mode).Select(f=>f.Name).ToArray())
    };

    async Task ProcessSelection(string[] ids, string expectedFolder, TransferAction action, string mode)
    {
        if (camera==null || !camera.Alive || expectedFolder!=folder || ids.Length==0 ||
            !Safety.ValidBatch(ids,expectedFolder,folder,mode,prefs.ClipMode,shots)) { Send("error","lost"); return; }
        busy=moving=true; job=new(); ResetPreviews();
        bool copy = action == TransferAction.Copy;
        bool deleting = action == TransferAction.Delete;
        Send("moving",new { count=ids.Length,copy,deleting });
        int done = 0;
        int confirmed = 0;
        string? error = null;
        string current = "";
        Shot? activeShot = null;
        var source = camera;
        var started = Environment.TickCount64;
        bool? streaming = null, awake = null;
        long lastMedia = 0;
        string phase = "starting";
        int probesBefore = source.MissedProbes;
        bool CanResume() => !deleting && activeShot != null && activeShot.ForTransfer(mode).Any(f=>pending.Matches(f,folder));
        try {
            source.Transferring = !deleting;
            await source.WaitForNetwork(job.Token);
#if WINDOWS
            using var activity = !test && !deleting && approved != null ? new TransferActivity(approved.Adapter) : null;
            streaming = activity?.StreamingEnabled;
            awake = activity?.SleepBlocked;
#endif
            var progress = new Progress<ProgressInfo>(p=> { if (moving) Send("progress",p); });
            var transfer = new Transfer(source, p => {
                phase = p.Phase;
                if (p.Done > 0 && p.Phase is "receiving" or "reread") lastMedia = Environment.TickCount64;
                ((IProgress<ProgressInfo>)progress).Report(p);
            }, pending);
#if PRIVATE_MOVES
            if (deleting) {
                // A card change or a new pairing must never extend the confirmed list.
                var fresh = (await source.Read(job.Token)).ToDictionary(s=>s.Main);
                foreach (var id in ids) {
                    var expected = shots[id];
                    if (!fresh.TryGetValue(expected.Main,out var found) ||
                        !expected.ForDeletion().SequenceEqual(found.ForDeletion()))
                        throw new InvalidDataException();
                }
            }
#endif
            Dictionary<Shot,string[]>? batch = null;
            if (!copy) {
                var selection=ids.Select(id=>shots[id]).ToArray();
                batch=await Task.Run(()=>transfer.Batch(selection,expectedFolder,true,action,mode,job.Token,
                    shot=>{activeShot=shot; current=shot.Main.Name;}, _=>confirmed++));
            }
            foreach (var id in ids) {
                var shot = shots[id];
                activeShot = shot;
                current=shot.Main.Name;
                string[] targets = batch!=null ? batch[shot] :
                    await Task.Run(()=>transfer.Run(shot,expectedFolder,prefs.Strict,action,mode,job.Token));
                done++;
                object? remaining = null;
                if (!copy) {
                    shots.Remove(id);
                    var proxy = shot.ProxyToDiscard(mode);
                    var excluded = shot.Files.Except(deleting ? shot.ForDeletion() : shot.ForTransfer(mode)).Where(f=>f!=proxy).ToArray();
                    if (excluded.Length > 0) {
                        // Recheck remaining companions before making them selectable again.
                        var present = new List<Media>();
                        try {
                            foreach (var file in excluded)
                                if (await source.Probe(file,job.Token) != null) present.Add(file);
                        }
                        catch (Exception ex) when (ex is IOException or HttpRequestException or
                            OperationCanceledException or InvalidDataException) {
                            // Removal is confirmed. Do not leave its old selection actionable.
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
                if (error!=null && copy) break;
            }
        }
        catch (IncompleteRecording ex) { current=ex.First; error=deleting?"partialDelete":"partialMove"; }
        catch (Exception ex) when (ex is UnsafeRecording or DeleteNotSent { InnerException: UnsafeRecording }) {
            error=confirmed>0?"refreshNeeded":deleting?"unsafeDelete":"unsafeMove";
        }
        catch (DeleteNotSent ex) when (ex.InnerException is ControlUnavailable) {
            error=deleting?"deleteUnavailable":"controlUnavailable";
        }
        catch (DeleteUnconfirmed) { error=deleting?"deleteUncertain":"uncertain"; Disconnect(); }
        catch (Exception) when (camera == null || !camera.Alive) { error=CanResume()?"resumeLost":"lost"; Disconnect(); }
        catch (Exception ex) when (ex is ReadInterrupted or DeleteNotSent { InnerException: ReadInterrupted }) {
            error=CanResume()?"resumeLost":"interrupted";
        }
        catch (Exception ex) when (ex is MediaMissing or DeleteNotSent { InnerException: MediaMissing }) { error="mediaMissing"; }
        catch (Exception ex) { error=job.IsCancellationRequested?"stopped":deleting?"deleteFailed":
            ex is InvalidDataException?"mismatch":ex is UnauthorizedAccessException or DirectoryNotFoundException?"writeError":"failed"; }
        finally {
            source.Transferring = false;
            if (confirmed>done) {
                // A later recording failed. Do not leave already removed clips actionable.
                done=confirmed;
                Disconnect();
            }
            if (!test && error!=null && error!="stopped") {
                // One local diagnostic only. Never record paths, names, profiles or exception messages.
                try {
                    File.WriteAllText(Path.Combine(data,"last-transfer-error.json"),JsonSerializer.Serialize(new {
                        utc = DateTimeOffset.UtcNow, elapsedMs = Environment.TickCount64-started,
                        error, copy, deleting, selected=ids.Length, confirmed, streaming, awake, source.NetworkFailure, source.LinkFailure,
                        phase, missedProbes = source.MissedProbes - probesBefore,
                        lastMediaProgressMsAgo = lastMedia == 0 ? -1 : Environment.TickCount64-lastMedia,
                        lastHelloMsAgo = source.HelloAge, lastReplyMsAgo = source.ReplyAge
                    },Json));
                } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            busy=moving=false;
            Send("finished",new {done,error,current,copy,deleting});
            if (closeAfter) Close(); else if (!deleting) await Local();
        }
    }

    async Task Dispatch(string json, string source, string currentPage)
    {
        try {
            if (json.Length > 4_000_000) return;
            using var doc = JsonDocument.Parse(json,new JsonDocumentOptions { MaxDepth=6 });
            var root=doc.RootElement;
            if (root.ValueKind!=JsonValueKind.Object || !root.TryGetProperty("pageKey",out var keyValue) ||
                keyValue.ValueKind!=JsonValueKind.String ||
                !Safety.TrustedPage(source,currentPage,pageKey,keyValue.GetString())) return;
            string Read(string key) => root.GetProperty(key).GetString() ?? "";
            var action=Read("action");
            if (action=="ready" && !ready) {
                ready=true; Send("prefs",prefs); await Local();
                await OnReady();
                return;
            }
            if (!ready) return;
            if (action=="stop") { job.Cancel(); return; }
            if (creatingFolder && action!="thumb") return;
            if (action=="createFolder") {
                permit.Clear();
                await CreateFolder(Read("folder"),Read("name"));
                return;
            }
            if (busy) return;
            if (action is not ("move" or "delete" or "thumb")) permit.Clear();
            switch(action)
            {
                case "wifi":
                    if (!test) OpenWifi();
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
                    if (!test && Directory.Exists(folder)) Explore();
                    break;
                case "thumb": await Thumbnail(Read("id")); break;
                case "play": Play(Read("id"),root.GetProperty("original").GetBoolean(),root.GetProperty("request").GetInt32()); break;
                case "endPlay": StopPlayback(); break;
                case "copy":
                    await ProcessSelection(root.GetProperty("ids").Deserialize<string[]>()!, Read("folder"),
                        TransferAction.Copy,Read("clipMode"));
                    break;
#if PRIVATE_MOVES
                case "prepareMove":
                case "move":
                case "prepareDelete":
                case "delete":
                    bool deleting=action is "prepareDelete" or "delete";
                    var ids=root.GetProperty("ids").Deserialize<string[]>()!;
                    var target=deleting ? folder : Read("folder");
                    var mode=Read("clipMode");
                    if (camera==null || !camera.Alive || !Safety.ValidBatch(ids,target,folder,mode,prefs.ClipMode,shots))
                    { permit.Clear(); Send("error","lost"); break; }
                    // The operation is bound to the permit. A move can never authorize a discard.
                    string purpose = deleting ? "delete-"+mode : mode;
                    if (action is "prepareMove" or "prepareDelete")
                    {
                        Send(deleting?"preparedDelete":"prepared",permit.Prepare(ids,target,purpose).ToString("N"));
                        break;
                    }
                    if (!permit.Consume(Read("permit"),ids,target,purpose)) { Send("error","expired"); break; }
                    await ProcessSelection(ids,target,deleting?TransferAction.Delete:TransferAction.Move,mode);
                    break;
#else
                case "prepareMove":
                case "prepareDelete":
                case "delete":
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

    void Watch()
    {
        if (!ready || test || !prefs.LanguageChosen) return;
        var current = CurrentNetwork();
        if (approved != null && (camera == null || !camera.KeepSession(MatchNetwork(approved,current),moving)))
        {
            bool transferring = moving;
            Disconnect();
            job.Cancel();
            if (!transferring) Send("error","lost");
            attempted = false;
            return;
        }
        if (current == null) attempted = false;
        if (current != null && !attempted && !busy && !creatingFolder && camera == null) _ = Connect();
    }
}
