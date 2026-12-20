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

internal sealed class ControlLink(bool simulation) : IDisposable
{
    readonly TcpClient client = new(System.Net.Sockets.AddressFamily.InterNetwork) { NoDelay = true };
    readonly SemaphoreSlim mutex = new(1);
    readonly CancellationTokenSource life = new();
    byte seq = 0x24;
    ushort request = 12;
    internal bool Alive => !life.IsCancellationRequested;
    internal async Task Open(string host, int port, CancellationToken token, System.Net.IPAddress? local = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(4000);
        if (local != null) client.Client.Bind(new System.Net.IPEndPoint(local,0));
        await client.ConnectAsync(host, port, timeout.Token);
        await client.GetStream().WriteAsync(Wire.Packet(seq++), timeout.Token);
        _ = Heartbeat();
    }

    async Task Heartbeat()
    {
        try
        {
            while (Alive)
            {
                await Task.Delay(3000, life.Token);
                await Exchange(15, [], life.Token, hello: true);
            }
        }
        catch { Dispose(); }
    }

    // One outstanding request. A broken or timed-out frame ends the session.
    internal async Task<byte[]> Exchange(ushort code, byte[] body, CancellationToken token, bool hello = false)
    {
        await mutex.WaitAsync(token);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token, life.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(hello || code == 12 ? 30 : 10));
            var ct = timeout.Token;
            var stream = client.GetStream();
            if (hello) await stream.WriteAsync(Wire.Packet(seq++), ct);
            ushort id = request++;
            await stream.WriteAsync(Wire.Packet(seq++, code, id, body), ct);
            var head = new byte[12];
            while (true)
            {
                await stream.ReadExactlyAsync(head, ct);
                if (!head.AsSpan(0,4).SequenceEqual("UCD2"u8)) throw new InvalidDataException();
                int n = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8));
                if (n is < 0 or > 8388608) throw new InvalidDataException();
                byte[] raw = new byte[n + 4];
                await stream.ReadExactlyAsync(raw, ct);
                if (head[6] != 4 || n < 9 || BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(3)) != id) continue;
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
                if (status != 200 && !(simulation && status == code)) throw new CameraRefusal(status);
                return raw[9..n];
            }
        }
        catch (CameraRefusal) { throw; }
        catch { Dispose(); throw; }
        finally { mutex.Release(); }
    }

    public void Dispose()
    {
        life.Cancel();
        client.Dispose();
    }
}

internal sealed class CameraRefusal(int status) : IOException($"UCD2 {status}");
