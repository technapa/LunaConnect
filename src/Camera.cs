using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace LunaConnect;

internal sealed record Media(string Path)
{
    internal string Name => System.IO.Path.GetFileName(Path);
    internal bool Sd => !Path.StartsWith("/storage_internal/", StringComparison.Ordinal);
    internal string Extension => System.IO.Path.GetExtension(Path).ToLowerInvariant();
    internal bool Video => Extension is ".mov" or ".mp4" or ".lrv" or ".insv";
    internal DateTime? Captured
    {
        get {
            var value = Regex.Match(Name, @"(?:^|_)([0-9]{8}_[0-9]{6})(?=_|\.)").Groups[1].Value;
            return DateTime.TryParseExact(value,"yyyyMMdd_HHmmss",System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,out var time) ? time : null;
        }
    }
    internal string Key
    {
        get
        {
            string stem = System.IO.Path.GetFileNameWithoutExtension(Name);
            // Old Luna names have a stream number between the timestamp and clip index.
            stem = Regex.Replace(stem, @"^(?:VID|LRV)_(\d{8}_\d{6})_\d{2}_(\d+)$", "VID_$1_$2", RegexOptions.IgnoreCase);
            stem = Regex.Replace(stem, @"^LRV_", "VID_", RegexOptions.IgnoreCase);
            return System.IO.Path.GetDirectoryName(Path) + "/" + stem;
        }
    }

    internal static bool Valid(string path) => path.Length < 300 &&
        Regex.IsMatch(path, @"\A/(?:storage_internal/|sdcard/)?DCIM/Camera[0-9]{1,4}/[A-Za-z0-9_][A-Za-z0-9_. -]{0,180}\.(?i:mp4|mov|lrv|jpg|jpeg|heic|png|dng|insp|insv|webp|wav|aac|srt)\z",
            RegexOptions.CultureInvariant) &&
        !Regex.IsMatch(System.IO.Path.GetFileName(path), @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\.", RegexOptions.IgnoreCase);
}

internal sealed record Shot(Media[] Files)
{
    internal Media Main => Files[0];
    internal Media Preview => Main.Video ? Files.FirstOrDefault(x => x.Extension == ".lrv") ?? Main
        : Files.FirstOrDefault(x => x.Extension is ".jpg" or ".jpeg") ?? Main;
    // Preview selection is independent of which originals may be transferred.
    internal Media[] ForTransfer(string mode)
    {
        if (mode is not ("video" or "lrv" or "all")) throw new InvalidDataException();
        if (mode == "all") return Files;
        if (Main.Extension == ".lrv") return mode == "lrv" ? Files.Where(f => f.Extension == ".lrv").ToArray() : [];
        if (!Main.Video) return Files.Where(f => mode == "lrv" || f.Extension != ".lrv").ToArray();
        return Files.Where(f => f == Main || mode == "lrv" && f.Extension == ".lrv").ToArray();
    }

    // Only an unambiguous proxy from this camera listing may be removed without a local copy.
    internal Media? ProxyToDiscard(string mode)
    {
        return mode == "video" && Main.Extension == ".mp4" ? PairedLrv : null;
    }

    internal Media? PairedLrv => Main.Video && Main.Extension != ".lrv" &&
        Files.Where(f => f.Extension == ".lrv").ToArray() is [var proxy] &&
        StringComparer.OrdinalIgnoreCase.Equals(proxy.Key, Main.Key) ? proxy : null;

    // Deletion is independent of the import policy. Other sidecars remain on the camera.
    internal Media[] ForDeletion()
    {
        return PairedLrv is { } lrv ? [Main, lrv] : [Main];
    }

