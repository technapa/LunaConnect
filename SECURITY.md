# Security and privacy / Sécurité et confidentialité

[English guide](README.md) · [Guide en français](README.fr.md)

## Verification

GitHub Releases is the distribution channel. Windows builds are unsigned. From PowerShell in your download folder, run the command below and compare the entire hash for your ZIP with the matching line in the release’s `SHA256SUMS.txt`. A match checks file integrity. It does not prove publisher identity. If the hash differs or you cannot verify the source, do not run the file.

Les versions Windows distribuées via GitHub Releases ne sont pas signées. Dans PowerShell, depuis le dossier de téléchargement, exécutez la commande ci-dessous. Comparez toute l’empreinte du ZIP à la ligne correspondante de `SHA256SUMS.txt` sur la publication officielle. La comparaison vérifie le fichier sans authentifier son éditeur. Si la valeur diffère ou si la source est incertaine, ne lancez pas l’application.

```powershell
Get-FileHash -Algorithm SHA256 -Path .\LunaConnect-*-win-x64-*.zip
```

[Official releases / Versions officielles](https://github.com/technapa/LunaConnect/releases) · [Microsoft Get-FileHash](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.utility/get-filehash)

## Using LunaConnect

- Connect only to a camera network you recognize. Windows handles the password. LunaConnect uses HTTP and TCP without application-level encryption or independent verification of camera identity. SHA-256 checks the copy. It cannot authenticate the camera.
- Use **Copy** first. For irreplaceable footage, keep a separate backup. Do not record, swap cards or edit the gallery during a transfer. For extra verification, enable a second read from the camera.
- In Full, **Move** always rereads the camera and permanently deletes files after verification for each clip. In MP4-only mode this includes the matched LRV, with no PC copy of that preview. If deletion is unconfirmed, check the PC folder and refresh the camera before doing anything else.
- The app stores preferences, including the default folder, and a WebView2 profile under `%LOCALAPPDATA%\LunaConnect`. It has no built-in upload to a LunaConnect server. A synced or shared destination follows your own storage settings. To reset, close the app and back up any media saved inside that directory before removing its preferences and WebView profile.
- Keep Windows, .NET Desktop, WebView2 and FFmpeg up to date. Never disable Windows security checks to run a download.

## Utiliser LunaConnect

- Connectez-vous uniquement au réseau de votre caméra. Windows gère le mot de passe. Les échanges HTTP et TCP n’ont ni chiffrement applicatif ni vérification indépendante de l’identité de la caméra. Le SHA-256 contrôle la copie. Il ne garantit pas l’identité de la source.
- Commencez par **Copier**. Gardez une sauvegarde séparée des prises irremplaçables. Pendant le transfert, évitez de filmer, de changer de carte ou de modifier la galerie. Vous pouvez activer la seconde lecture sur la caméra.
- Dans Full, **Déplacer** relit systématiquement la source et supprime définitivement les fichiers après vérification de chaque clip. En mode MP4 seul, le LRV associé est aussi supprimé sans copie sur le PC. En cas de doute sur la suppression, contrôlez le dossier du PC et actualisez la caméra avant de reprendre.
- Les préférences, dont le dossier par défaut, et le profil WebView2 sont dans `%LOCALAPPDATA%\LunaConnect`. L’application n’intègre aucun envoi vers un serveur LunaConnect. Un dossier synchronisé ou partagé dépend de vos propres réglages. Pour réinitialiser l’application, fermez-la et sauvegardez tout média présent dans ce répertoire avant de supprimer ses préférences et son profil WebView.
- Maintenez Windows, .NET Desktop, WebView2 et FFmpeg à jour. Gardez les protections de Windows actives lors de l’installation.

## Report privately / Signaler en privé

Use **Security → Report a vulnerability** on GitHub if available. Otherwise, ask the maintainer for a private channel without disclosing details publicly. Include the affected version, Windows version, camera firmware and impact. Replace personal paths and names with examples. Never include a password, private clip or complete WebView profile. [GitHub reporting guide](https://docs.github.com/en/code-security/how-tos/report-and-fix-vulnerabilities/report-privately).

Si disponible, utilisez **Security → Report a vulnerability** sur GitHub. Sinon, demandez un canal privé au responsable du projet sans publier les détails du problème. Indiquez la version de LunaConnect, celle de Windows, le micrologiciel et l’impact. Anonymisez les chemins et les noms. Ne transmettez aucun mot de passe, clip privé ou profil WebView complet.
