[**Français**](README.fr.md) · [Get started](#get-started) · [Build for Windows](docs/BUILD.md) · [Security](SECURITY.md)

![LunaConnect for Windows. Transfer clips from an Insta360 Luna Ultra to your PC over Wi-Fi.](docs/images/social.png)

# LunaConnect

Find the mountain bike run among a day’s worth of `VID_…` files. LunaConnect shows a frame **10% into each video**, so you can pick the right take before you transfer it. For a two-minute clip, that’s the view at 12 seconds.

Browse **internal storage and the SD card** together. Pick a folder on your Windows PC, then copy your selection or move it after verification. No USB pairing, phone relay or LunaConnect account required.

**Windows x64 · English and French · Version 1.1.1**

Independent project, unaffiliated with Insta360. [Build from source](docs/BUILD.md) for now. There is no public executable release yet.

## Get started

1. **Prepare the PC.** Install the [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and [WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/). For thumbnails, install [FFmpeg](https://ffmpeg.org/download.html) with both `ffmpeg` and `ffprobe` on your PATH. Choose your language when LunaConnect opens.
2. **Join the camera’s Wi-Fi.** Finish any initial camera activation in the Insta360 app, then disconnect the phone. Enable Wi-Fi on the camera. Open **Windows Wi-Fi networks** in LunaConnect and enter the camera password in Windows. Click **Connect** if the gallery doesn’t open automatically. Your PC may temporarily lose Internet access.
3. **Choose a destination on the left.** Use **Browse…** for this session or **Settings → Default PC folder** for future imports. The home button returns to your saved folder.
4. **Select a clip on the right.** Click the expand icon to inspect the preview. Start with **Copy** and play the result on your PC before using **Move to PC**.

[![LunaConnect in light mode. The PC folder is on the left. A clip on the SD card is selected on the right, with MP4 and LRV included.](docs/images/en-light.png)](docs/images/en-light.png)

*Actual Windows screenshots using a simulated camera and AI-generated sample scenes. Camera behavior may vary by firmware.*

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

LunaConnect writes each file to a temporary location in your chosen folder, flushes it to disk, then reads back the saved file and compares its size and SHA-256 hash with the incoming data. Name collisions get a numbered suffix. For a second full read over Wi-Fi, enable **Settings → Transfer verification → Also reread the original on the camera**.

A move requests deletion only after the selected files for that clip pass verification. **If deletion is unconfirmed, stop and inspect both locations.** The app won’t repeat the delete request automatically. Stopping a batch cannot undo an earlier move.

| [Connect over Wi-Fi](docs/images/welcome.png) | [Choose how to verify](docs/images/settings.png) |
| --- | --- |
| [![Windows Wi-Fi connection guide](docs/images/welcome.png)](docs/images/welcome.png) | [![Default folder, proxy options and extra verification in dark mode](docs/images/settings.png)](docs/images/settings.png) |

**Shortcuts** · `Ctrl+F` search · `Ctrl+K` commands · `F5` refresh. Changing the search or storage filter clears the selection.

Use only your own camera’s Wi-Fi. The local protocol uses unencrypted HTTP and TCP. [Privacy, safe use and reporting](SECURITY.md) · [Compatibility and third-party notices](docs/BUILD.md#credits) · [Guide en français](README.fr.md)