    // Never hide a second main clip behind the first one's checkbox.
    static IEnumerable<Shot> Pair(IGrouping<string,Media> group)
    {
        var entries = group.OrderBy(x => x.Extension switch {
            ".lrv" => 5, ".wav" or ".aac" or ".srt" => 4, ".dng" => 2, _ => 1 }).ToArray();
        if (entries.Count(x => x.Video && x.Extension != ".lrv") > 1 ||
            entries.Count(x => x.Extension is ".jpg" or ".jpeg" or ".png" or ".heic" or ".webp") > 1)
            return entries.Select(f => new Shot([f]));
        return [new Shot(entries)];
    }
    internal static Shot[] Group(IEnumerable<string> paths) => paths.Where(Media.Valid)
        .Distinct(StringComparer.Ordinal).Select(p => new Media(p)).GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
        .SelectMany(Pair)
        .OrderByDescending(x => Regex.Match(x.Main.Name, @"\d{8}_\d{6}").Value).ThenBy(x => x.Main.Name).ToArray();
}

internal record Stamp(long Size, string? Etag, DateTimeOffset? Modified)
{
    internal static Stamp From(HttpResponseMessage r, long? resume = null)
    {
        var h = r.Content.Headers;
        if (h.ContentEncoding.Any(e => e != "identity") || h.ContentType?.MediaType?.StartsWith("text/") == true)
            throw new InvalidDataException();
        long? length = r.StatusCode switch {
            HttpStatusCode.OK when resume == null && h.ContentRange == null => h.ContentLength,
            HttpStatusCode.PartialContent when resume == null && h.ContentRange is { From: 0, To: 0, Unit:"bytes" } &&
                h.ContentLength == 1 => h.ContentRange.Length,
            HttpStatusCode.PartialContent when resume is > 0 &&
                h.ContentRange is { Unit:"bytes", Length: long size } range &&
                range.From == resume && range.To == size - 1 && size > resume &&
                h.ContentLength == size - resume => size,
            _ => null
        };
        if (length is not > 0) throw new InvalidDataException();
        return new Stamp(length.Value, r.Headers.ETag?.ToString(), h.LastModified);
    }
}

internal interface ISource
{
    bool Alive { get; }
    Task<Stamp?> Probe(Media file, CancellationToken token);
    Task<HttpResponseMessage> Fetch(Media file, CancellationToken token);
    Task<HttpResponseMessage> Range(Media file, long start, CancellationToken token);
    Task<byte[]> ReadTail(Media file, Stamp stamp, CancellationToken token);
    Task<Dictionary<Media,Recording>> Inspect(Media[] removals, CancellationToken token);
    Task Delete(Media[] files, Func<CancellationToken,Task> validate, CancellationToken untilDispatch);
}

// null means the OS temporarily cannot identify the profile on an otherwise
// unchanged adapter. It never gives permission to start a request.
internal sealed class NetworkWindow
{
    long? missingSince;
    internal bool Retain(bool? matches, bool transferring, long now)
    {
        if (matches == true) { missingSince = null; return true; }
        if (matches == false || !transferring) return false;
        missingSince ??= now;
        return now - missingSince < 3000;
    }
}

internal sealed class Camera(bool mock = false, int controlPort = 6666, int mediaPort = 18080, bool legacyMock = false,
    IPAddress? local = null, Func<bool?>? valid = null) : ISource, IDisposable
{
    internal readonly NetworkWindow Network = new();
    internal string? NetworkFailure { get; private set; }
    internal string? LinkFailure => link.Failure;
    internal long HelloAge => link.HelloAge;
    internal long ReplyAge => link.ReplyAge;
    internal int MissedProbes => link.MissedProbes;
    internal bool Transferring { set => link.Transferring = value; }
    readonly ControlLink link = new(mock && legacyMock);
    readonly HttpClient http = new(new SocketsHttpHandler {
        ConnectCallback = local == null ? null : async (context, token) => {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try {
                socket.Bind(new IPEndPoint(local!, 0));
                await socket.ConnectAsync(IPAddress.Parse(context.DnsEndPoint.Host), context.DnsEndPoint.Port, token);
                return new NetworkStream(socket, ownsSocket:true);
            } catch { socket.Dispose(); throw; }
        },
        AllowAutoRedirect = false, UseProxy = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(5),
        MaxConnectionsPerServer = 4, MaxResponseDrainSize = 0
    }) {
        BaseAddress = new Uri(mock ? $"http://127.0.0.1:{mediaPort}/" : "http://192.168.42.1/"),
        Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 8388608
    };
    public bool Alive => link.Alive;
    internal bool KeepSession(bool? matches, bool moving)
    {
        if (!Alive) return false;
        if (Network.Retain(matches,moving,Environment.TickCount64)) return true;
        NetworkFailure = matches == false ? "changed-or-down" : "unavailable";
        return false;
    }
    internal void RequireNetwork()
    {
        if (Alive && (valid == null || valid() == true)) return;
        if (Alive) NetworkFailure = "unverified-at-dispatch";
        Dispose();
        throw new IOException("Network changed");
    }
    internal async Task WaitForNetwork(CancellationToken token)
    {
        var start = Environment.TickCount64;
        while (Alive) {
            token.ThrowIfCancellationRequested();
            bool? matches = valid == null ? true : valid();
            if (matches == true) return;
            if (matches == false || Environment.TickCount64 - start >= 3000) {
                NetworkFailure = matches == false ? "changed-or-down" : "unavailable";
                break;
            }
            await Task.Delay(250,token).ConfigureAwait(false);
        }
        Dispose();
        throw new IOException("Network unavailable");
    }
    internal Task Connect(CancellationToken token)
    {
        RequireNetwork();
        return link.Open(http.BaseAddress!.Host, mock ? controlPort : 6666, token, local);
    }
    internal string Url(Media file) => Media.Valid(file.Path) ? new Uri(http.BaseAddress!, file.Path).AbsoluteUri : throw new InvalidDataException();

    HashSet<Media>? indexed;
    HashSet<Media>? inspected;
    async Task<HashSet<string>> ListPages(int storage, CancellationToken token, bool strict = false,
        Func<byte[],Task<byte[]>>? pageReader = null)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        int? advertised = null;
        for (int offset = 0; offset < 100000;)
        {
            token.ThrowIfCancellationRequested();
            var body=Wire.Page(storage,offset);
            var data = pageReader==null ? await link.Exchange(13,body,token,RequireNetwork) : await pageReader(body);
            if (data.Length == 0 || data is [0]) break;
            var (page, total) = Wire.Decode(data);
            if (strict && advertised != null && total != advertised) throw new UnsafeRecording();
            advertised = total;
            if (page.Count == 0) break;
            if (page.Count > 500 || paths.Count + page.Count > 100000) throw new InvalidDataException();
            int before = paths.Count;
            paths.UnionWith(page);
            if (strict && paths.Count != before+page.Count) throw new UnsafeRecording();
            offset += page.Count;
            if (paths.Count == before || offset >= total || (total == null && page.Count < 50)) break;
        }
        if (strict && (advertised != paths.Count || paths.Any(path => !Media.Valid(path))))
            throw new UnsafeRecording();
        return paths;
    }

