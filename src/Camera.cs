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
    internal static Stamp From(HttpResponseMessage r)
    {
        var h = r.Content.Headers;
        if (h.ContentEncoding.Any(e => e != "identity") || h.ContentType?.MediaType?.StartsWith("text/") == true)
            throw new InvalidDataException();
        long? length = r.StatusCode switch {
            HttpStatusCode.OK when h.ContentRange == null => h.ContentLength,
            HttpStatusCode.PartialContent when h.ContentRange is { From: 0, To: 0, Unit:"bytes" } &&
                h.ContentLength == 1 => h.ContentRange.Length,
            _ => null
        };
        if (length is not > 0) throw new InvalidDataException();
        return new Stamp(length.Value, r.Headers.ETag?.ToString(), h.LastModified);
    }
}

internal interface ISource
{
    Task<Stamp?> Probe(Media file, CancellationToken token);
    Task<HttpResponseMessage> Fetch(Media file, CancellationToken token);
    Task Delete(Media[] files, CancellationToken token);
}

internal sealed class Camera(bool mock = false, int controlPort = 6666, int mediaPort = 18080, bool legacyMock = false,
    IPAddress? local = null, Func<bool>? valid = null) : ISource, IDisposable
{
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
    internal void RequireNetwork()
    {
        if (valid != null && !valid()) { Dispose(); throw new IOException("Network changed"); }
    }
    internal Task Connect(CancellationToken token)
    {
        RequireNetwork();
        return link.Open(http.BaseAddress!.Host, mock ? controlPort : 6666, token, local);
    }
    internal string Url(Media file) => Media.Valid(file.Path) ? new Uri(http.BaseAddress!, file.Path).AbsoluteUri : throw new InvalidDataException();

    async Task<HashSet<string>> ListPages(int storage, CancellationToken token)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        for (int offset = 0; offset < 100000;)
        {
            var data = await link.Exchange(13, Wire.Page(storage, offset), token);
            if (data.Length == 0 || data is [0]) break;
            var (page, total) = Wire.Decode(data);
            if (page.Count == 0) break;
            if (page.Count > 500 || paths.Count + page.Count > 100000) throw new InvalidDataException();
            int before = paths.Count;
            paths.UnionWith(page);
            offset += page.Count;
            if (paths.Count == before || offset >= total || (total == null && page.Count < 50)) break;
        }
        return paths;
    }

    // The control connection can be ready several seconds before HTTP access.
    // Retry only read-only requests, never the delete command.
    async Task WaitForMedia(string? sample, CancellationToken token)
    {
        for (int attempt=0; ; attempt++)
        {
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
        var dirs = Links(await http.GetStringAsync(root, token)).Where(d => Regex.IsMatch(d, @"\ACamera\d{1,4}/\z"));
        foreach (var dir in dirs.Distinct().Take(100))
        {
            string folder = root + dir;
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
        return Shot.Group(paths);
    }

    async Task<HttpResponseMessage> Get(Media file, bool probe, CancellationToken token, long? start = null)
    {
        RequireNetwork();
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

    internal Task<HttpResponseMessage> Range(Media file, long start, CancellationToken token) => Get(file,false,token,start);
    public Task<HttpResponseMessage> Fetch(Media file, CancellationToken token) => Get(file, false, token);
    public async Task Delete(Media[] files, CancellationToken token)
    {
#if PRIVATE_MOVES
        if (files.Length is < 1 or > 50 || !Alive) throw new InvalidOperationException();
        RequireNetwork();
        await link.Exchange(12, Wire.DeleteBody(files.Select(f => f.Path)), token);
#else
        await Task.FromException(new NotSupportedException("Copy-only edition"));
#endif
    }
    public void Dispose() { link.Dispose(); http.Dispose(); }
}
