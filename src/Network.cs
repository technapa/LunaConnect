using System.Net.NetworkInformation;
using Windows.Networking.Connectivity;

namespace LunaConnect;

internal sealed partial class MainWindow
{
    CameraNetwork? approved;
    readonly MovePermit permit = new();

    static CameraNetwork? CurrentNetwork()
    {
        try
        {
            var adapters = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                .ToArray();
            if (adapters.Length == 0) return null;
            var profiles = NetworkInformation.GetConnectionProfiles()
                .Where(p => p.IsWlanConnectionProfile && p.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.None)
                .ToArray();
            var candidates = from nic in adapters
                from ip in nic.GetIPProperties().UnicastAddresses
                where CameraNetwork.Compatible(ip.Address)
                from profile in profiles
                where profile.NetworkAdapter?.NetworkAdapterId == Guid.Parse(nic.Id) && !string.IsNullOrWhiteSpace(profile.ProfileName)
                select new CameraNetwork(Guid.Parse(nic.Id), ip.Address, profile.ProfileName);
            return candidates.Distinct().SingleOrDefault();
        }
        catch { return null; } // Missing or ambiguous adapter information must not allow a move.
    }

    bool Approve(CameraNetwork network)
    {
        var name = new string(network.Profile.Where(c => !char.IsControl(c) &&
            char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).Take(100).ToArray());
        var message = prefs.Language=="en"
            ? $"Wi-Fi · {name}\nPC · {network.Local}   →   192.168.42.1\n\nIs this your Luna Ultra’s network? Only continue on your own camera’s Wi-Fi. The camera protocol cannot verify its identity."
            : $"Wi-Fi · {name}\nPC · {network.Local}   →   192.168.42.1\n\nEst-ce bien le réseau de ta Luna Ultra ? Continue uniquement sur le Wi-Fi de ta caméra. Son protocole ne permet pas de vérifier son identité.";
        return MessageBox.Show(this,message,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)==DialogResult.Yes && CurrentNetwork()==network;
    }

    void Watch()
    {
        if (!ready || test || !prefs.LanguageChosen) return;
        var current = CurrentNetwork();
        if (approved != null && (current != approved || camera is {Alive:false}))
        {
            bool transferring = moving;
            job.Cancel();
            Disconnect();
            if (!transferring) Send("error","lost");
            attempted = false;
            return;
        }
        if (current == null) attempted = false;
        if (current != null && !attempted && !busy && camera == null) _ = Connect();
    }
}
