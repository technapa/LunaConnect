using System.Buffers.Binary;
using System.Text;
using System.Net.Sockets;

namespace LunaConnect;

// UCD2 control channel. The media bytes travel separately over HTTP.
internal static class Wire
{
    internal static uint Checksum(ReadOnlySpan<byte> bytes)
    {
        uint crc = uint.MaxValue;
        foreach (byte value in bytes)
        {
            crc ^= value;
            for (int i = 0; i < 32; i++)
                crc = (crc << 1) ^ ((crc & 0x80000000) == 0 ? 0u : 0x04c11db7u);
        }
        return crc;
    }

    internal static byte[] Packet(byte seq, ushort code = 0, ushort id = 0, byte[]? body = null)
    {
        using var buffer = new MemoryStream();
        using var w = new BinaryWriter(buffer);
        w.Write("UCD2"u8); w.Write((byte)1); w.Write((byte)12);
        w.Write((byte)(code == 0 ? 5 : 4)); w.Write(seq);
        w.Write(code == 0 ? 0 : 9 + (body?.Length ?? 0));
        if (code != 0)
        {
            w.Write(code); w.Write((byte)2); w.Write(id); w.Write(0x8000);
            if (body != null) w.Write(body);
        }
        w.Write(Checksum(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)));
        return buffer.ToArray();
    }

    internal static byte[] Page(int storage, int offset)
    {
        using var b = new MemoryStream();
        using var w = new BinaryWriter(b);
        w.Write((byte)8); w.Write((byte)2);
        if (offset > 0) { w.Write((byte)16); w.Write7BitEncodedInt(offset); }
        w.Write((byte)24); w.Write((byte)50);
        if (storage != 0) { w.Write((byte)32); w.Write((byte)storage); }
        return b.ToArray();
    }

    internal static byte[] DeleteBody(IEnumerable<string> paths)
    {
        using var buffer = new MemoryStream();
        using var w = new BinaryWriter(buffer);
        foreach (string path in paths)
        {
            if (!Media.Valid(path)) throw new InvalidDataException();
            w.Write((byte)10); w.Write(path);
        }
        if (buffer.Length == 0) throw new InvalidDataException();
        return buffer.ToArray();
    }

    internal static (List<string> Paths, int? Total) Decode(byte[] body, bool nested = false)
    {
        var paths = new List<string>();
        int? total = null;
        using var input = new MemoryStream(body);
        using var r = new BinaryReader(input, new UTF8Encoding(false, true));
        while (input.Position < input.Length)
        {
            int tag = r.Read7BitEncodedInt();
            if (tag < 8) throw new InvalidDataException();
            if (tag == 0x10 && !nested) total = r.Read7BitEncodedInt();
            else if ((tag & 7) == 2)
            {
                int n = r.Read7BitEncodedInt();
                if (n < 0 || n > input.Length - input.Position) throw new InvalidDataException();
                if ((tag == 10 || nested) && n <= 4096)
                {
                    var value = r.ReadBytes(n);
                    if (value is [(byte)'/', ..]) paths.Add(new UTF8Encoding(false, true).GetString(value));
                    else if (!nested)
                    {
                        var inner = Decode(value, true).Paths;
                        if (inner.Count != 1) throw new InvalidDataException();
                        paths.Add(inner[0]);
                    }
                }
                else input.Position += n;
            }
            else if ((tag & 7) == 0) r.Read7BitEncodedInt64();
            else if ((tag & 7) == 1) r.ReadUInt64();
            else if ((tag & 7) == 5) r.ReadUInt32();
            else throw new InvalidDataException();
        }
        return (paths, total);
    }
}

