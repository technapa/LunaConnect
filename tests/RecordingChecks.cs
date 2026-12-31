using System.Text;
using LunaConnect;

internal static class RecordingChecks
{
    const string Folder="/DCIM/Camera01/";
    static readonly Shot First=Clip("100000_028"), Last=Clip("102959_029"), Other=Clip("110000_030");
    static Shot Clip(string name) => new([new Media(Folder+"VID_20260101_"+name+".mp4"),
        new Media(Folder+"LRV_20260101_"+name+".lrv")]);

    internal static byte[] Footer(string first,byte channel)
    {
        byte[] path=Encoding.UTF8.GetBytes(first);
        return [210,1,(byte)(path.Length+8),8,0,16,channel,26,(byte)path.Length,..path,32,0,
            .."8db42d694ccc418790edff439fe026bf"u8];
    }

    // Offline validation of a local file, without opening a camera or a socket.
    internal static void Show(string file)
    {
        using var stream=File.OpenRead(file);
        var buffer=new byte[(int)Math.Min(stream.Length,Recording.TailSize)];
        stream.Seek(-buffer.Length,SeekOrigin.End);
        stream.ReadExactly(buffer);
        var info=Recording.Parse(new Media(Folder+Path.GetFileName(file)),new Stamp(stream.Length,null,null),buffer);
        Console.WriteLine($"{Path.GetFileName(file)} -> {info.First.Name}, part {info.Part+1}");
    }

    internal static async Task Run(string root,Action<bool,string> check)
    {
        var index=First.Files.Concat(Last.Files).ToHashSet();
        foreach (var changed in new[]{index.Append(Other.Main).ToHashSet(),index.Except(Last.Files).ToHashSet()}) {
            try {
                Camera.VerifyInventory(index,changed,First.Files,true);
                throw new Exception("Stale catalogue accepted");
            } catch(UnsafeRecording) { check(true,"late change in number of segments blocks dispatch "+changed.Count); }
        }
        Camera.VerifyInventory(index, index,First.Files,true);
        foreach (var mode in new[]{"full","failed","cancel","first-only","last-only","broken","stale","missing-first",
            "partial-discard","discard","other","wrong-channel","missing-proxy","unknown","switch-folder","stop-last","wrong-content",
            "case-alias","legacy-alias","late-main","late-proxy","late-discard","late-second"}) {
            var dir=Directory.CreateDirectory(Path.Combine(root,"recording-"+mode)).FullName;
            using var cancel=new CancellationTokenSource();
            var source=new SplitCamera(mode,dir);
            Shot[] shots=mode switch {
                "first-only" or "missing-proxy" or "case-alias" or "legacy-alias" => [First],
                "last-only" or "missing-first" or "partial-discard"=>[Last],
                "other" or "failed" or "cancel" or "late-second"=>[Other,Last,First],
                _=>[Last,First]
            };
            bool discard=mode.Contains("discard");
            bool success=mode is "full" or "discard" or "other";
            var transfer=new Transfer(source,p=>{
                if(mode=="cancel" && p.Name==First.Main.Name && p.Phase=="receiving" ||
                   mode=="stop-last" && p.Phase=="removing") cancel.Cancel();
                if(mode=="switch-folder" && p.Phase=="removing") {
                    try { Directory.Move(dir,dir+"-old"); Directory.CreateDirectory(dir); }
                    catch(IOException) { cancel.Cancel(); }
                }
            });
            try {
                var result=await transfer.Batch(shots,dir,true,discard?TransferAction.Delete:TransferAction.Move,
                    mode=="other"?"lrv":"video",cancel.Token);
                check(success && source.Deletes==(mode=="other"?2:1) && source.Removed.Count==shots.Length*2 &&
                    (discard ? !Directory.EnumerateFiles(dir).Any() :
                    result.Values.SelectMany(x=>x).All(File.Exists) && source.VerifiedBeforeDelete),
                    "complete recording protected "+mode);
            }
            catch(Exception ex) when(!success && ex is IOException or InvalidDataException or OperationCanceledException) {
                if(mode=="late-second") {
                    check(ex is DeleteNotSent { InnerException: UnsafeRecording } && source.Deletes==1 &&
                        source.Removed.SetEquals(Other.Files),"changed second recording blocks second deletion");
                    continue;
                }
                check(source.Deletes==0 && source.Removed.Count==0 &&
                      (!mode.StartsWith("late-") || ex is DeleteNotSent { InnerException: UnsafeRecording }) &&
                      (!mode.EndsWith("-alias") || ex is UnsafeRecording) &&
                      (!mode.EndsWith("-only") || ex is IncompleteRecording) &&
                      (mode!="failed" || File.Exists(Path.Combine(dir,Other.Main.Name))),
                    "no delete for "+mode);
            }
        }
    }

