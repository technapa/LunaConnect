[**Français**](README.fr.md) · [Install on Mac](#mac) · [Linux](#linux) · [Windows](#windows) · [Security](SECURITY.md)

![Transfer Insta360 Luna Ultra clips over Wi-Fi with LunaConnect for Windows, macOS and Linux. Linux hardware testing is pending.](docs/images/social.png)

# LunaConnect

I wanted a simple app just for **transferring footage from my Luna Ultra over Wi-Fi straight into the folder I choose on my computer**.

Going through the phone app felt like a lot of work just to grab a few shots. Unplugging everything to switch to USB got old pretty quickly, too.

So I vibe-coded **LunaConnect**. I pick my editing folder on the left, check the clips I want on the right, and click **Copy** or **Move**. That’s it.

The first frame doesn’t always tell me what a clip is about, so I take the thumbnail **10% into the video**. On a two-minute clip, I see what I was filming at the twelve-second mark.

I built this around my own workflow. If it fits yours too, I’m happy to share it. Give it a try, use it, and feel free to make it better!

— **TechNapa**

**Windows x64 · macOS Apple Silicon · Linux amd64 · English and French · [MIT license](LICENSE)**

[GitHub releases](https://github.com/technapa/LunaConnect/releases) · [Build from source](docs/BUILD.md) · Independent project, unaffiliated with Insta360

| Edition | What it does |
| --- | --- |
| **Copy** | Copies from internal storage or the SD card and keeps the originals. I recommend starting here. |
| **Full** | Copy, move with verification, or delete directly from the camera. Test with disposable clips first. |

> **If you use Full, update to 1.4.4 before moving footage.** Earlier versions could request deletion of one segment before copying the rest of the recording. For irreplaceable footage, use **Copy** and keep an independent backup.

### Create a destination folder

In the left pane, open the parent folder and click **New folder**. Type a name and press **Enter**. LunaConnect opens the new folder for your next transfers and keeps your default folder unchanged. Use **Ctrl + Shift + N** on Windows and Linux or **⌘ + Shift + N** on Mac.

### Review footage before importing

Starting with 1.3, each thumbnail shows the date and time the camera recorded in the filename, when valid. Click **▶** to play a clip over Wi-Fi. The player starts with the lightweight LRV when available. Choose **Original** to watch the source video if your system supports its format.

In **Full**, select the shots to discard, click **Delete** and review the list by storage location. **Delete permanently** removes the listed files directly from the camera without saving a copy on your computer. This includes the uniquely matched LRV even in video-only mode. Other sidecars stay on the camera. Stopping a batch cannot restore deleted shots.

## Get started

### Mac

I tested **LunaConnect Full on my Apple Silicon Mac**. You’ll need macOS 15 or later. The ZIP includes .NET and previews use the Mac’s built-in video decoder.

1. In [GitHub Releases](https://github.com/technapa/LunaConnect/releases), choose the **macos-arm64** ZIP for **Copy** or **Full**. To verify it, open Terminal, type `shasum -a 256` followed by a space, drag the ZIP into the window and press Return. Compare the hash with the matching filename in that release’s `SHA256SUMS.txt`.
2. Unzip the download, drag **LunaConnect.app** into **Applications** and double-click it. If it opens, skip to the Wi-Fi instructions below.
3. **If macOS can’t verify the developer or the app**, dismiss the alert. LunaConnect has a local ad hoc signature and lacks both a Developer ID certificate and Apple notarization. If you’ve verified the file and trust the source, open **Apple menu → System Settings → Privacy & Security**. Scroll to **Security**, find LunaConnect and click **Open Anyway**. Click **Open** to confirm and authenticate if prompted.
4. The button appears for about an hour after you try to open the app. If it’s gone, try opening the app again and return to Settings. The exception applies only to LunaConnect. You can double-click it normally next time. [Apple’s instructions](https://support.apple.com/guide/mac-help/mh40616/mac)

> **Stop** if the hash differs or macOS reports that the app is damaged or malicious. Keep Gatekeeper enabled. [Understanding macOS alerts](https://support.apple.com/en-us/102445)

**Connect over Wi-Fi.** Join the Luna Ultra network in your Mac’s Wi-Fi settings. Allow local network access if prompted. Check the network name before confirming in LunaConnect. Pick a folder on the left and try **Copy** with one clip first.

### Linux

The **linux-amd64** package includes .NET. Your package manager installs FFmpeg for previews. [Install on Debian or Ubuntu](docs/Desktop.md#english)

> **Linux · Hardware testing pending.** Tests ran on Ubuntu under WSL with a simulated camera. Wi-Fi connectivity, copying and moving files still need to be verified on a computer running Linux natively with a real Luna Ultra.

### Windows

Windows downloads are **unsigned**. [Check the ZIP hash](SECURITY.md#verification) against the release, extract to a new folder and open `LunaConnect.exe`. If no archive has been published yet, follow the build guide.

1. **Prepare the PC.** Install the [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and [WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/). For thumbnails, install [FFmpeg](https://ffmpeg.org/download.html) with both `ffmpeg` and `ffprobe` on your PATH. Choose your language when LunaConnect opens.
2. **Join the camera’s Wi-Fi.** Finish any initial camera activation in the Insta360 app, then disconnect the phone. Enable Wi-Fi on the camera. Open **Windows Wi-Fi networks** in LunaConnect and enter the camera password in Windows. Check the network name before approving the connection. Click **Connect** if the gallery doesn’t open automatically. Your PC may temporarily lose Internet access.
3. **Choose a destination on the left.** Use **Browse…** for this session or **Settings → Default PC folder** for future imports. The home button returns to your saved folder.
4. **Select a clip on the right.** Click the expand icon to inspect the preview. Start with **Copy** and play the result on your PC before using **Move to PC**.

[![LunaConnect in light mode. The PC folder is on the left. A clip on the SD card is selected on the right, with MP4 and LRV included.](docs/images/en-light.png)](docs/images/en-light.png)

*Actual Windows screenshots of LunaConnect Full using a simulated camera and AI-generated sample scenes. Camera behavior may vary by firmware.*

## What stays on the camera?

A **.LRV** is a lightweight preview of the recording. Keep it if you use previews in your workflow. For editing the original footage, choose the MP4.

| Action for a matched pair | Saved on your PC | Left on the camera |
| --- | --- | --- |
| Copy · Video only | MP4 | MP4 + LRV |
| Copy · Video + LRV | MP4 + LRV | MP4 + LRV |
| Move · Video only | MP4 | Neither |
| Move · Video + LRV | MP4 + LRV | Neither |

> **Moving just the MP4 also deletes its matching LRV without saving that LRV on your PC.** The confirmation shows how many previews will be discarded. An ambiguous or standalone LRV is left alone in this mode.

Select **All clip files** for other recognized companions such as matching subtitles. JPG and RAW photo pairs stay together. The labels under each thumbnail show what will be transferred.

## What verification covers

LunaConnect writes each file to a temporary location in your chosen folder, flushes it to disk, then reads back the saved file and compares its size and SHA-256 hash with the incoming data. It reuses an existing file with the same name or a numbered suffix only after comparing full hashes. Different content gets a separate name without overwriting anything. To add a second full read over Wi-Fi to copies, enable **Settings → Transfer verification → Also reread the original on the camera**.

**During transfers**, LunaConnect keeps sending a heartbeat. If the camera is still sending video but is slow to answer control requests, copying and verification continue. After a control probe times out, LunaConnect requires a fresh reply and rechecks the files before deleting anything. If the camera remains silent, the move stops. The clip and its LRV stay on the camera and the verified copy stays in your chosen folder.

On Windows, LunaConnect requests that the system stay awake and the Wi-Fi driver use media streaming mode where supported. Both requests end when the batch finishes, stops or fails. The display can still turn off normally.

**If Wi-Fi drops**, LunaConnect retries interrupted reads up to three times while the session is valid. If the camera ignores a resume request, the read restarts from the beginning. If the session ends, keep LunaConnect open, reconnect the camera, verify its network and retry the clip in the same folder. The app can retain one interrupted download until you close it. Resumed copies require a full reread of the source. After reconnecting, you must confirm any move again.

Full copies and verifies **the entire batch** before the first deletion. Moves always read each source twice. If a copy fails or is cancelled, the originals stay on the camera.

**Split recordings.** The Luna can link several MP4 files to one recording. Select every part to move or delete it. If a part is missing from the selection or the recording metadata cannot be verified, LunaConnect blocks deletion and keeps verified copies. Use **Copy** to import just one part. A separately confirmed direct deletion does not create a copy.

LunaConnect checks the catalogue again before each video deletion. **If deletion is unconfirmed, stop and inspect both locations.** The app won’t repeat the delete request automatically. Stopping cleanup cannot undo a previous deletion.

| [Connect over Wi-Fi](docs/images/welcome.png) | [Choose how to verify](docs/images/settings.png) |
| --- | --- |
| [![Windows Wi-Fi connection guide](docs/images/welcome.png)](docs/images/welcome.png) | [![Default folder, proxy options and extra verification in dark mode](docs/images/settings.png)](docs/images/settings.png) |

**Shortcuts** · `Ctrl+F` search · `Ctrl+K` commands · `F5` refresh. Changing the search or storage filter clears the selection.

Use only your own camera’s Wi-Fi. The local protocol uses unencrypted HTTP and TCP. [Privacy, safe use and reporting](SECURITY.md) · [Compatibility and third-party notices](docs/BUILD.md#credits) · [Guide en français](README.fr.md)