internal sealed class ControlLink(bool simulation, TimeSpan? interval = null, TimeSpan? probeTimeout = null) : IDisposable
{
    readonly TcpClient client = new(System.Net.Sockets.AddressFamily.InterNetwork) { NoDelay = true };
    readonly SemaphoreSlim mutex = new(1);
    readonly SemaphoreSlim writer = new(1);
    readonly CancellationTokenSource life = new();
    byte seq = 0x24;
    ushort request = 12;
    long lastHello, lastReply;
    Task<byte[]?>? incoming;
    int consecutiveMisses, missedProbes;
    internal volatile bool Transferring;
    internal int MissedProbes => Volatile.Read(ref missedProbes);
    internal string? Failure { get; private set; }
    internal long HelloAge => Age(Interlocked.Read(ref lastHello));
    internal long ReplyAge => Age(Interlocked.Read(ref lastReply));
    static long Age(long tick) => tick == 0 ? -1 : Environment.TickCount64 - tick;
    internal bool Alive => !life.IsCancellationRequested;
    internal async Task Open(string host, int port, CancellationToken token, System.Net.IPAddress? local = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(4000);
        if (local != null) client.Client.Bind(new System.Net.IPEndPoint(local,0));
        await client.ConnectAsync(host, port, timeout.Token);
        await Write(0, 0, null, timeout.Token);
        _ = Heartbeat();
    }

    // Serialize the sequence number and the complete frame, not the reply.
    // A type-5 hello has no request ID and needs no reader of its own.
    async Task Write(ushort code, ushort id, byte[]? body, CancellationToken ct, Action? beforeWrite = null,
        CancellationToken? wait = null)
    {
#if !PRIVATE_MOVES
        if (code==12) throw new NotSupportedException("Copy-only edition");
#endif
        await writer.WaitAsync(wait ?? ct).ConfigureAwait(false);
        try {
            var stream = client.GetStream();
            ct.ThrowIfCancellationRequested();
            beforeWrite?.Invoke();
            await stream.WriteAsync(Wire.Packet(seq++, code, id, body), ct).ConfigureAwait(false);
            if (code == 0) Interlocked.Exchange(ref lastHello,Environment.TickCount64);
        }
        finally { writer.Release(); }
    }

    async Task Heartbeat()
    {
        try
        {
            using var timer = new PeriodicTimer(interval ?? TimeSpan.FromSeconds(3));
            Task ping = Task.CompletedTask;
            while (await timer.WaitForNextTickAsync(life.Token).ConfigureAwait(false))
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(life.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                await Write(0, 0, null, timeout.Token).ConfigureAwait(false);
                // Never queue a backlog of probes behind a slow reply.
                if (ping.IsCompleted && mutex.CurrentCount != 0) ping = Ping();
            }
        }
        catch (Exception ex) { Fail("hello",ex); }
    }

    async Task Ping()
    {
        try {
            if (!await mutex.WaitAsync(0,life.Token).ConfigureAwait(false)) return;
            try {
                if (!await Probe(life.Token).ConfigureAwait(false) && !Transferring && consecutiveMisses >= 3)
                    Fail("idle-probes",new TimeoutException());
            }
            finally { mutex.Release(); }
        }
        catch (Exception ex) { Fail("probe",ex); }
    }

