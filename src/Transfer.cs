using System.Security.Cryptography;
using System.Diagnostics;
using System.Net;

namespace LunaConnect;

internal sealed record ProgressInfo(string Phase, string Name, long Done, long Total, double Rate);
internal sealed class DeleteUnconfirmed(Exception? cause = null) : IOException("unconfirmed", cause);
internal sealed class DeleteNotSent(Exception cause) : IOException("not sent", cause);

internal enum TransferAction { Copy, Move, Delete }

internal sealed class ReadInterrupted(Exception cause) : IOException("Media read interrupted", cause);
internal sealed class MediaMissing : IOException { }

// Keep one private staging handle across a manual reconnection. Never open an
// existing .part by name, and never retain a move permit or a camera session.
internal sealed class PendingDownload : IDisposable
{
    (Media File, Stamp Stamp, string Folder, FileStream Stream)? pending;
    internal bool Available => pending.HasValue;
    internal string? Name => pending?.File.Name;
    internal bool Matches(Media file, string folder) => pending is { } item && item.File == file && item.Folder == folder;

    internal FileStream? Take(Media file, Stamp stamp, string folder)
    {
        if (pending is not { } item || file != item.File || folder != item.Folder) return null;
        if (stamp != item.Stamp) { Dispose(); return null; }
        pending = null;
        return item.Stream;
    }

    internal void Keep(Media file, Stamp stamp, string folder, FileStream stream)
    {
        Dispose();
        pending = (file, stamp, folder, stream);
    }

