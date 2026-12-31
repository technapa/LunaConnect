using LunaConnect;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;

if(args.Contains("--read-recordings")) {
    foreach(var file in args.Skip(1)) RecordingChecks.Show(file);
    return;
}
var root = Directory.CreateDirectory(Path.Combine("artifacts","checks-"+Guid.NewGuid().ToString("N"))).FullName;
int passed=0;
void Check(bool ok,string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine($"OK {++passed} {name}");
}
if(args.Contains("--silent-control")) { await ControlChecks.SilentControl(root,Check,args.Contains("--move")); return; }
await RecordingChecks.Run(root,Check);
if(args.Contains("--groups-only")) return;
await ControlChecks.Run(Check);
if(args.Contains("--control-only")) return;
foreach (string bad in new[]{"","  ",".","..","../escape","a/b",@"a\b",@"C:\temp","trail."," test","x\0y","a:b",new string('x',256)})
    Check(LocalFolder.Create(root,bad,out _)=="invalidFolder","invalid folder name");
if (OperatingSystem.IsWindows())
    Check(LocalFolder.Create(root,"NUL.txt",out _)=="invalidFolder","reserved device");
Check(LocalFolder.Create(root,"Séance 01",out var child)==null && child==Path.Combine(root,"Séance 01") &&
    Directory.Exists(child),"create local folder");
Check(LocalFolder.Create(root,"Séance 01",out _)=="folderExists","reject existing directory");
File.WriteAllText(Path.Combine(root,"taken"),"untouched");
Check(LocalFolder.Create(root,"taken",out _)=="folderExists" &&
    File.ReadAllText(Path.Combine(root,"taken"))=="untouched","preserve existing file");
var missing=Path.Combine(root,"missing");
Check(LocalFolder.Create(missing,"child",out _)=="folderFailed" && !Directory.Exists(missing),"no implicit parent creation");
string path="/storage_internal/DCIM/Camera01/VID_20261219_124010_001.mp4";
string sd="/DCIM/Camera01/VID_20261219_124010_001.mp4";
Shot shot = new([new Media(path)]);
Check(shot.Main.Captured == new DateTime(2026,12,19,12,40,10,DateTimeKind.Unspecified) &&
    shot.Main.Captured?.Kind == DateTimeKind.Unspecified,"camera wall clock without timezone conversion");
Check(new Media("IMG_20240229_235959_001.jpg").Captured == new DateTime(2024,2,29,23,59,59) &&
    new Media("IMG_20260229_235959_001.jpg").Captured == null &&
    new Media("VID_20261219_246001_00_001.mp4").Captured == null &&
    new Media("VID_123.mp4").Captured == null,"validate dates, times and missing timestamps");
Check(Convert.ToHexString(Wire.Packet(16,8,1,[8,48,8,15,8,11]))=="55434432010C04100F0000000800020100008000000830080F080B7C008E7C","captured UCD2 frame");
Check(Wire.Packet(15).SequenceEqual(Convert.FromHexString("55434432010c050f000000003705477c")), "captured hello");
Check(Wire.Page(3,150).SequenceEqual(new byte[]{8,2,16,150,1,24,50,32,3}),"SD page 4");
Check(Wire.Decode([16,50]).Paths.Count==0,"empty last page");
byte[] entry=Wire.DeleteBody([path]);
Check(Wire.Decode([10,(byte)entry.Length,..entry]).Paths.Single()==path,"nested list");
Check(Wire.Decode([..entry,16,1]).Total==1,"list count");
Check(!Media.Valid("/DCIM/Camera01/../IMG.jpg")&&!Media.Valid("/DCIM/Camera01/CON.mp4")&&
      !Media.Valid(sd+".tmp")&&!Media.Valid(sd+"\n")&&!Media.Valid("/DCIM/Camera01/a.mp4:foo.jpg"),"untrusted paths");
Check(Shot.Group([path,sd,sd.Replace("VID_","LRV_").Replace(".mp4",".lrv")]) is [_,_] two &&
    two.Single(s=>s.Main.Sd).Files.Length==2,"storage identity and sidecar");