    sealed class SplitCamera(string mode,string folder):ISource
    {
        public bool Alive=>true;
        public int Deletes;
        public bool VerifiedBeforeDelete;
        public HashSet<Media> Removed=[];
        static byte[] Data(Media m)=>Footer(Other.Files.Contains(m)?Other.Main.Path:First.Main.Path,
            (byte)((Last.Files.Contains(m)?2:0)+(m.Extension==".lrv"?1:0)));
        static Stamp Info(Media m)=>new(Data(m).Length,null,null);
        public Task<byte[]> ReadTail(Media file,Stamp stamp,CancellationToken token)
        {
            bool replaced = file==Last.Main && (mode is "late-main" or "late-discard" ||
                mode=="late-second" && Deletes>0) || file==Last.PairedLrv && mode=="late-proxy";
            return Task.FromResult(replaced ? Footer(Other.Main.Path,(byte)(file==Last.Main?2:3)) : Data(file));
        }
        public Task<Stamp?> Probe(Media m,CancellationToken token) =>
            Task.FromResult(Removed.Contains(m)?null:Info(m));
        public Task<HttpResponseMessage> Fetch(Media m,CancellationToken token)
        {
            if(mode=="failed" && m==First.Main) throw new InvalidDataException();
            return Task.FromResult(new HttpResponseMessage {Content=new ByteArrayContent(
                Data(mode=="wrong-content" && m==First.Main?Last.Main:m))});
        }
        public Task<HttpResponseMessage> Range(Media m,long start,CancellationToken token)=>throw new Exception();
        public Task<Dictionary<Media,Recording>> Inspect(Media[] removals,CancellationToken token)
        {
            var map=new Dictionary<Media,Recording>();
            foreach(var s in new[]{First,Last,Other}) {
                if(mode=="missing-first" && s==First) continue;
                foreach(var file in s.Files) {
                    if(mode=="missing-proxy" && file==First.PairedLrv) continue;
                    var first=s==Other ? Other.Main : First.Main;
                    int channel=(s==Last?2:0)+(file.Extension==".lrv"?1:0);
                    byte[] data=Footer(first.Path,(byte)channel);
                    if(s==Last && mode=="case-alias") data=Footer(first.Path.Replace(".mp4",".MP4"),(byte)channel);
                    if(s==Last && mode=="legacy-alias") data=Footer(first.Path.Replace("_028.","_00_028."),(byte)channel);
                    if(mode=="broken" && file==Last.Main) data[^1]^=1;
                    if(mode=="wrong-channel" && file==Last.Main) data[6]=0;
                    if(mode=="unknown" && file==Other.Main) data=[];
                    var stamp=mode=="stale" && file==First.Main?new Stamp(3,null,null):Info(file);
                    map.Add(file,Recording.Parse(file,stamp,data));
                }
            }
            return Task.FromResult(map);
        }
        public async Task Delete(Media[] files,Func<CancellationToken,Task> validate,CancellationToken ct)
        {
            try { await validate(ct); ct.ThrowIfCancellationRequested(); }
            catch(Exception ex) { throw new DeleteNotSent(ex); }
            if(Deletes++==0 && !mode.Contains("discard")) {
                var copies=mode=="other" ? First.Files.Concat(Last.Files).Concat(Other.Files) : new[]{First.Main,Last.Main};
                VerifiedBeforeDelete=copies.All(m=>File.ReadAllBytes(Path.Combine(folder,m.Name)).SequenceEqual(Data(m)));
            }
            // Simulator: deleting even ONE segment erases its entire recording.
            if(files.Contains(Last.Main) || files.Contains(First.Main)) {
                if(!files.ToHashSet().SetEquals(First.Files.Concat(Last.Files))) throw new Exception("incomplete group");
                Removed.UnionWith(First.Files.Concat(Last.Files));
            } else Removed.UnionWith(files);
        }
    }
}
