namespace LunaConnect;

internal sealed class UnsafeRecording : IOException { }
internal sealed class IncompleteRecording(string first) : IOException
{
    internal string First { get; } = first;
}

// Luna embeds a reference to the first MP4 in each segment and proxy.
// Only accept the observed, bounded field layout. The path is evidence
// for grouping, never authority to add another file to a delete command.
internal sealed record Recording(Media First, int Part, Stamp Stamp, byte[] TailHash)
{
    internal const int TailSize = 16384;

    internal static Recording Parse(Media file, Stamp stamp, ReadOnlySpan<byte> tail)
    {
        if (!tail.EndsWith("8db42d694ccc418790edff439fe026bf"u8) ||
            file.Extension is not (".mp4" or ".lrv")) throw new UnsafeRecording();
        Recording? result = null;
        for (int i=0; i+11<tail.Length; i++) {
            var field = tail[i..];
            if (field[0]!=0xd2 || field[1]!=1 || field[3]!=8 || field[4]!=0 ||
                field[5]!=16 || field[7]!=26) continue;
            int n=field[8], channel=field[6];
            if (result!=null || n>119 || field[2]!=n+8 || n+11>field.Length ||
                field[9+n]!=32 || field[10+n]!=0 || channel>=128 ||
                (channel&1)!=(file.Extension==".lrv" ? 1 : 0)) throw new UnsafeRecording();
            var path = System.Text.Encoding.UTF8.GetString(field.Slice(9,n));
            if (!Media.Valid(path) || !path.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase))
                throw new UnsafeRecording();
            var first = new Media(path);
            // Some firmwares record paths relative to the storage root.
            if (path.StartsWith("/DCIM/",StringComparison.Ordinal)) {
                int dcim=file.Path.IndexOf("/DCIM/",StringComparison.Ordinal);
                if (dcim<0) throw new UnsafeRecording();
                first=new Media(file.Path[..dcim]+path);
            }
            if (Path.GetDirectoryName(first.Path)!=Path.GetDirectoryName(file.Path) ||
                ((channel/2==0) != string.Equals(first.Key,file.Key,StringComparison.OrdinalIgnoreCase)))
                throw new UnsafeRecording();
            result=new Recording(first,channel/2,stamp,System.Security.Cryptography.SHA256.HashData(tail));
        }
        return result ?? throw new UnsafeRecording();
    }

    // The camera may resolve aliases on exFAT. Never let a case difference,
    // a legacy stream number or an alternate SD prefix split one recording.
    static string Identity(Media file) =>
        file.Path.StartsWith("/sdcard/",StringComparison.Ordinal) ? new Media(file.Path[7..]).Key : file.Key;

    internal static Media[][] Plan(Media[][] requested, Dictionary<Media,Recording> catalogue)
    {
        var all = requested.SelectMany(r=>r).ToArray();
        var permitted=all.ToHashSet();
        if (all.Length==0 || all.Length!=permitted.Count || requested.Any(r=>r.Length==0))
            throw new UnsafeRecording();
        var names=new Dictionary<string,Media>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in catalogue.Keys.Where(m=>m.Extension==".mp4"))
            if (!names.TryAdd(Identity(file),file)) throw new UnsafeRecording();
        foreach (var (file,info) in catalogue) {
            if (names.TryGetValue(Identity(info.First),out var leader)) {
                if (leader!=info.First || catalogue[leader].Part!=0 || catalogue[leader].First!=leader)
                    throw new UnsafeRecording();
            } else if (file.Extension==".mp4" && !permitted.Contains(file)) {
                throw new UnsafeRecording();
            }
            if (file.Extension==".lrv" && names.TryGetValue(Identity(file),out var main) &&
                (catalogue[main].First!=info.First || catalogue[main].Part!=info.Part))
                throw new UnsafeRecording();
        }
        var groups=new Dictionary<Media,List<Media>>();
        foreach (var row in requested) {
            var video=row.Where(m=>m.Video).ToArray();
            var root=row[0];
            if (video.Length>0) {
                if (!catalogue.TryGetValue(video[0],out var first) ||
                    video.Any(m=>!catalogue.TryGetValue(m,out var r) || r.First!=first.First || r.Part!=first.Part))
                    throw new UnsafeRecording();
                root=first.First;
            }
            if (!groups.TryGetValue(root,out var items)) groups.Add(root,items=[]);
            items.AddRange(row);
        }
        foreach (var group in catalogue.GroupBy(x=>x.Value.First)) {
            if (!groups.ContainsKey(group.Key)) continue;
            if (!permitted.Contains(group.Key))
                throw new IncompleteRecording(group.Key.Name);
            var missing=group.Select(m=>m.Key).FirstOrDefault(m=>!permitted.Contains(m));
            if (missing!=null) throw new IncompleteRecording(missing.Name);
            var parts=group.Where(m=>m.Key.Extension==".mp4").Select(m=>m.Value.Part).Order().ToArray();
            if (!parts.SequenceEqual(Enumerable.Range(0,parts.Length)) ||
                group.Any(m=>m.Value.Part>=parts.Length) || catalogue[group.Key].First!=group.Key)
                throw new UnsafeRecording();
        }
        if (groups.Values.Any(g=>g.Count>50)) throw new UnsafeRecording();
        return groups.Values.Select(g=>g.ToArray()).ToArray();
    }
}