Check(Shot.Group([sd,sd.Replace("_001.mp4","_01_001.mp4")]).Length==2,"ambiguous video pair remains separate");
Check(Shot.Group(["/DCIM/Camera01/IMG_123.jpg","/DCIM/Camera01/IMG_123.dng"]).Single().Files.Length==2,"RAW pair");
var batch=new Dictionary<string,Shot>{{"a",shot},{"b",shot}};
Check(Safety.ValidBatch(["a"],root,root,"video","video",batch),"fresh native selection");
Check(!Safety.ValidBatch(["a","a"],root,root,"video","video",batch) &&
    !Safety.ValidBatch(["missing"],root,root,"video","video",batch) &&
    !Safety.ValidBatch(["a"],root,"changed","video","video",batch) &&
    !Safety.ValidBatch(["a"],root,root,"all","video",batch),"reject duplicate, stale and altered batches");
var permit=new MovePermit();
string Issue()=>permit.Prepare(["a"],root,"video").ToString("N");
var issued=Issue();
Check(permit.Consume(issued,["a"],root,"video") && !permit.Consume(issued,["a"],root,"video"),"single use confirmation");
Check(!permit.Consume(Issue(),["b"],root,"video") && !permit.Consume(Issue(),["a"],root,"all") &&
    !permit.Consume(Issue(),["a"],"changed","video"),"confirmation tied to batch, mode and destination");
issued=Issue();permit.Clear();
Check(!permit.Consume(issued,["a"],root,"video"),"cancel invalidates confirmation");
var key=Guid.NewGuid().ToString("N");
Check(Safety.TrustedPage("about:blank","about:blank",key,key) &&
    !Safety.TrustedPage("https://example.invalid","about:blank",key,key) &&
    !Safety.TrustedPage("about:blank","about:blank",key,"") &&
    !Safety.TrustedPage("about:blank","https://example.invalid",key,key),"WebView source and page token");
Check(CameraNetwork.Compatible(IPAddress.Parse("192.168.42.8")) &&
    !CameraNetwork.Compatible(IPAddress.Parse("192.168.42.1")) &&
    !CameraNetwork.Compatible(IPAddress.Loopback),"camera network local address");
