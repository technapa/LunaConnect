using System.Net;

namespace LunaConnect;

internal sealed record CameraNetwork(Guid Adapter, IPAddress Local, string Profile)
{
    internal static bool Compatible(IPAddress address) =>
        address.GetAddressBytes() is [192,168,42,> 1 and < 255];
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
