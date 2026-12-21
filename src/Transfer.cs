using System.Security.Cryptography;
using System.Diagnostics;
using System.Net;

namespace LunaConnect;

internal sealed record ProgressInfo(string Phase, string Name, long Done, long Total, double Rate);
internal sealed class DeleteUnconfirmed(Exception? cause = null) : IOException("unconfirmed", cause);

internal enum TransferAction { Copy, Move, Delete }

internal sealed class Transfer(ISource camera, Action<ProgressInfo> notify)
{
    const int BufferSize = 512 * 1024;
    sealed record Copy(Media File, Stamp Stamp, string Target, FileStream Guard, byte[] Hash) : IDisposable
    {
        public void Dispose() => Guard.Dispose();
    }

    async Task<byte[]> Receive(Media file, Stamp stamp, Stream? output, CancellationToken ct)
    {
        using var response = await camera.Fetch(file, ct);
        if (response.StatusCode != HttpStatusCode.OK || Stamp.From(response) != stamp) throw new InvalidDataException();
        await using var input = await response.Content.ReadAsStreamAsync(ct);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var clock = Stopwatch.StartNew();
        var bytes = new byte[BufferSize];
        long total = 0, last = -200;
        while (true)
        {
            idle.CancelAfter(30000);
            int read = await input.ReadAsync(bytes, idle.Token);
            if (read == 0) break;
            if (read > stamp.Size - total) throw new InvalidDataException();
            hash.AppendData(bytes, 0, read);
            if (output != null) await output.WriteAsync(bytes.AsMemory(0, read), ct);
            total += read;
            if (clock.ElapsedMilliseconds - last >= 150 || total == stamp.Size)
            {
                last = clock.ElapsedMilliseconds;
                notify(new(output == null ? "reread" : "receiving", file.Name, total, stamp.Size,
                    total / Math.Max(0.01, clock.Elapsed.TotalSeconds)));
            }
        }
        if (total != stamp.Size) throw new InvalidDataException();
        return hash.GetHashAndReset();
    }

    static string Commit(string temp, string folder, string name)
    {
        for (int index = 0; index < 10000; index++)
        {
            string dest = Path.Combine(folder, index == 0 ? name :
                $"{Path.GetFileNameWithoutExtension(name)} ({index}){Path.GetExtension(name)}");
            try { File.Move(temp, dest, false); return dest; }
            catch (IOException) when (File.Exists(dest) || Directory.Exists(dest)) { }
        }
        throw new IOException();
    }

    async Task<Copy> Save(Media file, string folder, bool strict, CancellationToken ct)
    {
        if (!Media.Valid(file.Path)) throw new InvalidDataException();
        var stamp = await camera.Probe(file, ct) ?? throw new InvalidDataException();
        string temp = Path.Combine(folder, $".luna-{Guid.NewGuid():N}.part");
        bool own = false;
        try
        {
            byte[] expected;
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                own = true;
                expected = await Receive(file, stamp, output, ct);
                output.Flush(true);
            }
            ct.ThrowIfCancellationRequested();
            string target = Commit(temp, folder, file.Name);
            own = false;
            // Keep the final file read-locked through deletion, including all of a clip's companions.
            var guard = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read,
                BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
            try
            {
                notify(new("verifying", file.Name, 0, stamp.Size, 0));
                if (guard.Length != stamp.Size || !(await SHA256.HashDataAsync(guard, ct)).SequenceEqual(expected))
                    throw new InvalidDataException();
                if (strict && !(await Receive(file, stamp, null, ct)).SequenceEqual(expected))
                    throw new InvalidDataException();
                return new(file, stamp, target, guard, expected);
            }
            catch { guard.Dispose(); throw; }
        }
        finally { if (own) File.Delete(temp); }
    }

    internal async Task<string[]> Run(Shot shot, string folder, bool strict, TransferAction action,
        string mode, CancellationToken ct)
    {
        if (!Path.IsPathFullyQualified(folder) || !Directory.Exists(folder)) throw new DirectoryNotFoundException();
        var files = shot.ForTransfer(mode);
        if (files.Length == 0 || action is not (TransferAction.Copy or TransferAction.Move)) throw new InvalidDataException();
        var proxy = action == TransferAction.Move ? shot.ProxyToDiscard(mode) : null;
        Stamp? proxyStamp = null;
        if (proxy != null)
            proxyStamp = await camera.Probe(proxy, ct) ?? throw new InvalidDataException();
        var copies = new List<Copy>();
        try
        {
            foreach (var file in files)
                copies.Add(await Save(file, folder, strict, ct));
            foreach (var copy in copies)
                if (await camera.Probe(copy.File, ct) != copy.Stamp || copy.Guard.Length != copy.Stamp.Size)
                    throw new InvalidDataException();

            var targets = copies.Select(c => c.Target).ToArray();
            if (action == TransferAction.Copy) return targets;
            // The MP4 stays locked. Check the associated preview without downloading it.
            if (proxy != null && await camera.Probe(proxy, ct) != proxyStamp)
                throw new InvalidDataException();
            Media[] removals = proxy == null ? files : [..files, proxy];
            notify(new("removing", shot.Main.Name, 0, 0, 0));
            // Unix readers cannot prevent unlink or replacement. Reopen each final name
            // after the Wi-Fi reread, and fail closed on a symlink or changed contents.
            if (!OperatingSystem.IsWindows()) {
                foreach (var copy in copies) {
                    var path = new FileInfo(copy.Target);
                    if (path.LinkTarget != null || path.Length != copy.Stamp.Size) throw new InvalidDataException();
                    await using var saved = path.OpenRead();
                    if (!(await SHA256.HashDataAsync(saved, ct)).SequenceEqual(copy.Hash))
                        throw new InvalidDataException();
                }
            }
            await RemoveAndCheck(removals,ct);
            return targets;
        }
        finally { foreach (var copy in copies) copy.Dispose(); }
    }

#if PRIVATE_MOVES
    internal async Task Discard(Shot shot, CancellationToken ct)
    {
        var files = shot.ForDeletion();
        var stamps = new Dictionary<Media,Stamp>();
        foreach (var file in files) {
            if (!Media.Valid(file.Path)) throw new InvalidDataException();
            stamps.Add(file,await camera.Probe(file,ct) ?? throw new InvalidDataException());
        }
        foreach (var file in files)
            if (await camera.Probe(file,ct) != stamps[file]) throw new InvalidDataException();
        notify(new("removing",shot.Main.Name,0,0,0));
        await RemoveAndCheck(files,ct);
    }
#endif

    async Task RemoveAndCheck(Media[] removals, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // After dispatch cancellation cannot retract a delete. Finish reconciliation, never retry it.
        try {
            using var finish = new CancellationTokenSource(TimeSpan.FromSeconds(50));
            await camera.Delete(removals, finish.Token);
            foreach (var file in removals) {
                for (int attempt = 0; await camera.Probe(file, finish.Token) != null; attempt++) {
                    if (attempt >= 3) throw new DeleteUnconfirmed();
                    await Task.Delay(350, finish.Token);
                }
            }
        }
        catch (Exception ex) { throw new DeleteUnconfirmed(ex); }
    }
}