    public void Dispose()
    {
        if (pending is not { } item) return;
        pending = null;
        try { item.Stream.Dispose(); File.Delete(item.Stream.Name); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

internal sealed class Transfer(ISource camera, Action<ProgressInfo> notify, PendingDownload? pending = null)
{
    const int BufferSize = 512 * 1024;
    sealed record Copy(Media File, Stamp Stamp, string Target, FileStream Guard, byte[] Hash) : IDisposable
    {
        public void Dispose() => Guard.Dispose();
    }

    static bool Transient(Exception ex) => ex switch {
        HttpRequestException http => http.StatusCode is null or HttpStatusCode.RequestTimeout or
            HttpStatusCode.TooManyRequests or HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or
            HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout,
        IOException or OperationCanceledException or TimeoutException => true,
        _ => false
    };

    // Only read operations can enter this loop. Each pass gets at most three retries.
    async Task Retry(Media file, int attempt, Exception cause, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!camera.Alive || attempt >= 3) throw new ReadInterrupted(cause);
        notify(new("retrying", file.Name, 0, 0, 0));
        await Task.Delay(1000 << attempt, ct);
        if (!camera.Alive) throw new ReadInterrupted(cause);
    }

    async Task<Stamp> Probe(Media file, CancellationToken ct, bool initial = false)
    {
        for (int attempt = 0; ; attempt++) {
            try {
                if (await camera.Probe(file, ct) is { } stamp) return stamp;
                if (!initial || attempt != 0) throw new MediaMissing();
            }
            catch (MediaMissing) { throw; }
            catch (Exception ex) when (Transient(ex)) { await Retry(file, attempt, ex, ct); continue; }
            await Task.Delay(350, ct);
        }
    }

    async Task<(byte[] Hash, bool Resumed)> Receive(Media file, Stamp stamp, FileStream? output, CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var bytes = new byte[BufferSize];
        long total = output?.Length ?? 0;
        bool resumed = total != 0;
        if (output != null && resumed) {
            notify(new("verifying", file.Name, 0, stamp.Size, 0));
            output.Position = 0;
            int n;
            while ((n = await output.ReadAsync(bytes, ct)) != 0) hash.AppendData(bytes, 0, n);
            if (output.Position != total || total > stamp.Size) throw new InvalidDataException();
            if (total == stamp.Size) return (hash.GetHashAndReset(), true);
        }
        for (int attempt = 0; ; attempt++) {
            ct.ThrowIfCancellationRequested();
            // The verification pass must be independent. Without a strong validator
            // restart that pass from byte zero, even if the server supports ranges.
            if (total == stamp.Size || (output == null && stamp.Etag is not ['"', ..])) {
                hash.GetHashAndReset();
                total = 0;
                output?.SetLength(0);
            }
            bool remote = true;
            try {
                using var response = total == 0 ? await camera.Fetch(file, ct) : await camera.Range(file, total, ct);
                response.EnsureSuccessStatusCode();
                if (response.StatusCode == HttpStatusCode.OK) {
                    if (Stamp.From(response) != stamp) throw new InvalidDataException();
                    if (total != 0) {
                        // This camera ignored Range. Never append its complete response.
                        remote = false;
                        output?.SetLength(0);
                        total = 0;
                        hash.GetHashAndReset();
                        remote = true;
                    }
                } else if (total == 0 || Stamp.From(response, total) != stamp) throw new InvalidDataException();
                await using var input = await response.Content.ReadAsStreamAsync(ct);
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var clock = Stopwatch.StartNew();
                long start = total, last = -200;
                while (true) {
                    idle.CancelAfter(30000);
                    int n = await input.ReadAsync(bytes, idle.Token);
                    idle.CancelAfter(Timeout.Infinite);
                    if (n == 0) {
                        if (total != stamp.Size) throw new EndOfStreamException();
                        return (hash.GetHashAndReset(), resumed);
                    }
                    if (n > stamp.Size - total) throw new InvalidDataException();
                    remote = false;
                    if (output != null) await output.WriteAsync(bytes.AsMemory(0,n), ct);
                    hash.AppendData(bytes, 0, n);
                    total += n;
                    if (clock.ElapsedMilliseconds - last >= 150 || total == stamp.Size) {
                        last = clock.ElapsedMilliseconds;
                        notify(new(output == null ? "reread" : "receiving", file.Name, total, stamp.Size,
                            (total - start) / Math.Max(0.01, clock.Elapsed.TotalSeconds)));
                    }
                    remote = true;
                }
            }
            catch (Exception ex) when (remote && Transient(ex)) {
                if (total > 0) resumed = true;
                await Retry(file, attempt, ex, ct);
            }
        }
    }

    static string Destination(string folder, string name, int index) =>
        Path.Combine(folder, index == 0 ? name :
            $"{Path.GetFileNameWithoutExtension(name)} ({index}){Path.GetExtension(name)}");

    static string Commit(string temp, string folder, string name)
    {
        for (int index = 0; index < 10000; index++) {
            string dest = Destination(folder, name, index);
            try { File.Move(temp, dest, false); return dest; }
            catch (IOException) when (File.Exists(dest) || Directory.Exists(dest)) { }
        }
        throw new IOException();
    }

    static FileStream Lock(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
    }

    async Task<Copy?> Existing(Media file, Stamp stamp, string folder, bool strict, CancellationToken ct)
    {
        byte[]? original = null;
        string stem = Path.GetFileNameWithoutExtension(file.Name);
        foreach (var path in Directory.EnumerateFiles(folder, stem + "*" + Path.GetExtension(file.Name))) {
            ct.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (!name.Equals(file.Name, comparison)) {
                var suffix = Path.GetFileNameWithoutExtension(name);
                if (!suffix.StartsWith(stem + " (", comparison) || !suffix.EndsWith(')') ||
                    !int.TryParse(suffix.AsSpan(stem.Length + 2, suffix.Length - stem.Length - 3), out int index) ||
                    index is < 1 or > 9999 || !path.Equals(Destination(folder,file.Name,index),comparison)) continue;
            }
            var info = new FileInfo(path);
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length != stamp.Size) continue;
            var guard = Lock(path);
            bool keep = false;
            try {
                if (guard.Length != stamp.Size) continue;
                notify(new("verifying", file.Name, 0, stamp.Size, 0));
                var local = await SHA256.HashDataAsync(guard, ct);
                original ??= (await Receive(file, stamp, null, ct)).Hash;
                if (!local.SequenceEqual(original)) continue;
                if (strict && !(await Receive(file, stamp, null, ct)).Hash.SequenceEqual(original))
                    throw new InvalidDataException();
                keep = true;
                return new(file, stamp, path, guard, original);
            } finally { if (!keep) guard.Dispose(); }
        }
        return null;
    }

    async Task<Copy> Save(Media file, string folder, bool strict, CancellationToken ct)
    {
        if (!Media.Valid(file.Path)) throw new InvalidDataException();
        var stamp = await Probe(file, ct, initial:true);
        var existing = await Existing(file, stamp, folder, strict, ct);
        if (existing != null) {
            if (pending?.Matches(file, folder) == true) pending.Dispose();
            return existing;
        }
        var output = pending?.Take(file, stamp, folder);
        if (output == null) {
            output = new FileStream(Path.Combine(folder, $".luna-{Guid.NewGuid():N}.part"), FileMode.CreateNew,
                FileAccess.ReadWrite, FileShare.None, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        string temp = output.Name;
        bool own = true;
        try {
            var (expected, resumed) = await Receive(file, stamp, output, ct);
            output.Flush(true);
            if ((strict || resumed) && !(await Receive(file, stamp, null, ct)).Hash.SequenceEqual(expected))
                throw new InvalidDataException();
            ct.ThrowIfCancellationRequested();
            output.Dispose();
            string target = Commit(temp, folder, file.Name);
            own = false;
            // Keep each verified final file read-locked through deletion of the whole shot.
            var guard = Lock(target);
            try {
                notify(new("verifying", file.Name, 0, stamp.Size, 0));
                if (guard.Length != stamp.Size || !(await SHA256.HashDataAsync(guard, ct)).SequenceEqual(expected))
                    throw new InvalidDataException();
                return new(file, stamp, target, guard, expected);
            } catch { guard.Dispose(); throw; }
        }
        catch (Exception ex) when (pending != null && output.CanRead &&
            (ex is ReadInterrupted || (!camera.Alive && ex is OperationCanceledException or IOException or ObjectDisposedException))) {
            if (output.Length > 0) {
                pending.Keep(file, stamp, folder, output);
                own = false;
            }
            throw;
        }
        finally { if (own) { output.Dispose(); File.Delete(temp); } }
    }

    internal async Task<string[]> Run(Shot shot, string folder, bool strict, TransferAction action,
        string mode, CancellationToken ct)
    {
        if (action is not (TransferAction.Copy or TransferAction.Move)) throw new InvalidDataException();
        return (await Batch([shot],folder,strict,action,mode,ct))[shot];
    }

#if PRIVATE_MOVES
    internal Task Discard(Shot shot, CancellationToken ct) =>
        Batch([shot],"",false,TransferAction.Delete,"video",ct);
#endif

    // No camera deletion during staging. Every final path stays open until
    // all recordings are reconciled, including when segments span several rows.
    internal async Task<Dictionary<Shot,string[]>> Batch(Shot[] selection, string folder, bool strict,
        TransferAction action, string mode, CancellationToken ct, Action<Shot>? active=null,
        Action<Shot>? confirmed=null)
    {
        bool discard=action==TransferAction.Delete;
        bool move=action==TransferAction.Move;
        if (!discard && (!Path.IsPathFullyQualified(folder) || !Directory.Exists(folder)))
            throw new DirectoryNotFoundException();
        if (selection.Length==0 || (!discard && !move && action!=TransferAction.Copy))
            throw new InvalidDataException();
        var copies = new Dictionary<Media,Copy>();
        var stamps = new Dictionary<Media,Stamp>();
        var results = new Dictionary<Shot,string[]>();
        var requests = new Dictionary<Shot,Media[]>();
        try {
            foreach (var shot in selection) {
                active?.Invoke(shot);
                ct.ThrowIfCancellationRequested();
                Media[] files = discard ? [] : shot.ForTransfer(mode);
                var proxy = move ? shot.ProxyToDiscard(mode) : null;
                Media[] request = discard ? shot.ForDeletion() : proxy==null ? files : [..files,proxy];
                if (request.Length==0 || request.Any(f=>!Media.Valid(f.Path))) throw new InvalidDataException();
                requests.Add(shot,request);
                foreach (var file in request.Except(files))
                    stamps.Add(file,await Probe(file,ct,initial:true));
                foreach (var file in files) {
                    if (copies.ContainsKey(file)) throw new InvalidDataException();
                    var copy=await Save(file,folder,strict || move,ct);
                    copies.Add(file,copy);
                    stamps.Add(file,copy.Stamp);
                }
                results.Add(shot,files.Select(f=>copies[f].Target).ToArray());
            }
            if (action==TransferAction.Copy) {
                foreach (var (file,copy) in copies)
                    if (await Probe(file,ct)!=copy.Stamp || copy.Guard.Length!=copy.Stamp.Size)
                        throw new InvalidDataException();
                return results;
            }
            ct.ThrowIfCancellationRequested();
            notify(new("checkingGroups",selection[0].Main.Name,0,0,0));
            var catalogue=await camera.Inspect(stamps.Keys.ToArray(),ct);
            var groups=Recording.Plan(requests.Values.ToArray(),catalogue);
            foreach (var (file,stamp) in stamps)
                if (file.Video && catalogue[file].Stamp!=stamp) throw new InvalidDataException();
            foreach (var (file,copy) in copies) {
                if (!file.Video) continue;
                var expected=catalogue[file].TailHash;
                var tail=new byte[(int)Math.Min(copy.Stamp.Size,Recording.TailSize)];
                copy.Guard.Seek(-tail.Length,SeekOrigin.End);
                await copy.Guard.ReadExactlyAsync(tail,ct);
                if (!SHA256.HashData(tail).SequenceEqual(expected)) throw new UnsafeRecording();
            }

            foreach (var group in groups) {
                var members=selection.Where(s=>group.Contains(requests[s][0])).ToArray();
                var first=members[0];
                active?.Invoke(first);
                notify(new("removing",first.Main.Name,0,0,0));
                await RemoveAndCheck(group,ct,async token => {
                    // After any queued control probe, reopen every final path,
                    // including on Windows. The old handle alone is not proof
                    // that the selected folder still resolves to this copy.
                    foreach (var file in group) {
                        var stamp=discard ? await camera.Probe(file,token) : await Probe(file,token);
                        if (stamp!=stamps[file]) throw new InvalidDataException();
                        if (!copies.TryGetValue(file,out var copy)) continue;
                        await using var saved=Lock(copy.Target);
                        if (saved.Length!=copy.Stamp.Size ||
                            !(await SHA256.HashDataAsync(saved,token)).SequenceEqual(copy.Hash))
                            throw new InvalidDataException();
                    }
                    // Same name and length do not establish recording identity.
                    // Check each segment and proxy again after the local rereads.
                    foreach (var file in group.Where(m=>m.Video)) {
                        var tail=await camera.ReadTail(file,stamps[file],token);
                        if (!SHA256.HashData(tail).SequenceEqual(catalogue[file].TailHash))
                            throw new UnsafeRecording();
                    }
                });
                foreach (var member in members) confirmed?.Invoke(member);
            }
            return results;
        }
        finally { foreach (var copy in copies.Values) copy.Dispose(); }
    }

    async Task RemoveAndCheck(Media[] removals, CancellationToken ct, Func<CancellationToken,Task> validate)
    {
        ct.ThrowIfCancellationRequested();
        if (!camera.Alive) throw new IOException("Control connection lost before deletion");
        // After dispatch cancellation cannot retract a delete. Finish reconciliation, never retry it.
        try {
            // The command has its own 30 s deadline. Reserve the entire
            // reconciliation budget until after the acknowledgement.
            await camera.Delete(removals, validate, ct);
            using var finish = new CancellationTokenSource(TimeSpan.FromSeconds(50));
            foreach (var file in removals) {
                for (int attempt = 0; await camera.Probe(file, finish.Token) != null; attempt++) {
                    if (attempt >= 3) throw new DeleteUnconfirmed();
                    await Task.Delay(350, finish.Token);
                }
            }
        }
        catch (DeleteNotSent ex) {
            ct.ThrowIfCancellationRequested();
            if (ex.InnerException is InvalidDataException) throw new InvalidDataException("Media changed",ex);
            throw;
        }
        catch (Exception ex) { throw new DeleteUnconfirmed(ex); }
    }
}