using(var disconnected = new Camera(true,valid:()=>false)) {
    try {disconnected.RequireNetwork();throw new Exception("changed network accepted");}
    catch(IOException){Check(!disconnected.Alive,"discard connection on network change");}
}
#if WINDOWS
var p=await Preview.Local(Path.GetFullPath("artifacts/media/internal/"+shot.Main.Name),true,default);
using(var jpg=new MemoryStream(Convert.FromBase64String(p.Image.Split(',')[1])))
using(var bmp=new Bitmap(jpg)){
    var color=bmp.GetPixel(20,20);
    Check(p.Duration==10 && p.Position==1 && color.B>220 && color.R<16 && color.G<16,"blue at 10%, not red at zero");
}
#endif
using (var bad=new HttpResponseMessage(HttpStatusCode.PartialContent){Content=new ByteArrayContent([1])})
{
    bad.Content.Headers.ContentRange=new ContentRangeHeaderValue(0,0,9_000_000_000L);
    Check(Stamp.From(bad).Size==9_000_000_000L,"64-bit video size");
}
string lrv=sd.Replace("VID_","LRV_").Replace(".mp4",".LRV");
var clip=Shot.Group([lrv,sd]).Single();
Check(clip.Main.Path==sd && clip.Preview.Path==lrv, "video and lightweight preview");
Check(Shot.Group([sd.Replace("_001.mp4","_00_001.mp4"),lrv.Replace("_001.LRV","_01_001.LRV")]).Single().Files.Length==2,"legacy proxy name");
Check(Shot.Group(["/DCIM/Camera01/VID_12.MP4","/DCIM/Camera01/LRV_12.lrv"]).Single().Files.Length==2,"short name");
Check(Shot.Group([lrv]).Single().ForTransfer("video").Length==0,"orphan LRV excluded");
Check(Shot.Group([sd,sd.Replace(".mp4",".srt"),lrv]).Single().ForTransfer("lrv").Length==2,"skip subtitle in MP4 + LRV");
Check(Shot.Group([sd,sd.Replace(".mp4",".srt"),lrv]).Single().ForTransfer("all").Length==3,"include subtitle with all files");
Check(Shot.Group(["/DCIM/Camera01/IMG_123.jpg","/DCIM/Camera01/IMG_123.dng"]).Single().ForTransfer("video").Length==2,"keep RAW and JPG");
foreach (var action in new[]{TransferAction.Copy,TransferAction.Move})
foreach (string policy in new[]{"video","lrv","all"})
{
    var stub=new Source("good");
    string[] expected=policy=="video"?[sd]:[sd,lrv];
    var phases=new List<string>();
    var dir=Directory.CreateDirectory(Path.Combine(root,action+"-"+policy)).FullName;
    var paths=await new Transfer(stub,x=>phases.Add(x.Phase)).Run(clip,dir,false,action,policy,default);
    Check(paths.Select(Path.GetFileName).SequenceEqual(expected.Select(Path.GetFileName)) &&
        stub.Fetched.SequenceEqual(expected.SelectMany(f=>Enumerable.Repeat(f,action==TransferAction.Move?2:1))) &&
        phases.Count(p=>p=="verifying")==expected.Length,action+" "+policy+" files and verification");
    Check(action==TransferAction.Copy ? stub.Deletes==0 && !phases.Contains("removing") :
        stub.Deletes==1 && stub.Deleted.SequenceEqual([sd,lrv]),action+" "+policy+" deletion scope");
}
var isolated=Shot.Group([sd,lrv.Replace("Camera01","Camera02"),"/storage_internal"+lrv,lrv.Replace("_001.","_002.")]);
Check(isolated.All(s=>s.ProxyToDiscard("video")==null),"no cross-folder, cross-storage or adjacent proxy removal");
Check(Shot.Group([sd,lrv,sd.Replace(".mp4",".lrv")]).Single().ProxyToDiscard("video")==null,"two candidate proxies retained");
Check(Shot.Group([sd,sd.Replace("_001.mp4","_00_001.mp4"),lrv]).All(s=>s.ProxyToDiscard("video")==null),"two candidate MP4s retain proxy");
Check(Shot.Group([sd.Replace(".mp4",".mov"),lrv]).Single().ProxyToDiscard("video")==null,"MOV keeps proxy");
var legacy=Shot.Group([sd.Replace("_001.mp4","_00_001.mp4"),lrv.Replace("_001.LRV","_01_001.LRV")]).Single();
Check(legacy.ProxyToDiscard("video")==legacy.Preview,"legacy stream numbers");
var withSidecars=Shot.Group([sd,lrv,sd.Replace(".mp4",".srt"),sd.Replace(".mp4",".wav")]).Single();
Check(legacy.ForDeletion().SequenceEqual(legacy.Files) && isolated.All(s=>s.ForDeletion().Length==1) &&
    Shot.Group([sd,lrv,sd.Replace(".mp4",".lrv")]).Single().ForDeletion().SequenceEqual([clip.Main]),
    "delete pairs legacy names and never guesses between multiple proxies or storage locations");
var discard=new Source("good");
await new Transfer(discard,_=>{}).Discard(withSidecars,default);
Check(discard.Deletes==1 && discard.Deleted.SequenceEqual([sd,lrv]) && discard.Fetches==0 &&
    discard.Probes==6,"delete MP4 and LRV without saving or deleting subtitles and audio, check both absences");
