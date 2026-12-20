# Build LunaConnect on Windows / Compiler LunaConnect sous Windows

[English guide](../README.md) · [Guide en français](../README.fr.md)

## Windows x64

Install the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and [WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/). Use [FFmpeg and FFprobe](https://ffmpeg.org/download.html) from a trusted source for previews. Make both commands available in PATH. Open PowerShell 7 at the repository root.

Installez le SDK .NET 10 et WebView2 Runtime. Pour les aperçus, ajoutez les commandes FFmpeg et FFprobe d’une source fiable au PATH. Ouvrez PowerShell 7 à la racine du dépôt.

```powershell
dotnet publish src/LunaConnect.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o artifacts/Release
```

Open `artifacts/Release/LunaConnect.exe` after a successful build. On another PC install the **.NET Desktop Runtime 10 x64**, WebView2 and the preview tools first. The application does not bundle FFmpeg.

Une fois la compilation réussie, ouvrez `artifacts/Release/LunaConnect.exe`. Sur un autre PC, installez d’abord **.NET Desktop Runtime 10 x64**, WebView2 et les outils d’aperçu. FFmpeg est fourni séparément.

## Local checks / Tests locaux

Use a fresh checkout. The fixture script writes test files under `artifacts/media` and replaces any matching names there. These tests do not need a camera.

Utilisez une copie de travail neuve. Le script génère des médias de test dans `artifacts/media` et y remplace les fichiers de même nom. Ces contrôles se font sans caméra.

```powershell
./tests/Fixtures.ps1
dotnet run --project tests/Checks.csproj -c Release
```

The optional UI test uses Node.js, a loopback camera and a window positioning helper specific to the maintainer’s workstation. The local publication script replaces an installed executable. Neither is required for a normal build.

Le test d’interface facultatif utilise Node.js, une caméra simulée en boucle locale et un outil de placement de fenêtres propre au poste de développement. Le script de publication local remplace un exécutable installé. La compilation standard ci-dessus suffit pour essayer LunaConnect.

## Compatibility / Compatibilité

- Control uses UCD2 on TCP port 6666. Media and the legacy directory listing use HTTP on the camera network at `192.168.42.1`. The app requests the internal and SD catalogues separately.
- Le contrôle utilise UCD2 sur le port TCP 6666. Les médias et l’ancien index passent par HTTP sur le réseau de la caméra à l’adresse `192.168.42.1`. L’application demande séparément les catalogues interne et SD.
- The optional legacy test expects the Luna Ultra Desktop simulator on localhost, TCP 16666 and HTTP 18081, serving `artifacts/media/internal`. Append `-- --legacy` to the test command. Use disposable fixtures only.
- Le test facultatif de l’ancien index attend le simulateur Luna Ultra Desktop sur la boucle locale, TCP 16666 et HTTP 18081, avec `artifacts/media/internal` comme racine. Ajoutez `-- --legacy` à la commande de test. Utilisez uniquement des fichiers de démonstration remplaçables.

## Credits

- [Protocol references and third-party MIT notices / Références et mentions MIT](../NOTICE.txt)
- [Microsoft.Web.WebView2 1.0.3179.45](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3179.45) · [License](third-party/WebView2-LICENSE.txt) · [Notices](third-party/WebView2-NOTICE.txt)
- [Insta360 connection guide / Guide de connexion](https://onlinemanual.insta360.com/lunaultra/en-us/operation-tutorials/connection/phones-tablets)

These third-party notices cover the named components. / Les mentions ci-dessus concernent les composants désignés.
