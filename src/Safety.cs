using System.Net;
using System.Runtime.InteropServices;

namespace LunaConnect;

internal sealed record CameraNetwork(Guid Adapter, IPAddress Local, string Profile)
{
    internal static bool Compatible(IPAddress address) =>
        address.GetAddressBytes() is [192,168,42,> 1 and < 255];
}

internal static class LocalFolder
{
    // Create just the final component, atomically refusing existing files, folders and links.
    // Directory.CreateDirectory would also recreate a missing parent or accept an existing target.
    [DllImport("kernel32.dll", EntryPoint="CreateDirectoryW", ExactSpelling=true, CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool CreateDirectoryWindows(string path, IntPtr security);

    [DllImport("libc", EntryPoint="mkdir", SetLastError=true)]
    static extern int MakeDirectory([MarshalAs(UnmanagedType.LPUTF8Str)] string path, uint mode);

    internal static string? Create(string parent, string name, out string? created)
    {
        created = null;
        if (name.Length is 0 or > 255 || name.Trim()!=name || name.StartsWith('.') || name.EndsWith('.') ||
            name.Any(char.IsControl) || name.IndexOfAny("<>:\"/\\|?*".ToCharArray()) >= 0)
            return "invalidFolder";
        if (OperatingSystem.IsWindows()) {
            string stem=name.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
                (stem.Length==4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) &&
                 "123456789¹²³".Contains(stem[3]))) return "invalidFolder";
        }
        var path = Path.Combine(parent,name);
        bool ok = OperatingSystem.IsWindows()
            ? CreateDirectoryWindows(path,IntPtr.Zero)
            : MakeDirectory(path, 0x1FF) == 0; // 0777 filtered by the user's umask
        if (!ok) {
            int code=Marshal.GetLastPInvokeError();
            bool exists=OperatingSystem.IsWindows() ? code is 80 or 183 : code==17;
            return exists ? "folderExists" : "folderFailed";
        }
        created = path;
        return null;
    }
}

internal static class Safety
{
    internal static bool TrustedPage(string source, string current, string secret, string? supplied) =>
        source == "about:blank" && current == source && secret.Length >= 32 && secret == supplied;

    internal static bool ValidBatch(string[] ids, string target, string folder, string mode,
        string expectedMode, IReadOnlyDictionary<string,Shot> shots) =>
        ids.Length > 0 && ids.Length <= shots.Count && target == folder && mode == expectedMode &&
        ids.Distinct().Count() == ids.Length && ids.All(id => !string.IsNullOrEmpty(id) &&
            shots.TryGetValue(id, out var shot) && shot.ForTransfer(mode).Length > 0);
}

// A confirmation expires, belongs to one catalogue and cannot be replayed or edited.
internal sealed class MovePermit
{
    sealed record Pending(Guid Id, string[] Selection, string Folder, string Mode, long Issued);
    Pending? pending;
    internal void Clear() => pending = null;
    internal Guid Prepare(string[] ids, string folder, string mode)
    {
        pending = new(Guid.NewGuid(), [..ids], folder, mode, Environment.TickCount64);
        return pending.Id;
    }
    internal bool Consume(string? id, string[] ids, string folder, string mode)
    {
        var request = pending;
        Clear();
        return request != null && Environment.TickCount64 - request.Issued < 120000 &&
            request.Id.ToString("N") == id && folder == request.Folder && mode == request.Mode &&
            ids.SequenceEqual(request.Selection);
    }
}