foreach (string failure in new[]{"cancel","change","no-ack","proxy-remains"}) {
    var stub=new Source(failure);
    using var cancel=new CancellationTokenSource();
    var transfer=new Transfer(stub,p=>{if(failure=="cancel")cancel.Cancel();});
    try {
        await transfer.Discard(failure=="change"?shot:clip,cancel.Token);
        throw new Exception("incomplete deletion accepted");
    }
    catch (DeleteUnconfirmed) when (failure is "no-ack" or "proxy-remains") {
        Check(stub.Deletes==1 && stub.Fetches==0,"unconfirmed delete without retries "+failure);
    }
    catch (Exception ex) when (ex is OperationCanceledException or InvalidDataException) {
        Check(stub.Deletes==0 && failure is "cancel" or "change","abort before delete "+failure);
    }
}
var scoped=new Source("good");
await new Transfer(scoped,_=>{}).Run(withSidecars,root,true,TransferAction.Move,"video",default);
Check(scoped.Deleted.SequenceEqual([sd,lrv]) && scoped.Fetched.SequenceEqual([sd,sd]),"strict move keeps subtitles and audio, rereads MP4 only");
foreach (string failure in new[]{"cancel","same-size","proxy-changed","proxy-remains"})
{
    var stub=new Source(failure);
    using var cancel=new CancellationTokenSource();
    var transfer=new Transfer(stub,p=>{if(failure=="cancel" && p.Phase=="removing") cancel.Cancel();});
    var dir=Directory.CreateDirectory(Path.Combine(root,"proxy-"+failure)).FullName;
    try {
        await transfer.Run(clip,dir,true,TransferAction.Move,"video",cancel.Token);
        throw new Exception("incomplete move accepted");
    }
    catch (DeleteUnconfirmed) when (failure=="proxy-remains") {
        Check(stub.Deletes==1 && stub.Deleted.SequenceEqual([sd,lrv]) &&
            File.ReadAllBytes(Path.Combine(dir,clip.Main.Name)).SequenceEqual(Source.Data),"remaining LRV reported, no retry, local MP4 intact");
    }
    catch (OperationCanceledException) when (failure=="cancel") { Check(stub.Deletes==0,"cancel retains MP4 and LRV"); }
    catch (InvalidDataException) when (failure is "same-size" or "proxy-changed") { Check(stub.Deletes==0,failure+" retains MP4 and LRV"); }
}
var badCopy=new Source("same-size");
try {
    await new Transfer(badCopy,_=>{}).Run(clip,root,true,TransferAction.Copy,"video",default);
    throw new Exception("corrupted copy accepted");
} catch (InvalidDataException) { Check(badCopy.Deletes==0,"strict copy mismatch"); }
var dest = Path.Combine(root,shot.Main.Name);
File.WriteAllText(dest,"existing");
var good=new Source("good");
var result=await new Transfer(good,_=>{}).Run(shot,root,false,TransferAction.Move,"all",default);
Check(good.Deletes==1 && File.ReadAllText(dest)=="existing" && File.ReadAllBytes(result.Single()).SequenceEqual(Source.Data),"no overwrite");
Check(good.Fetches==2 && good.Probes==3,"moves always reread, check size and confirm removal");
foreach(string mode in new[]{"cut","disconnect","change","metadata","wrong-size","bad-status","html","no-length","cancel","failed-sidecar","refused","no-ack","same-size","disk-lock","corrupt"})
{
    var source = new Source(mode);
    var dir=Directory.CreateDirectory(Path.Combine(root,mode)).FullName;
    using var cancel = new CancellationTokenSource();
    bool failed=false;
    FileStream? block=null;
    try {
        var entity=mode=="failed-sidecar"?new Shot([shot.Main,new Media(path.Replace("VID_","LRV_").Replace(".mp4",".lrv"))]):shot;
        var job=new Transfer(source,info=>{
            if(mode=="cancel" && info.Phase=="removing") cancel.Cancel();
            if(mode=="disk-lock" && info.Phase=="receiving")
                block=File.Open(Path.Combine(dir,shot.Main.Name),FileMode.CreateNew,FileAccess.Write,FileShare.None);
            if(mode=="corrupt" && info.Phase=="verifying") {
                try { File.WriteAllBytes(Path.Combine(dir,shot.Main.Name),[0]); }
                catch(IOException) { throw new InvalidDataException("Locked as expected"); }
            }
        });
        await job.Run(entity,dir,mode=="same-size",TransferAction.Move,"all",cancel.Token);
    }
    catch(Exception ex) when (ex is IOException or OperationCanceledException or InvalidDataException or HttpRequestException)
    {
        failed=true;
        if(mode is "refused" or "no-ack") Check(ex is DeleteUnconfirmed,"uncertain status");
    }
    finally {block?.Dispose();}
    bool dispatched=mode is "refused" or "no-ack" or "disk-lock";
    Check(failed==(mode!="disk-lock") && source.Deletes==(dispatched?1:0) && !Directory.EnumerateFiles(dir,"*.part").Any(),mode);
    if(dispatched)Check(Directory.GetFiles(dir).Any(f=>File.ReadAllBytes(f).SequenceEqual(Source.Data)),"verified local copy remaining");
}
foreach (string mode in new[]{"resume","ignore","bad-range","changed-range","mixed","stop-retry","reread-cut","busy","late"}) {
    var source = new Source(mode);
    using var cancel = new CancellationTokenSource();
    var dir = Directory.CreateDirectory(Path.Combine(root,"wifi-"+mode)).FullName;
    int retries = 0;
    var transfer = new Transfer(source,p=>{
        if (p.Phase=="retrying") { retries++; if(mode=="stop-retry") cancel.Cancel(); }
    });
    try {
        var files = await transfer.Run(clip,dir,false,mode=="mixed"?TransferAction.Copy:TransferAction.Move,"video",cancel.Token);
        Check(mode is "resume" or "ignore" or "reread-cut" or "busy" or "late" && retries==(mode=="late"?0:1) &&
            (mode is "resume" or "ignore" ? source.Offsets.SequenceEqual([2L]) : source.Offsets.Count==0) &&
            source.Deletes==1 && source.Deleted.SequenceEqual([sd,lrv]) &&
            File.ReadAllBytes(files.Single()).SequenceEqual(Source.Data),"transient read "+mode);
    }
    catch(InvalidDataException) when(mode is "bad-range" or "changed-range" or "mixed") {
        Check(source.Deletes==0 && !Directory.EnumerateFiles(dir).Any(),"reject unsafe recovery "+mode);
    }
    catch(OperationCanceledException) when(mode=="stop-retry") {
        Check(retries==1 && source.Offsets.Count==0 && source.Deletes==0 && !Directory.EnumerateFiles(dir).Any(),"stop during retry");
    }
}
foreach (string failure in new[]{"offline","reread-lost"}) {
    var dir = Directory.CreateDirectory(Path.Combine(root,"session-"+failure)).FullName;
    using var pending = new PendingDownload();
    var first = new Source(failure);
    try {
        await new Transfer(first,_=>{},pending).Run(clip,dir,true,TransferAction.Move,"video",default);
        throw new Exception("lost session accepted");
    } catch (ReadInterrupted) {
        Check(first.Deletes==0 && pending.Available && Directory.GetFiles(dir,"*.part").Length==1 &&
            !File.Exists(Path.Combine(dir,clip.Main.Name)),"private checkpoint "+failure);
    }
    var next = new Source("good");
    var saved = await new Transfer(next,_=>{},pending).Run(clip,dir,false,TransferAction.Copy,"video",default);
    Check(!pending.Available && next.Deletes==0 && next.Fetches==1 &&
        (failure=="offline"?next.Offsets.SequenceEqual([2L]):next.Offsets.Count==0) &&
        Directory.GetFiles(dir).Length==1 && File.ReadAllBytes(saved.Single()).SequenceEqual(Source.Data),
        "new session forces full verification without inheriting a move "+failure);
}
{
    var dir = Directory.CreateDirectory(Path.Combine(root,"duplicates")).FullName;
    string first = Path.Combine(dir,clip.Main.Name);
    string numbered = Path.Combine(dir,Path.GetFileNameWithoutExtension(first)+" (2).mp4");
    File.WriteAllBytes(first,[6,5,4,3,2,1]);
    File.WriteAllBytes(numbered,Source.Data);
    var source = new Source("good");
    var saved = await new Transfer(source,_=>{}).Run(clip,dir,true,TransferAction.Move,"video",default);
    Check(saved.Single()==numbered && File.ReadAllBytes(first)[0]==6 && Directory.GetFiles(dir).Length==2 &&
        source.Deletes==1 && source.Fetches==2,"reuse numbered file only after matching SHA-256, ignore same-size mismatch");
    File.WriteAllBytes(numbered,[6,5,4,3,2,1]);
    var other = await new Transfer(new Source("good"),_=>{}).Run(clip,dir,false,TransferAction.Copy,"video",default);
    Check(other.Single().EndsWith(" (1).mp4") && Directory.GetFiles(dir).Length==3 &&
        File.ReadAllBytes(other.Single()).SequenceEqual(Source.Data),"different content gets its own file");
}
{
    var lost = new Source("good");
    var dir = Directory.CreateDirectory(Path.Combine(root,"control")).FullName;
    try {
        await new Transfer(lost,p=>{if(p.Phase=="removing") lost.Alive=false;}).Run(clip,dir,true,TransferAction.Move,"video",default);
        throw new Exception("missing control link accepted");
    } catch (IOException ex) when (ex is not DeleteUnconfirmed) {
        Check(lost.Deletes==0 && Directory.GetFiles(dir).Length==1,"lost control before dispatch retains MP4 and LRV");
    }
    var missingFile = new Source("missing");
    try {
        await new Transfer(missingFile,_=>{}).Run(clip,dir,true,TransferAction.Move,"video",default);
        throw new Exception("missing LRV ignored");
    } catch (MediaMissing) {
        Check(missingFile.Probes==2 && missingFile.Deletes==0,"missing LRV checked twice, original retained");
    }
    using var pending = new PendingDownload();
    var upper = new Shot([new Media(sd.Replace(".mp4",".MP4"))]);
    var retryDir = Directory.CreateDirectory(Path.Combine(root,"appeared")).FullName;
    try { await new Transfer(new Source("offline"),_=>{},pending).Run(upper,retryDir,true,TransferAction.Move,"video",default); }
    catch (ReadInterrupted) { Check(pending.Available,"pending before external copy"); }
    File.WriteAllBytes(Path.Combine(retryDir,upper.Main.Name),Source.Data);
    await new Transfer(new Source("good"),_=>{},pending).Run(upper,retryDir,false,TransferAction.Copy,"video",default);
    Check(!pending.Available && Directory.GetFiles(retryDir).Length==1,"reuse matching uppercase file added during outage");
}
// A real HTTP body truncated by TCP close exercises HttpClient's streaming
// exception as well as range generation and validation. Loopback only.
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
    var token = deadline.Token;
    using var listener = new TcpListener(IPAddress.Loopback,0);
    listener.Start();
    var body = new byte[2*1024*1024+29];
    new Random(141).NextBytes(body);
    const int split = 700013;
    bool cutOnce = false;
    var server = Task.Run(async () => {
        foreach (var request in new[]{"bytes=0-0","","bytes=700013-","","bytes=0-0"}) {
            using var client = await listener.AcceptTcpClientAsync(token);
            using var stream = client.GetStream();
            using var lines = new StreamReader(stream,Encoding.ASCII);
            string range = "";
            while (await lines.ReadLineAsync(token) is {Length:>0} line)
                if (line.StartsWith("Range: ",StringComparison.OrdinalIgnoreCase)) range = line[7..];
            if (request!=range) throw new Exception($"unexpected range {range}, expected {request}");
            int start = range=="bytes=700013-" ? split : 0;
            int length = range=="bytes=0-0" ? 1 : body.Length-start;
            bool partial = range!="";
            string headers = partial ? "206 Partial Content\r\nContent-Range: bytes "+start+"-"+(start+length-1)+"/"+body.Length : "200 OK";
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {headers}\r\nConnection: close\r\nContent-Length: {length}\r\n\r\n"),token);
            int send = !partial && !cutOnce ? split : length;
            if (!partial) cutOnce=true;
            await stream.WriteAsync(body.AsMemory(start,send),token);
        }
    },token);
    using var camera = new Camera(true,mediaPort:((IPEndPoint)listener.LocalEndpoint).Port);
    var dir = Directory.CreateDirectory(Path.Combine(root,"loopback")).FullName;
    var phases = new List<string>();
    var paths = await new Transfer(camera,p=>phases.Add(p.Phase)).Run(shot,dir,false,TransferAction.Copy,"video",token);
    await server;
    Check(phases.Count(p=>p=="retrying")==1 && phases.Contains("reread") &&
        File.ReadAllBytes(paths.Single()).SequenceEqual(body),"TCP disconnect at 700013, HTTP Range and independent full reread");
}
if (!OperatingSystem.IsWindows()) {
    var source = new Source("ok");
    var dir = Directory.CreateDirectory(Path.Combine(root,"replaced")).FullName;
    var file = Path.Combine(dir,shot.Main.Name);
    var transfer = new Transfer(source,p => {
        if (p.Phase=="removing") { File.Delete(file); File.WriteAllBytes(file,[6,5,4,3,2,1]); }
    });
    try { await transfer.Run(shot,dir,true,TransferAction.Move,"video",default); throw new Exception("replacement accepted"); }
    catch (InvalidDataException) { Check(source.Deletes==0,"Unix replacement prevents deletion"); }
}
if(args.Contains("--legacy")){
    using var cam=new Camera(true,16666,18081,true);
    await cam.Connect(default);
    Shot[] all=await cam.Read(default);
    Check(all.Length>0,"community simulator HTML fallback");
    var item=all.First(s=>s.Main.Video);
    var remote=await Preview.Remote(cam,item.Main,default);
    Check(remote.Position==1,"remote 10%");
    await new Transfer(cam,_=>{}).Run(item,root,true,TransferAction.Move,"all",default);
    Check(!(await cam.Read(default)).Any(x=>x.Main==item.Main),"community simulator delete");
}
Console.WriteLine($"{passed} checks passed");

