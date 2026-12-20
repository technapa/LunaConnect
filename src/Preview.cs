using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace LunaConnect;

internal sealed record Thumb(string Image, double Duration, double Position);
internal static class Preview
{
#if WINDOWS
    static bool LocalExecutable(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") || !File.Exists(path)) return false;
        var file = new FileInfo(path);
        string resolved = file.ResolveLinkTarget(true)?.FullName ?? file.FullName;
        return !resolved.StartsWith(@"\\") && new DriveInfo(Path.GetPathRoot(resolved)!).DriveType == DriveType.Fixed &&
            Path.GetExtension(resolved).Equals(".exe", StringComparison.OrdinalIgnoreCase);
    }

    static string Tool(string name)
    {
        string links = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WinGet", "Links", name + ".exe");
        if (LocalExecutable(links)) return links;
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            if (Path.IsPathFullyQualified(dir) && LocalExecutable(Path.Combine(dir, name + ".exe")))
                return Path.Combine(dir, name + ".exe");
        throw new FileNotFoundException(name);
    }

#else
    static string Tool(string name)
    {
        if (name=="LunaPreview")
            return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../MacOS/LunaPreview"));
        foreach (var dir in new[] { "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin" })
            if (File.Exists(Path.Combine(dir,name))) return Path.Combine(dir,name);
        throw new FileNotFoundException(name);
    }
#endif

    static async Task<byte[]> Run(string program, IEnumerable<string> args, CancellationToken token)
    {
        using var p = new Process { StartInfo = new ProcessStartInfo(Tool(program)) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        }};
        p.StartInfo.Environment.Remove("http_proxy");
        p.StartInfo.Environment.Remove("https_proxy");
        p.StartInfo.Environment["no_proxy"]="127.0.0.1";
        p.StartInfo.Environment.Remove("FFREPORT");
        foreach (string arg in args) p.StartInfo.ArgumentList.Add(arg);
        p.Start();
        using var stop = token.Register(() => { try { p.Kill(true); } catch { } });
        var errors = p.StandardError.BaseStream.CopyToAsync(Stream.Null, token);
        using var output = new MemoryStream();
        try
        {
            var buf = new byte[16384];
            int n;
            while ((n = await p.StandardOutput.BaseStream.ReadAsync(buf, token)) != 0)
            {
                if (output.Length + n > 2_000_000) throw new InvalidDataException();
                output.Write(buf,0,n);
            }
            await p.WaitForExitAsync(token);
            await errors;
            if (p.ExitCode != 0 || output.Length == 0) throw new InvalidDataException();
            return output.ToArray();
        }
        finally { try { if (!p.HasExited) p.Kill(true); } catch { } }
    }

    internal static async Task<Thumb> Remote(Camera camera, Media file, CancellationToken ct)
    {
        await using var relay = new PreviewRelay(camera,file,ct);
        return await Decode(relay.Url,file.Video,true,ct);
    }

    internal static Task<Thumb> Local(string path, bool video, CancellationToken ct) =>
        Decode(path,video,false,ct);

    static async Task<Thumb> Decode(string input, bool video, bool remote, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(30000);
        var token = timeout.Token;
#if !WINDOWS
        if (OperatingSystem.IsMacOS()) {
            var bytes = await Run("LunaPreview",[video ? "video" : "photo",input],token);
            var thumb = System.Text.Json.JsonSerializer.Deserialize<Thumb>(bytes);
            return thumb ?? throw new InvalidDataException();
        }
#endif
        List<string> args = ["-v","error","-protocol_whitelist", remote ? "http,tcp" : "file"];
        if (remote) args.AddRange(["-rw_timeout","10000000"]);
        if (!video) args.AddRange(["-f","image2pipe"]);
        double duration = 0;
        if (video)
        {
            args.AddRange(["-f","mov"]);
            var data = await Run("ffprobe", [..args,"-show_entries","format=duration",
                "-of","default=nw=1:nk=1",input], token);
            duration = double.Parse(Encoding.UTF8.GetString(data).Trim(), CultureInfo.InvariantCulture);
            if (!double.IsFinite(duration) || duration <= 0) throw new InvalidDataException();
            // Seek by presentation time with accurate decoding from the preceding keyframe.
            args.AddRange(["-ss",(duration * .10).ToString("F6", CultureInfo.InvariantCulture)]);
        }
        var image = await Run("ffmpeg", ["-nostdin",..args,"-threads","3","-i",input,"-map","0:v:0",
            "-frames:v","1","-vf","scale=640:400:force_original_aspect_ratio=decrease:force_divisible_by=2",
            "-c:v","mjpeg","-q:v","3","-f","image2pipe","pipe:1"], token);
        return new("data:image/jpeg;base64,"+Convert.ToBase64String(image),duration,duration*.1);
    }
}
