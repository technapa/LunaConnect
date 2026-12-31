# Security and privacy / Sécurité et confidentialité

[English guide](README.md) · [Guide en français](README.fr.md)

## Verification

GitHub Releases is the distribution channel. Windows builds are unsigned. From PowerShell in your download folder, run the command below and compare the entire hash for your ZIP with the matching line in the release’s `SHA256SUMS.txt`. A match checks file integrity. It does not prove publisher identity. If the hash differs or you cannot verify the source, do not run the file.

Les versions Windows distribuées via GitHub Releases ne sont pas signées. Dans PowerShell, depuis le dossier de téléchargement, exécutez la commande ci-dessous. Comparez toute l’empreinte du ZIP à la ligne correspondante de `SHA256SUMS.txt` sur la publication officielle. La comparaison vérifie le fichier sans authentifier son éditeur. Si la valeur diffère ou si la source est incertaine, ne lancez pas l’application.

```powershell
Get-FileHash -Algorithm SHA256 -Path .\LunaConnect-*-win-x64-*.zip
```

[Official releases / Versions officielles](https://github.com/technapa/LunaConnect/releases) · [Microsoft Get-FileHash](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.utility/get-filehash)

## Mac and Linux / Mac et Linux

Verify the archive with `shasum -a 256` on macOS or `sha256sum` on Linux. The Mac app has a local ad hoc signature only, without Developer ID or notarization. Linux packages are unsigned. The operating system handles the Wi-Fi password. If macOS hides the network name, check it in System Settings before confirming. Settings are stored in the user's application data folder. WebKit uses an ephemeral profile.

Vérifiez l’archive avec `shasum -a 256` sous macOS ou `sha256sum` sous Linux. Sur Mac, la signature locale ad hoc n’authentifie pas l’éditeur et l’application n’est pas notariée. Le paquet Linux n’est pas signé. Le système gère le mot de passe Wi-Fi. Si macOS masque le nom du réseau, vérifiez-le dans Réglages Système avant de confirmer. Les préférences sont dans le répertoire de données de l’utilisateur. Le profil WebKit est temporaire.

Keep the destination folder unchanged until the transfer finishes. On Mac and Linux, another process can rename or change a file even while it is open. LunaConnect reopens and hashes the local files just before requesting deletion. No check can protect against a later change.

Ne modifiez pas le dossier de destination pendant le transfert. Sur Mac et Linux, un autre logiciel peut renommer ou modifier un fichier ouvert. LunaConnect rouvre les fichiers locaux et vérifie leur empreinte juste avant la demande de suppression. Une modification ultérieure reste possible.

## Using LunaConnect

After a transfer connection error, LunaConnect keeps one local diagnostic file, `last-transfer-error.json`, in the settings folder. It records the transfer stage, time since media progress and control activity, missed probes, error codes and whether Windows accepted the temporary power and Wi-Fi requests. It contains no media names, storage paths or Wi-Fi identifiers. It is never uploaded automatically.

- Connect only to a camera network you recognize. Your operating system handles the password. LunaConnect uses HTTP and TCP without application-level encryption or independent verification of camera identity. SHA-256 checks the copy. It cannot authenticate the camera.
- Use **Copy** first. For irreplaceable footage, keep a separate backup. Do not record, swap cards or edit the gallery during a transfer. For extra verification, enable a second read from the camera.
- In Full, **Move** rereads the camera and verifies the whole batch before the first deletion. Before each video deletion, it checks the saved files, the segment and proxy metadata, and the camera catalogue again. In MP4-only mode this includes the matched LRV, with no PC copy of that preview. If deletion is unconfirmed, check the PC folder and refresh the camera before doing anything else.
- **Delete** in Full permanently removes the listed camera files, including a uniquely paired LRV, without a local backup. Check names and storage before confirming. If interrupted, refresh the camera before making another selection.
- The app stores preferences, including the default folder, and a WebView2 profile under `%LOCALAPPDATA%\LunaConnect`. It has no built-in upload to a LunaConnect server. A synced or shared destination follows your own storage settings. To reset, close the app and back up any media saved inside that directory before removing its preferences and WebView profile.
- Keep Windows, .NET Desktop, WebView2 and FFmpeg up to date. Never disable Windows security checks to run a download.

## Utiliser LunaConnect

Après une erreur de connexion pendant un transfert, LunaConnect conserve un seul fichier de diagnostic local, `last-transfer-error.json`, dans le dossier des paramètres. Il indique l’étape du transfert, le temps écoulé depuis la dernière progression et les derniers échanges de contrôle, le nombre de demandes sans réponse et les codes d’erreur. Il précise aussi si Windows a accepté les demandes temporaires de maintien en activité et de mode multimédia Wi-Fi. Il ne contient aucun nom de clip, chemin de stockage ou identifiant Wi-Fi. Aucun envoi automatique n’est effectué.

- Connectez-vous uniquement au réseau de votre caméra. Le système gère le mot de passe. Les échanges HTTP et TCP n’ont ni chiffrement applicatif ni vérification indépendante de l’identité de la caméra. Le SHA-256 contrôle la copie. Il ne garantit pas l’identité de la source.
- Commencez par **Copier**. Gardez une sauvegarde séparée des prises irremplaçables. Pendant le transfert, évitez de filmer, de changer de carte ou de modifier la galerie. Vous pouvez activer la seconde lecture sur la caméra.
- Dans Full, **Déplacer** relit la source et vérifie tout le lot avant le premier effacement. Avant chaque suppression vidéo, LunaConnect vérifie de nouveau les copies locales, les métadonnées des segments et des aperçus, puis le catalogue de la caméra. En mode MP4 seul, le LRV associé est aussi supprimé sans copie sur le PC. En cas de doute sur la suppression, contrôlez le dossier du PC et actualisez la caméra avant de reprendre.
- Dans Full, **Supprimer** efface définitivement les fichiers indiqués, y compris le LRV associé sans ambiguïté, sans sauvegarde locale. Vérifiez les noms et le stockage avant confirmation. En cas d’interruption, actualisez la caméra avant une nouvelle sélection.
- Les préférences, dont le dossier par défaut, et le profil WebView2 sont dans `%LOCALAPPDATA%\LunaConnect`. L’application n’intègre aucun envoi vers un serveur LunaConnect. Un dossier synchronisé ou partagé dépend de vos propres réglages. Pour réinitialiser l’application, fermez-la et sauvegardez tout média présent dans ce répertoire avant de supprimer ses préférences et son profil WebView.
- Maintenez Windows, .NET Desktop, WebView2 et FFmpeg à jour. Gardez les protections de Windows actives lors de l’installation.

## Report privately / Signaler en privé

Use **Security → Report a vulnerability** on GitHub if available. Otherwise, ask the maintainer for a private channel without disclosing details publicly. Include the affected version, operating system, camera firmware and impact. Replace personal paths and names with examples. Never include a password, private clip or complete WebView profile. [GitHub reporting guide](https://docs.github.com/en/code-security/how-tos/report-and-fix-vulnerabilities/report-privately).

Si disponible, utilisez **Security → Report a vulnerability** sur GitHub. Sinon, demandez un canal privé au responsable du projet sans publier les détails du problème. Indiquez la version de LunaConnect, celle du système, le micrologiciel et l’impact. Anonymisez les chemins et les noms. Ne transmettez aucun mot de passe, clip privé ou profil WebView complet.
