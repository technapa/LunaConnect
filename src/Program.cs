using System.Diagnostics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace LunaConnect;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var window = new MainWindow(args);
        Application.Run(window);
    }
}

internal sealed partial class MainWindow : Form
{
    readonly WebView2 web = new() { Dock = DockStyle.Fill };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1800 };

    internal MainWindow(string[] args)
    {
#if UI_HARNESS
        if (args is not ["--check-ui", _]) throw new InvalidOperationException();
        test = true;
        data = Path.GetFullPath(args[1]);
#else
        data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LunaConnect");
#endif
        LoadSettings();
#if PRIVATE_MOVES
        Text = "LunaConnect";
#else
        Text = "LunaConnect · Copy";
#endif
        Icon = new Icon(new MemoryStream(Resource("LunaConnect.ico")));
        MinimumSize = new Size(850,590);
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1240,805);
        var b = prefs.Bounds;
        if (b.Width >= 850 && b.Height >= 590) {
            Size = b.Size;
            if (Screen.AllScreens.Any(s=>Rectangle.Intersect(s.WorkingArea,new Rectangle(b.X,b.Y,b.Width,50)).Width > 100)) {
                StartPosition=FormStartPosition.Manual; Bounds=b;
            }
        }
        if (!test && prefs.Maximized) WindowState = FormWindowState.Maximized;
        Controls.Add(web);
        Shown += Start;
        timer.Tick += (_,_) => Watch();
        FormClosing += (_, e) => {
            if (moving) { e.Cancel = true; closeAfter = true; job.Cancel(); return; }
            ready=false; timer.Stop(); StopPlayback(); previews.Cancel(); job.Cancel(); camera?.Dispose();
            pending.Dispose();
            prefs.Bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            if (WindowState != FormWindowState.Minimized) prefs.Maximized = WindowState == FormWindowState.Maximized;
            Save();
        };
    }

    async void Start(object? sender, EventArgs e)
    {
        try {
            var env = await CoreWebView2Environment.CreateAsync(null,Path.Combine(data,"WebView"));
            if (IsDisposed) return;
            await web.EnsureCoreWebView2Async(env);
            var core = web.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsStatusBarEnabled = false;
            web.AllowExternalDrop = false;
            core.NavigationStarting += (_,a) => { if (ready || !(a.Uri.StartsWith("data:") || a.Uri=="about:blank")) a.Cancel = true; };
            core.FrameNavigationStarting += (_,a) => a.Cancel = true;
            core.PermissionRequested += (_,a) => a.State = CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (_,a) => a.Cancel = true;
            core.NewWindowRequested += (_,a) => a.Handled = true;
            core.WebMessageReceived += Message;
            web.NavigateToString(TextOf("index.html").Replace("@STYLE@", TextOf("style.css"))
                .Replace("@LOGO@",Convert.ToBase64String(Resource("LunaConnect.png"))).Replace("@JS@",TextOf("ui.js"))
                .Replace("@PAGEKEY@",pageKey)
#if PRIVATE_MOVES
                .Replace("@CANMOVE@","true")
#else
                .Replace("@CANMOVE@","false")
#endif
            );
        }
        catch (Exception ex) {
            if (test) File.WriteAllText(Path.Combine(data,"error.txt"),ex.ToString());
            else MessageBox.Show((prefs.Language == "en" ? "Unable to start. Check Microsoft Edge WebView2." :
                "Démarrage impossible. Vérifie Microsoft Edge WebView2.") + "\n" + ex.Message, Text);
            Close();
        }
    }

    void Send(string type, object? value = null)
    {
        if (ready && !IsDisposed && !web.IsDisposed && web.CoreWebView2 != null)
            web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new {type,value},Json));
    }

    async Task Pick(bool standard)
    {
        using var dialog = new FolderBrowserDialog { InitialDirectory=standard?prefs.Folder:folder, UseDescriptionForTitle=true,
            Description= prefs.Language=="fr" ? (standard?"Dossier par défaut":"Destination du transfert") :
                (standard?"Default folder":"Transfer destination") };
        if (dialog.ShowDialog(this)!=DialogResult.OK) return;
        await SetFolder(dialog.SelectedPath,standard);
    }

    void Message(object? sender, CoreWebView2WebMessageReceivedEventArgs e) =>
        _ = Dispatch(e.WebMessageAsJson, e.Source,web.CoreWebView2.Source);

    Task OnReady()
    {
#if UI_HARNESS
        return CheckUi();
#else
        timer.Start();
        Watch();
        return Task.CompletedTask;
#endif
    }

    static void OpenWifi() => Process.Start(new ProcessStartInfo("ms-availablenetworks:"){UseShellExecute=true});
    void Explore() => Process.Start(new ProcessStartInfo("explorer.exe"){ArgumentList={folder},UseShellExecute=false});
}
