using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace LunaConnect;

// FFmpeg can seek, but it never receives a camera URL, redirect or remote HTTP header.
// Each short-lived loopback endpoint serves one validated media file on the approved camera.
internal sealed class PreviewRelay : IAsyncDisposable
{
    readonly TcpListener listener = new(IPAddress.Loopback, 0);
    readonly CancellationTokenSource life;
    readonly Task pump;
    readonly string path = "/" + Guid.NewGuid().ToString("N");
    internal string Url { get; }

    internal PreviewRelay(Camera camera, Media file, CancellationToken token, bool playback = false)
    {
        life = CancellationTokenSource.CreateLinkedTokenSource(token);
        if (!playback) life.CancelAfter(TimeSpan.FromSeconds(31));
        listener.Start(4);
        if (OperatingSystem.IsMacOS()) path += file.Video ? ".mp4" : file.Extension;
        Url = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}{path}";
        pump = Serve(camera, file, life.Token, playback);
    }

    async Task Serve(Camera camera, Media file, CancellationToken token, bool playback)
    {
        // A seek can open another connection before the previous stream closes.
        var active = new List<Task>();
        try {
            for (int i=0; playback || i<128; i++) {
                active.RemoveAll(t=>t.IsCompletedSuccessfully);
                if (active.Count>=4) {
                    var done = await Task.WhenAny(active).WaitAsync(token);
                    active.Remove(done);
                    await done;
                }
                var client = await listener.AcceptTcpClientAsync(token);
                active.Add(Forward(client,camera,file,token));
            }
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException or ObjectDisposedException) { }
        finally { await Task.WhenAll(active); }
    }

    async Task Forward(TcpClient client, Camera camera, Media file, CancellationToken token)
    {
        using (client)
        try {
            var stream = client.GetStream();
            var header = new byte[8192];
            int length=0;
            while (length<header.Length) {
                int n=await stream.ReadAsync(header.AsMemory(length),token);
                if(n==0) return;
                length+=n;
                if(header.AsSpan(0,length).IndexOf("\r\n\r\n"u8)>=0) break;
            }
            var request = Encoding.ASCII.GetString(header,0,length);
            if(!request.StartsWith($"GET {path} HTTP/1.",StringComparison.Ordinal) ||
               !request.EndsWith("\r\n\r\n",StringComparison.Ordinal)) return;
            var range=Regex.Match(request,@"\r\nRange: bytes=(\d+)-(\d*)\r\n",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            long start=0;
            if(range.Success && !long.TryParse(range.Groups[1].Value,out start)) return;
            using var response = await camera.Range(file,start,token);
            var headers = response.Content.Headers;
            if(headers.ContentLength is not long size || size<=0 || headers.ContentEncoding.Count!=0) return;
            string status;
            long? limit = null;
            if(response.StatusCode==HttpStatusCode.PartialContent && headers.ContentRange is {Unit:"bytes",Length:long total} r &&
               r.From==start && r.To==total-1 && total>start && size==total-start)
            {
                // AVFoundation probes a bounded range (often bytes 0-1) before seeking.
                long end = total - 1;
                if (range.Success && range.Groups[2].Length > 0) {
                    if (!long.TryParse(range.Groups[2].Value,out long requested) || requested < start) return;
                    end = Math.Min(end, requested);
                    limit = size = end-start+1;
                }
                status=$"206 Partial Content\r\nContent-Range: bytes {start}-{end}/{total}";
            }
            else if(start==0 && response.StatusCode==HttpStatusCode.OK) status="200 OK";
            else return;
            string content = file.Video ? "video/mp4" : file.Extension switch {
                ".png"=>"image/png", ".heic"=>"image/heic", ".webp"=>"image/webp", _=>"image/jpeg" };
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nConnection: close\r\nCache-Control: no-store\r\nAccept-Ranges: bytes\r\nContent-Type: {content}\r\nContent-Length: {size}\r\n\r\n"),token);
            if (limit == null) await response.Content.CopyToAsync(stream,token);
            else {
                await using var input = await response.Content.ReadAsStreamAsync(token);
                var buf = new byte[65536];
                for (long left=limit.Value; left>0;) {
                    int n = await input.ReadAsync(buf.AsMemory(0,(int)Math.Min(left,buf.Length)),token);
                    if (n==0) break;
                    await stream.WriteAsync(buf.AsMemory(0,n),token);
                    left-=n;
                }
            }
        }
        catch(Exception ex) when(ex is IOException or SocketException or HttpRequestException or
            OperationCanceledException or ObjectDisposedException or InvalidOperationException) { }
    }

    public async ValueTask DisposeAsync()
    {
        life.Cancel();
        listener.Stop();
        try { await pump; } finally { life.Dispose(); }
    }
}
