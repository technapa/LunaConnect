# LunaConnect · macOS & Linux

[Français](#français) · [English](#english) · [Source builds](#build)

## English

Start with **Copy** to keep every original. **Full** adds Move and Delete. Delete permanently removes the files shown in the confirmation, including the matched LRV, without a local copy. Test it with disposable clips first. In video-only mode, moving an MP4 also deletes its uniquely paired LRV without saving that preview. See [verification](../SECURITY.md) before opening a download.

- **Mac with Apple Silicon, macOS 15 or newer** · Choose the `macos-arm64` ZIP. Extract it, drag LunaConnect.app to Applications and open it. The app includes .NET and uses the built-in video decoder. It has no Developer ID or notarization. macOS may block a downloaded copy. Keep system protections enabled. You can also build from source on your Mac.
- **Linux amd64** · On a Debian-based desktop with GTK 3 and WebKitGTK 4.1, open a terminal in the download folder and run `sudo apt install ./LunaConnect-1.4.0-linux-amd64-Copy.deb`. Substitute `Full` for the other edition. Both use the same package name. Open LunaConnect from the application menu. Install while you have Internet access so APT can fetch FFmpeg, GStreamer, Python GI and iw.

Choose your language, set the default import folder under Settings and join the Luna Ultra Wi-Fi in your system settings. Allow local network access if asked. Make sure the Wi-Fi name matches your camera before confirming, especially if macOS hides it. Click Connect to retry. The computer must be connected directly via Wi-Fi. Virtual Ethernet adapters do not qualify. If the preview decoder cannot read a format, the file can still be transferred.

## Français

Commencez par **Copy** pour conserver les originaux. **Full** ajoute le déplacement et la suppression. Supprimer efface définitivement les fichiers affichés dans la confirmation, y compris le LRV associé, sans copie locale. Essayez-le d’abord sur des clips sans importance. En mode vidéo seule, déplacer le MP4 supprime aussi son unique LRV associé sans enregistrer cet aperçu. [Vérifiez le téléchargement](../SECURITY.md) avant de l’ouvrir.

- **Mac Apple Silicon, macOS 15 ou ultérieur** · Choisissez le ZIP `macos-arm64`. Décompressez-le, glissez LunaConnect.app dans Applications et ouvrez-la. L’application inclut .NET et utilise le décodeur vidéo du Mac. Elle n’a ni signature Developer ID ni notarisation. macOS peut bloquer la copie téléchargée. Conservez les protections du système. La compilation locale est aussi possible.
- **Linux amd64** · Sur un bureau de la famille Debian avec GTK 3 et WebKitGTK 4.1, ouvrez un terminal dans le dossier du téléchargement et lancez `sudo apt install ./LunaConnect-1.4.0-linux-amd64-Copy.deb`. Remplacez `Copy` par `Full` pour l’autre édition. Les deux portent le même nom de paquet. Lancez LunaConnect depuis le menu des applications. Installez le paquet avant de quitter Internet pour qu’APT puisse récupérer FFmpeg, GStreamer, Python GI et iw.

Choisissez votre langue et le dossier par défaut dans les paramètres. Rejoignez le réseau de la Luna Ultra dans les réglages Wi-Fi du système. Autorisez l’accès au réseau local si le système le demande. Vérifiez le nom du réseau avant de confirmer, surtout si macOS le masque. Cliquez sur **Se connecter** pour réessayer. L’ordinateur doit être relié directement en Wi-Fi. Une carte Ethernet virtuelle ne suffit pas. Si le décodeur ne reconnaît pas un format, le transfert reste possible.

## Build

Use the .NET 10 SDK. Download the matching [Microsoft .NET 10 runtime archive](https://dotnet.microsoft.com/download/dotnet/10.0), verify its SHA-512 and extract it to a new directory. Set `RUNTIME` to its absolute path. Run from the repository root. Choose the same edition for publishing and packaging.

Utilisez le SDK .NET 10. Vérifiez le SHA-512 de l’archive du runtime Microsoft .NET 10 pour la cible, puis extrayez-la dans un dossier vide. Affectez son chemin absolu à `RUNTIME`. Lancez les commandes à la racine du dépôt. Gardez la même édition pour la compilation et le paquet.

```sh
# Mac with Xcode / Mac avec Xcode
bash portable/mac/build.sh "$RUNTIME" Copy
bash portable/mac/build.sh "$RUNTIME" Full

# Debian / Ubuntu
dotnet publish portable -c Release -p:CopyOnly=true -o artifacts/core-copy
sh portable/linux/build.sh artifacts/core-copy "$RUNTIME" Copy
dotnet publish portable -c Release -p:CopyOnly=false -o artifacts/core-full
sh portable/linux/build.sh artifacts/core-full "$RUNTIME" Full

# Engine checks / Contrôles du moteur
dotnet run --project portable-tests -c Release
```

The GUI checks use the fixtures from `tests/Fixtures.ps1` and a fresh `node tests/camera.mjs artifacts/media` per run. Use the Mac build script with `Test` or `TestCopy`. On Linux publish with `-p:UiHarness=true` to a separate `core` directory beside `runtime`, `LunaConnect.png` and `lunaconnect.py`. Test mode uses a temporary folder and loopback only. Never distribute a test build.

Les essais graphiques utilisent les médias de `tests/Fixtures.ps1` et un simulateur neuf par exécution. Le mode de test utilise uniquement la boucle locale et un dossier temporaire. Ne distribuez jamais une compilation de test.
