using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using LunaConnect;

internal static class ControlChecks
{
    // Real production timers. Leave the first probe unanswered for the entire download.
    internal static async Task SilentControl(string root, Action<bool,string> check, bool move)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(85));
        var ct = limit.Token;
        using var control = new TcpListener(IPAddress.Loopback,0);
        using var media = new TcpListener(IPAddress.Loopback,0);
        control.Start();
        media.Start();
        using var camera = new Camera(true,((IPEndPoint)control.LocalEndpoint).Port,((IPEndPoint)media.LocalEndpoint).Port);
        await camera.Connect(ct);
        camera.Transferring = true;
        using var peer = await control.AcceptTcpClientAsync(ct);
        var bytes = new byte[38*65536];
        new Random(143).NextBytes(bytes);
        const string clipPath="/DCIM/Camera01/clip.mp4";
        var footer=RecordingChecks.Footer(clipPath,0);
        footer.CopyTo(bytes,bytes.Length-footer.Length);
        bool removed = false;
        var commands = Task.Run(async () => {
            if (!move) return;
            var stream = peer.GetStream();
            var first = await Command(stream,ct);
            var second = await Command(stream,ct);
            var list = await Command(stream,ct);
            if (list[12]!=13) throw new Exception("Missing catalogue refresh");
            byte[] catalogue=[..Wire.DeleteBody([clipPath]),16,1];
            await stream.WriteAsync(Answer(list,200,catalogue),ct);
            var proof = await Command(stream,ct);
            if (first[12]!=15 || second[12]!=15 || proof[12]!=15 || camera.MissedProbes!=2)
                throw new Exception("Expected two missed probes before recovery");
            await stream.WriteAsync(Answer(first).Concat(Answer(second)).Concat(Answer(proof)).ToArray(),ct);
            var recheck=await Command(stream,ct);
            if (recheck[12]!=13) throw new Exception("Missing final catalogue check");
            await stream.WriteAsync(Answer(recheck,200,catalogue),ct);
            var delete = await Command(stream,ct);
            if (delete[12]!=12) throw new Exception("Expected a single deletion");
            Volatile.Write(ref removed,true);
            await Reply(stream,delete,ct);
        },ct);
        var server = Task.Run(async () => {
            bool slow = true;
            long tail = bytes.Length-Recording.TailSize;
            long[] requests = move ? [0,-1,-1,0,tail,0,tail,0] : [0,-1,-1,0];
            foreach (long start in requests) {
                bool probe=start==0;
                using var client = await media.AcceptTcpClientAsync(ct);
                var stream = client.GetStream();
                using var lines = new StreamReader(stream);
                string range = "";
                while (await lines.ReadLineAsync(ct) is {Length:>0} line)
                    if (line.StartsWith("Range: ",StringComparison.OrdinalIgnoreCase)) range=line[7..];
                if (range!=(probe?"bytes=0-0":start>0?$"bytes={start}-":"")) throw new Exception("Unexpected HTTP retry");
                if (start>0) {
                    await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 206 Partial Content\r\nContent-Range: bytes {start}-{bytes.Length-1}/{bytes.Length}\r\nConnection: close\r\nContent-Length: {bytes.Length-start}\r\n\r\n"),ct);
                    await stream.WriteAsync(bytes.AsMemory((int)start),ct);
                    continue;
                }
                if (Volatile.Read(ref removed)) {
                    await stream.WriteAsync("HTTP/1.1 404 Not Found\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8.ToArray(),ct);
                    continue;
                }
                string status = probe ? $"206 Partial Content\r\nContent-Range: bytes 0-0/{bytes.Length}" : "200 OK";
                await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 {status}\r\nConnection: close\r\nContent-Length: {(probe?1:bytes.Length)}\r\n\r\n"),ct);
                if (probe) await stream.WriteAsync(bytes.AsMemory(0,1),ct);
                else if (slow) {
                    for (int i=0;i<bytes.Length;i+=65536) {
                        await Task.Delay(1000,ct);
                        await stream.WriteAsync(bytes.AsMemory(i,65536),ct);
                    }
                    slow=false;
                } else await stream.WriteAsync(bytes,ct);
            }
        },ct);
        var shot = new Shot([new Media("/DCIM/Camera01/clip.mp4")]);
        var result = await new Transfer(camera,_=>{}).Run(shot,root,true,move?TransferAction.Move:TransferAction.Copy,"video",ct);
        await Task.WhenAll(server,commands);
        check(camera.Alive && camera.MissedProbes==(move?2:1) && camera.HelloAge is >=0 and <5000 &&
            removed==move && File.ReadAllBytes(result.Single()).SequenceEqual(bytes),
            move ? "verified move after two real probe timeouts, two late replies and fresh proof" :
                "38 seconds of media with silent control, independent reread and verified copy");
    }

    static async Task<byte[]> Frame(NetworkStream stream, CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        byte[] head = new byte[12];
        await stream.ReadExactlyAsync(head, limit.Token);
        int size = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8));
        if (size is < 0 or > 2048) throw new InvalidDataException();
        byte[] frame = new byte[size + 16];
        head.CopyTo(frame, 0);
        await stream.ReadExactlyAsync(frame.AsMemory(12), limit.Token);
        if (!frame.AsSpan(0,4).SequenceEqual("UCD2"u8) ||
            Wire.Checksum(frame.AsSpan(0, size+12)) != BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(size+12)))
            throw new InvalidDataException("Interleaved control frames");
        return frame;
    }

    static byte[] Answer(byte[] request, ushort status=200,byte[]? body=null)
    {
        var response = Wire.Packet(request[7], status, BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(15)),body);
        response[14] = 3;
        BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(response.Length-4), Wire.Checksum(response.AsSpan(0,response.Length-4)));
        return response;
    }
    static async Task Reply(NetworkStream stream, byte[] request, CancellationToken token) =>
        await stream.WriteAsync(Answer(request), token);

    internal static async Task Run(Action<bool,string> check)
    {
        var window = new NetworkWindow();
        check(window.Retain(null,true,100) && window.Retain(null,true,1900) && window.Retain(true,true,1950) &&
            window.Retain(null,true,5000) && !window.Retain(null,true,8000),
            "brief unknown profile tolerated, recovered profile resets deadline, prolonged loss closes");
        check(!new NetworkWindow().Retain(false,true,1) && !new NetworkWindow().Retain(null,false,1),
            "changed adapter/profile or idle session gets no grace");
        int observations = 0;
        using (var probe = new Camera(true,valid:()=>++observations==1 ? null : true)) {
            var waiting = probe.WaitForNetwork(default);
            check(!waiting.IsCompleted, "no new read while profile is unknown");
            await waiting;
            check(observations==2 && probe.Alive,"same profile recovered without closing the control link");
        }
        using (var probe = new Camera(true,valid:()=>null)) {
            using var cancel = new CancellationTokenSource();
            var waiting = probe.WaitForNetwork(cancel.Token);
            cancel.Cancel();
            try { await waiting; throw new Exception("wait ignored cancellation"); }
            catch(OperationCanceledException) { check(probe.Alive,"cancel network wait promptly"); }
            try { probe.RequireNetwork(); throw new Exception("unknown network accepted"); }
            catch(IOException) { check(!probe.Alive,"unknown network cannot authorize commands"); }
        }
#if WINDOWS
        foreach (bool supported in new[]{true,false}) {
            var platform = new FakeSystem(supported);
            var batch = new TransferActivity(platform.Adapter, platform);
            try { using (batch) throw new OperationCanceledException(); }
            catch (OperationCanceledException) { }
            batch.Dispose();
            check(platform.Calls.SequenceEqual(supported ?
                ["80000001","open","on","off","close","80000000"] :
                ["80000001","open","on","close","80000000"]),
                "release per-batch power and WLAN requests on cancellation, driver support="+supported);
        }
#endif
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(22));
        var ct = deadline.Token;
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        using var link = new ControlLink(false);
        await link.Open("127.0.0.1", ((IPEndPoint)server.LocalEndpoint).Port, ct);
        using var peer = await server.AcceptTcpClientAsync(ct);
        var stream = peer.GetStream();
        var initial = await Frame(stream,ct);
        var hello = await Frame(stream,ct);
        var ping = await Frame(stream,ct);
        check(initial[6]==5 && hello[6]==5 && ping[6]==4 && ping[12]==15, "control connection negotiated");
        var delayed = await Frame(stream,ct);
        check(delayed[6]==5 && delayed[7]==unchecked((byte)(ping[7]+1)), "hello during delayed heartbeat response");
        var removal = link.Exchange(12, [], ct);
        await Reply(stream,ping,ct);
        var command = await Frame(stream,ct);
        check(command[6]==4 && command[12]==12, "one command after delayed heartbeat");
        var duringDelete = await Frame(stream,ct);
        check(duringDelete[6]==5 && duringDelete[7]==unchecked((byte)(command[7]+1)),
            "hello during slow command without duplicate delete or competing request");
        await Reply(stream,command,ct);
        await removal;
        check(link.Alive, "control channel still usable after delayed replies");
        link.Dispose();
        check(await stream.ReadAsync(new byte[1],ct)==0, "heartbeat stops on disconnect");
        await RefuseQueuedDelete(check, false);
        await RefuseQueuedDelete(check, true);
        foreach (var mode in new[]{"header","body","stale","cancel","corrupt","lost-ack","changed"})
            await Recovery(check,mode);
        await SustainedSilence(check);
        await LongSession(check);
    }

    static async Task<byte[]> Command(NetworkStream stream,CancellationToken ct)
    {
        while (true) {
            var frame = await Frame(stream,ct);
            if (frame[6]!=5) return frame;
        }
    }

    static async Task Recovery(Action<bool,string> check,string mode)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        using var stop = new CancellationTokenSource();
        var ct = limit.Token;
        using var server = new TcpListener(IPAddress.Loopback,0);
        server.Start();
        using var link = new ControlLink(false,TimeSpan.FromMilliseconds(50),TimeSpan.FromMilliseconds(350)) { Transferring=true };
        await link.Open("127.0.0.1",((IPEndPoint)server.LocalEndpoint).Port,ct);
        using var peer = await server.AcceptTcpClientAsync(ct);
        var stream = peer.GetStream();
        var old = await Command(stream,ct);
        var late = Answer(old,(ushort)(mode=="body" ? 403 : 200));
        int split = mode=="body" ? 18 : 7;
        await stream.WriteAsync(late.AsMemory(0,split),ct);
        int writes = 0, checks = 0;
        var removal = link.Exchange(12,[],ct,()=>writes++,stop.Token,validate: _ => {
            checks++;
            if(mode=="changed") throw new InvalidDataException();
            return Task.CompletedTask;
        });
        var fresh = await Command(stream,ct);
        if (fresh[12]!=15 || fresh[15]==old[15] || link.MissedProbes!=1 || writes!=0 || checks!=0)
            throw new Exception("Recovery did not require a new probe");
        var answer = Answer(fresh);
        if(mode=="corrupt") answer[^1]^=1;
        if(mode=="cancel") stop.Cancel();
        if(mode!="cancel") await stream.WriteAsync(mode=="stale" ? late[split..] : late[split..].Concat(answer).ToArray(),ct);
        if(mode is "header" or "body" or "lost-ack") {
            var delete = await Command(stream,ct);
            if(delete[12]!=12 || writes!=1 || checks!=1) throw new Exception("Bad delete dispatch");
            if(mode=="lost-ack") peer.Client.Shutdown(SocketShutdown.Send);
            else await Reply(stream,delete,ct);
        }
        try {
            await removal;
            check(mode is "header" or "body" && link.Alive && writes==1,"late partial "+mode+" followed by fresh proof and one delete");
        }
        catch(ControlUnavailable) when(mode=="stale") { check(writes==0 && checks==0 && link.Alive,"late reply alone never authorizes delete"); }
        catch(InvalidDataException) when(mode=="changed") { check(writes==0 && checks==1 && link.Alive,"revalidate files after recovery before delete"); }
        catch(OperationCanceledException) when(mode=="cancel") { check(writes==0 && checks==0 && link.Alive,"stop during proof sends no delete"); }
        catch(Exception ex) when(ex is IOException or OperationCanceledException) {
            check(!link.Alive && (mode=="corrupt" && writes==0 || mode=="lost-ack" && writes==1),
                "broken control fails closed, no replay "+mode);
        }
    }

    static async Task SustainedSilence(Action<bool,string> check)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        var ct = limit.Token;
        using var server = new TcpListener(IPAddress.Loopback,0);
        server.Start();
        using var link = new ControlLink(false,TimeSpan.FromMilliseconds(30),TimeSpan.FromMilliseconds(110)) { Transferring=true };
        await link.Open("127.0.0.1",((IPEndPoint)server.LocalEndpoint).Port,ct);
        using var peer = await server.AcceptTcpClientAsync(ct);
        var stream = peer.GetStream();
        while (link.MissedProbes<4) await Frame(stream,ct);
        check(link.Alive && link.ReplyAge==-1,"four missed probes during transfer leave media session open");
        await Reply(stream,await Command(stream,ct),ct);
        while (link.ReplyAge<0) await Task.Delay(10,ct);
        link.Transferring=false;
        while(link.Alive) await Task.Delay(10,ct);
        check(link.MissedProbes==7 && link.Failure=="idle-probes-TimeoutException","fresh reply resets idle limit to three");
    }

    // Accelerate the timer only. Keep real TCP reads, sequence numbers and checksums.
    static async Task LongSession(Action<bool,string> check)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(18));
        var ct = limit.Token;
        using var server = new TcpListener(IPAddress.Loopback,0);
        server.Start();
        using var link = new ControlLink(false,TimeSpan.FromMilliseconds(15));
        await link.Open("127.0.0.1", ((IPEndPoint)server.LocalEndpoint).Port,ct);
        using var peer = await server.AcceptTcpClientAsync(ct);
        var stream = peer.GetStream();
        byte next = 0x24;
        int wraps=0, probes=0, greetings=0;
        while (probes<200) {
            var frame = await Frame(stream,ct);
            if (frame[7]!=next) throw new Exception("inconsistent sequence number");
            next=unchecked((byte)(next+1));
            if(next==0) wraps++;
            if(frame[6]==5) { greetings++; continue; }
            if(frame[6]!=4 || frame[12]!=15) throw new Exception("unexpected control command");
            probes++;
            await Reply(stream,frame,ct);
        }
        check(greetings>=201 && wraps>=1 && link.Alive && link.Failure==null &&
            link.HelloAge>=0 && link.ReplyAge>=0,"200 accelerated control cycles across sequence wrap");
    }

    static async Task RefuseQueuedDelete(Action<bool,string> check, bool cancel)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var job = new CancellationTokenSource();
        var ct = limit.Token;
        using var server = new TcpListener(IPAddress.Loopback,0);
        server.Start();
        bool matches = true;
        using var camera = new Camera(true,((IPEndPoint)server.LocalEndpoint).Port,valid:()=>matches);
        await camera.Connect(ct);
        using var peer = await server.AcceptTcpClientAsync(ct);
        var stream = peer.GetStream();
        await Frame(stream,ct);
        await Frame(stream,ct);
        var ping = await Frame(stream,ct);
        if (ping[12]!=15) throw new Exception("expected control probe");
        var operation = camera.Delete([new Media("/DCIM/Camera01/clip.mp4")],_=>Task.CompletedTask,job.Token);
        if (cancel) {
            job.Cancel();
            await Task.WhenAny(operation,Task.Delay(1000,ct));
            check(operation.IsCompleted && camera.Alive,"stop before dispatch does not wait for or drop control");
        } else matches = false;
        await Reply(stream,ping,ct);
        try { await operation; throw new Exception("stale removal sent"); }
        catch (DeleteNotSent ex) {
            check(camera.Alive==cancel, "only a changed network invalidates the session");
            // Closing with the ping reply still unread can reset the peer on Windows.
            if (cancel) while (camera.ReplyAge<0) await Task.Delay(10,ct);
            camera.Dispose();
            check((cancel ? ex.InnerException is OperationCanceledException : ex.InnerException is IOException) &&
                await stream.ReadAsync(new byte[1],ct)==0,
                "no command after "+(cancel?"stop":"network change")+" during pending probe");
        }
    }

#if WINDOWS
    sealed class FakeSystem(bool supported) : TransferActivity.ISystem
    {
        internal readonly Guid Adapter = Guid.NewGuid();
        internal readonly List<string> Calls = [];
        public uint ExecutionState(uint flags) { Calls.Add(flags.ToString("X8")); return 0x80000000; }
        public IntPtr Open() { Calls.Add("open"); return (IntPtr)1; }
        public bool Streaming(IntPtr handle,Guid adapter,bool enable)
        {
            if (adapter!=Adapter || handle!=(IntPtr)1) throw new Exception("wrong adapter");
            Calls.Add(enable?"on":"off");
            return supported;
        }
        public void Close(IntPtr handle) => Calls.Add("close");
    }
#endif
}