internal sealed class Source(string mode):ISource
{
    public Task<byte[]> ReadTail(Media file, Stamp stamp, CancellationToken token) => Task.FromResult(Data);
    public Task<Dictionary<Media,Recording>> Inspect(Media[] removals,CancellationToken token)
    {
        var videos=removals.Where(f=>f.Video).ToArray();
        return Task.FromResult(videos.ToDictionary(f=>f,f=>new Recording(
            videos.FirstOrDefault(m=>m.Extension==".mp4" && m.Key==f.Key) ?? f,0,new Stamp(6,null,null),
            System.Security.Cryptography.SHA256.HashData(Data))));
    }
    public bool Alive { get; set; } = true;
    public List<long> Offsets = [];
    internal static readonly byte[] Data=[1,2,3,4,5,6];
    public int Deletes,Probes,Fetches;
    public List<string> Fetched = [], Deleted = [];
    public Task<Stamp?> Probe(Media file,CancellationToken token)
    {
        Probes++;
        if(mode=="missing" || mode=="late" && Probes==1) return Task.FromResult<Stamp?>(null);
        if (mode=="busy" && Probes==1) throw new HttpRequestException("busy",null,HttpStatusCode.ServiceUnavailable);
        if(Deletes>0 && mode!="refused" && !(mode=="proxy-remains" && file.Extension==".lrv")) return Task.FromResult<Stamp?>(null);
        if(mode=="proxy-changed" && file.Extension==".lrv" && Fetches>0) return Task.FromResult<Stamp?>(new Stamp(7,null,null));
        return Task.FromResult<Stamp?>(new Stamp(mode=="change"&&Probes==2?7:6,mode=="metadata"&&Probes==2?"\"other\"":null,null));
    }
    public Task<HttpResponseMessage> Fetch(Media file,CancellationToken token)
    {
        Fetches++;
        Fetched.Add(file.Path);
        if(mode=="disconnect"||mode=="failed-sidecar"&&file.Extension==".lrv") throw new HttpRequestException();
        if (mode=="offline") Alive=false;
        if (mode=="reread-lost" && Fetches==2) { Alive=false; throw new HttpRequestException(); }
        bool cut=mode is "cut" or "offline" || (mode is "resume" or "ignore" or "bad-range" or "changed-range" or "mixed" or "stop-retry" && Fetches==1)
            || mode=="reread-cut" && Fetches==2;
        byte[] bytes=mode=="same-size"&&Fetches==2?[7,8,9,10,11,12]:cut?[1,2]:Data;
        var res=new HttpResponseMessage(mode=="bad-status"?HttpStatusCode.PartialContent:HttpStatusCode.OK){
            Content=new ByteArrayContent(bytes)
        };
        res.Content.Headers.ContentLength=mode=="wrong-size"?3:6;
        if(mode=="no-length")res.Content.Headers.ContentLength=null;
        if(mode=="html")res.Content.Headers.ContentType=new MediaTypeHeaderValue("text/html");
        return Task.FromResult(res);
    }
    public Task<HttpResponseMessage> Range(Media file,long start,CancellationToken token)
    {
        Offsets.Add(start);
        if(mode is "ignore" or "cut") return Fetch(file,token);
        byte[] tail=mode=="mixed"?[0,0,0,0]:Data[(int)start..];
        var res=new HttpResponseMessage(HttpStatusCode.PartialContent){Content=new ByteArrayContent(tail)};
        if(mode=="changed-range") res.Headers.ETag = new EntityTagHeaderValue("\"changed\"");
        res.Content.Headers.ContentRange=new ContentRangeHeaderValue(mode=="bad-range"?0:start,5,6);
        return Task.FromResult(res);
    }
    public async Task Delete(Media[] files,Func<CancellationToken,Task> validate,CancellationToken untilDispatch)
    {
        try {
            untilDispatch.ThrowIfCancellationRequested();
            await validate(untilDispatch);
            untilDispatch.ThrowIfCancellationRequested();
        } catch(Exception ex) { throw new DeleteNotSent(ex); }
        Deletes++;
        Deleted.AddRange(files.Select(f=>f.Path));
        if(mode=="no-ack") throw new IOException();
    }
}
