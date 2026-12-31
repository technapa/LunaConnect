using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;

namespace LunaConnect;

internal sealed record Link(string Adapter, IPAddress Local, string Profile, string Identity);

internal sealed partial class MainWindow
{
    static bool? MatchNetwork(Link expected, Link? current) => expected == current;

    static string ReadTool(string file, params string[] args)
    {
        using var p = new Process { StartInfo = new(file) {
            UseShellExecute=false, RedirectStandardOutput=true
        }};
        p.StartInfo.Environment["LC_ALL"]="C";
        foreach (var arg in args) p.StartInfo.ArgumentList.Add(arg);
        p.Start();
        var output = p.StandardOutput.ReadToEndAsync();
        if (!p.WaitForExit(1800)) { p.Kill(); throw new IOException(); }
        return p.ExitCode==0 ? output.GetAwaiter().GetResult() : "";
    }

    static Link? CurrentNetwork()
    {
        try {
            var candidates = new List<Link>();
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces()) {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var u in nic.GetIPProperties().UnicastAddresses) {
                    if (!CameraNetwork.Compatible(u.Address)) continue;
                    var name = nic.Name;
                    string ssid, identity;
                    if (OperatingSystem.IsMacOS()) {
                        var ports = ReadTool("/usr/sbin/networksetup","-listallhardwareports");
                        if (!ports.Contains("Hardware Port: Wi-Fi\nDevice: "+name+"\n",StringComparison.Ordinal)) continue;
                        var info = ReadTool("/usr/sbin/ipconfig","getsummary",name);
                        string Field(string key) => Regex.Match(info,@"(?m)^\s*"+key+@"\s*:\s*(.+)$").Groups[1].Value.Trim();
                        ssid=Field("SSID");
                        // macOS can redact all network names while retaining a per-association ID.
                        identity=Field("ConnectionID");
                        if (identity=="" || identity.Contains("redacted",StringComparison.OrdinalIgnoreCase)) continue;
                        if (ssid.Contains("redacted",StringComparison.OrdinalIgnoreCase)) ssid="";

                    } else {
                        if (!Directory.Exists("/sys/class/net/"+name+"/wireless") &&
                            !Directory.Exists("/sys/class/net/"+name+"/phy80211")) continue;
                        var info = ReadTool("/usr/sbin/iw","dev",name,"link");
                        ssid = Regex.Match(info,@"(?m)^\s*SSID: (.+)$").Groups[1].Value;
                        identity = Regex.Match(info,@"^Connected to ([0-9a-fA-F:]{17}) ").Groups[1].Value;
                        if (ssid=="" || identity=="") continue;
                    }
                    candidates.Add(new(name,u.Address,ssid,identity));
                }
            }
            return candidates.SingleOrDefault();
        }
        catch { return null; }
    }

    async Task<bool> Approve(Link network)
    {
        var name = new string(network.Profile.Where(c=>!char.IsControl(c) &&
            char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).Take(100).ToArray());
        var en = prefs.Language=="en";
        if (name=="") name = en ? "Name hidden by macOS" : "Nom masqué par macOS";
        var text = $"Wi-Fi · {name}\n{network.Adapter} · {network.Local} → 192.168.42.1\n\n"+(en ?
            "Check the Wi-Fi name in system settings. Is this your Luna Ultra? The protocol cannot verify its identity." :
            "Vérifie le nom du Wi-Fi dans les réglages système. Est-ce ta Luna Ultra ? Son protocole ne permet pas de vérifier son identité.");
        return await Ask("approve", new { text, prefs.Language }) == "yes" && CurrentNetwork()==network;
    }
}