    // The reply deadline only limits the wait. The single TCP reader owns any
    // partial header/body until the frame is complete or the session ends.
    async Task<bool> Probe(CancellationToken wait)
    {
        ushort id = request++;
        using var send = CancellationTokenSource.CreateLinkedTokenSource(life.Token);
        send.CancelAfter(TimeSpan.FromSeconds(5));
        await Write(15,id,[],send.Token,wait.ThrowIfCancellationRequested,wait).ConfigureAwait(false);
        using var reply = CancellationTokenSource.CreateLinkedTokenSource(wait,life.Token);
        reply.CancelAfter(probeTimeout ?? TimeSpan.FromSeconds(30));
        try { await Response(15,id,reply.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (Alive && !wait.IsCancellationRequested && reply.IsCancellationRequested) {
            consecutiveMisses++;
            Interlocked.Increment(ref missedProbes);
            return false;
        }
        consecutiveMisses = 0;
        return true;
    }

    void Fail(string stage, Exception ex)
    {
        if (Alive) Failure = stage + "-" + ex.GetType().Name;
        Dispose();
    }

    // All requests share the same reader and writer, including recovery probes.
    internal async Task<byte[]> Exchange(ushort code, byte[] body, CancellationToken token, Action? beforeWrite = null,
        CancellationToken untilDispatch = default, Func<CancellationToken,Task>? ready = null,
        Func<CancellationToken,Task>? validate = null,
        Func<Func<byte[],Task<byte[]>>,CancellationToken,Task>? inventory = null)
    {
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(token, life.Token, untilDispatch);
        await mutex.WaitAsync(waiting.Token).ConfigureAwait(false);
        bool sending = false, validating = false;
        try
        {
            if (ready != null) await ready(waiting.Token).ConfigureAwait(false);
            if (code == 12 && consecutiveMisses != 0 && !await Probe(waiting.Token).ConfigureAwait(false))
                throw new ControlUnavailable();
            if (validate != null) {
                validating = true;
                await validate(waiting.Token).ConfigureAwait(false);
                validating = false;
            }
            if (inventory != null) {
                // The caller can only read index pages here. Re-entering Exchange
                // would deadlock and dropping the mutex would invalidate the check.
                async Task<byte[]> Page(byte[] requestBody) {
                    if (ready != null) await ready(waiting.Token).ConfigureAwait(false);
                    using var limit=CancellationTokenSource.CreateLinkedTokenSource(waiting.Token);
                    limit.CancelAfter(TimeSpan.FromSeconds(10));
                    var pageId=request++;
                    try {
                        await Write(13,pageId,requestBody,limit.Token).ConfigureAwait(false);
                        return await Response(13,pageId,limit.Token).ConfigureAwait(false);
                    }
                    catch (CameraRefusal) { throw; }
                    catch (Exception ex) { Fail("inventory",ex); throw; }
                }
                validating=true;
                await inventory(Page,waiting.Token).ConfigureAwait(false);
                validating=false;
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token, life.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(code == 12 ? 30 : 10));
            waiting.CancelAfter(TimeSpan.FromSeconds(5));
            var ct = timeout.Token;
            ushort id = request++;
            await Write(code, id, body, ct, () => {
                waiting.Token.ThrowIfCancellationRequested();
                beforeWrite?.Invoke();
                sending = true;
            }, waiting.Token).ConfigureAwait(false);
            return await Response(code,id,ct).ConfigureAwait(false);
        }
        catch (Exception) when (validating) { throw; }
        catch (ControlUnavailable) { throw; }
        catch (CameraRefusal) { throw; }
        catch (OperationCanceledException) when (!sending && untilDispatch.IsCancellationRequested) { throw; }
        catch (Exception ex) { Fail("command-" + code,ex); throw; }
        finally { mutex.Release(); }
    }

    async Task<byte[]> Response(ushort code, ushort id, CancellationToken ct)
    {
        while (true) {
            ct.ThrowIfCancellationRequested();
            incoming ??= ReadFrame();
            var raw = await incoming.WaitAsync(ct).ConfigureAwait(false) ?? throw new EndOfStreamException();
            incoming = null;
            // A delayed reply, even a refusal, belongs only to its original request.
            if (BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(3)) != id) continue;
            ushort status = BinaryPrimitives.ReadUInt16LittleEndian(raw);
            if (status != 200 && !(simulation && status == code)) throw new CameraRefusal(status);
            Interlocked.Exchange(ref lastReply,Environment.TickCount64);
            return raw[9..^4];
        }
    }

    async Task<byte[]?> ReadFrame()
    {
        try {
            var stream = client.GetStream();
            var ct = life.Token;
            var head = new byte[12];
            while (true)
            {
                await stream.ReadExactlyAsync(head, ct).ConfigureAwait(false);
                if (!head.AsSpan(0,4).SequenceEqual("UCD2"u8)) throw new InvalidDataException();
                int n = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8));
                if (n is < 0 or > 8388608) throw new InvalidDataException();
                byte[] raw = new byte[n + 4];
                await stream.ReadExactlyAsync(raw, ct).ConfigureAwait(false);
                if (head[6] != 4 || n < 9) continue;
                ushort status = BinaryPrimitives.ReadUInt16LittleEndian(raw);
                if (status >= 8192) continue;
                if (!simulation)
                {
                    byte[] message = new byte[12 + n];
                    head.CopyTo(message, 0);
                    raw.AsSpan(0, n).CopyTo(message.AsSpan(12));
                    if (Wire.Checksum(message) != BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(n)))
                        throw new InvalidDataException();
                }
                return raw;
            }
        }
        // The last waiter may already have timed out when the socket closes.
        catch (Exception ex) { Fail("read",ex); return null; }
    }

    public void Dispose()
    {
        life.Cancel();
        client.Dispose();
    }
}

internal sealed class CameraRefusal(int status) : IOException($"UCD2 {status}");
internal sealed class ControlUnavailable : IOException { }