    // The control connection can be ready several seconds before HTTP access.
    // Retry only read-only requests, never the delete command.
    async Task WaitForMedia(string? sample, CancellationToken token)
    {
        for (int attempt=0; ; attempt++)
        {
            await WaitForNetwork(token);
            using var request = new HttpRequestMessage(HttpMethod.Get, sample ?? "/storage_internal/DCIM/");
            if (sample!=null) request.Headers.Range = new RangeHeaderValue(0,0);
            using var response = await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
            if (response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)) return;
            if (attempt>=8)
            {
                if (sample!=null) response.EnsureSuccessStatusCode();
                return;
            }
            await Task.Delay(500,token);
        }
    }

    async Task<IEnumerable<string>> Index(string root, CancellationToken token)
    {
        static IEnumerable<string> Links(string html) =>
            Regex.Matches(html, @"<a\s+href=""([^""]{1,512})""", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
                .Select(m => Uri.UnescapeDataString(WebUtility.HtmlDecode(m.Groups[1].Value)));
        var result = new List<string>();
        await WaitForNetwork(token);
        var dirs = Links(await http.GetStringAsync(root, token)).Where(d => Regex.IsMatch(d, @"\ACamera\d{1,4}/\z"));
        foreach (var dir in dirs.Distinct().Take(100))
        {
            string folder = root + dir;
            await WaitForNetwork(token);
            foreach (string name in Links(await http.GetStringAsync(folder, token)))
                if (Media.Valid(folder + name)) result.Add(folder + name);
        }
        return result;
    }

    public async Task<Shot[]> Read(CancellationToken token)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        int answered = 0;
        foreach (int storage in new[] {2,3})
        {
            try { paths.UnionWith(await ListPages(storage, token)); answered++; }
            catch (CameraRefusal) { }
        }
        if (paths.Count == 0 || answered < 2)
        {
            try { paths.UnionWith(await ListPages(0, token)); answered++; }
            catch (CameraRefusal) { }
        }
        await WaitForMedia(paths.FirstOrDefault(Media.Valid),token);
        foreach (string root in new[]{"/storage_internal/DCIM/","/DCIM/"})
        {
            if (paths.Any(p => p.StartsWith(root, StringComparison.Ordinal))) continue;
            try { paths.UnionWith(await Index(root, token)); answered++; }
            catch (HttpRequestException) { }
        }
        if (answered == 0 || paths.Count != 0 && !paths.Any(Media.Valid)) throw new InvalidDataException();
        var result = Shot.Group(paths);
        indexed = result.SelectMany(s=>s.Files).ToHashSet();
        return result;
    }

    public async Task<byte[]> ReadTail(Media file, Stamp stamp, CancellationToken token)
    {
        long offset = Math.Max(0,stamp.Size-Recording.TailSize);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        using var response = await Get(file,false,limit.Token,offset==0 ? null : offset);
        if (Stamp.From(response,offset==0 ? null : offset)!=stamp) throw new UnsafeRecording();
        await using var stream = await response.Content.ReadAsStreamAsync(limit.Token);
        var buffer = new byte[checked((int)(stamp.Size-offset))];
        await stream.ReadExactlyAsync(buffer,limit.Token);
        return buffer;
    }

    // A delete on the camera can apply to the entire recording, even when
    // the request names only its last segment. Inspect unselected clips too.
    public async Task<Dictionary<Media,Recording>> Inspect(Media[] removals, CancellationToken token)
    {
        inspected=null;
        var result = new Dictionary<Media,Recording>();
        foreach (bool sd in removals.Where(m=>m.Video).Select(m=>m.Sd).Distinct()) {
            var paths = await ListPages(sd ? 3 : 2,token,strict:true);
            var videos = paths.Select(p=>new Media(p)).Where(m=>m.Video && m.Sd==sd).ToHashSet();
            if (indexed != null && !videos.SetEquals(indexed.Where(m=>m.Video && m.Sd==sd)))
                throw new UnsafeRecording();
            foreach (var file in videos) {
                var stamp = await Probe(file,token) ?? throw new UnsafeRecording();
                var buffer = await ReadTail(file,stamp,token);
                result.Add(file,Recording.Parse(file,stamp,buffer));
            }
        }
        inspected=result.Keys.ToHashSet();
        return result;
    }

    async Task RecheckCatalogue(Media[] files,Func<byte[],Task<byte[]>> read,CancellationToken token)
    {
        foreach (bool sd in files.Where(m=>m.Video).Select(m=>m.Sd).Distinct()) {
            var paths=await ListPages(sd?3:2,token,strict:true,pageReader:read);
            var current=paths.Select(p=>new Media(p)).Where(m=>m.Video && m.Sd==sd).ToHashSet();
            VerifyInventory(inspected,current,files,sd);
        }
    }

    internal static void VerifyInventory(HashSet<Media>? previous,HashSet<Media> current,Media[] files,bool sd)
    {
        if (previous==null || !current.SetEquals(previous.Where(m=>m.Sd==sd)) ||
            files.Any(m=>m.Video && m.Sd==sd && !current.Contains(m))) throw new UnsafeRecording();
    }

    async Task<HttpResponseMessage> Get(Media file, bool probe, CancellationToken token, long? start = null)
    {
        await WaitForNetwork(token);
        using var request = new HttpRequestMessage(HttpMethod.Get, Url(file));
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
        request.Headers.AcceptEncoding.ParseAdd("identity");
        if (start.HasValue) request.Headers.Range = new RangeHeaderValue(start,null);
        else if (probe) request.Headers.Range = new RangeHeaderValue(0,0);
        return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
    }

    public async Task<Stamp?> Probe(Media file, CancellationToken token)
    {
        using var r = await Get(file, true, token);
        if (r.StatusCode == HttpStatusCode.NotFound) return null;
        r.EnsureSuccessStatusCode();
        return Stamp.From(r);
    }

    public Task<HttpResponseMessage> Range(Media file, long start, CancellationToken token) => Get(file,false,token,start);
    public Task<HttpResponseMessage> Fetch(Media file, CancellationToken token) => Get(file, false, token);
    public async Task Delete(Media[] files, Func<CancellationToken,Task> validate, CancellationToken untilDispatch)
    {
#if PRIVATE_MOVES
        bool dispatched = false;
        try {
            if (files.Length is < 1 or > 50 || !Alive) throw new InvalidOperationException();
            await link.Exchange(12, Wire.DeleteBody(files.Select(f => f.Path)), CancellationToken.None, () => {
                // Recheck after any outstanding heartbeat, at the actual write boundary.
                RequireNetwork();
                untilDispatch.ThrowIfCancellationRequested();
                dispatched = true;
            }, untilDispatch, WaitForNetwork, validate,(read,token)=>RecheckCatalogue(files,read,token));
            indexed?.ExceptWith(files);
            inspected?.ExceptWith(files);
        }
        catch (Exception ex) when (!dispatched) { throw new DeleteNotSent(ex); }
#else
        await Task.FromException(new NotSupportedException("Copy-only edition"));
#endif
    }
    public void Dispose() { link.Dispose(); http.Dispose(); }
}
