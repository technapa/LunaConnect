[**English**](README.md) · [Premiers pas](#premiers-pas) · [Compilation Windows](docs/BUILD.md) · [Sécurité](SECURITY.md)

![LunaConnect pour Windows. Transfert Wi-Fi depuis l’Insta360 Luna Ultra vers le PC.](docs/images/social-fr.png)

# LunaConnect

Comment retrouver la descente à VTT parmi tous les fichiers `VID_…` de la journée ? LunaConnect affiche une image prise à **10 % de chaque vidéo**. Pour un clip de deux minutes, vous voyez ce qui se passe à la douzième seconde.

Parcourez la **mémoire interne et la carte SD** dans la même galerie. Choisissez un dossier sur votre PC, puis copiez vos prises ou déplacez-les après vérification. Le transfert se fait directement en Wi-Fi, sans première association USB, sans passer par le téléphone et sans compte LunaConnect.

**Windows x64 · Français et anglais · Version 1.1.1**

Projet indépendant d’Insta360. Pour le moment, [la compilation à partir des sources](docs/BUILD.md) permet d’essayer l’application. Le téléchargement direct de l’exécutable sera proposé après validation.

## Premiers pas

1. **Préparez le PC.** Installez le [runtime .NET Desktop 10 pour Windows x64](https://dotnet.microsoft.com/fr-fr/download/dotnet/10.0) et [WebView2 Runtime](https://developer.microsoft.com/fr-fr/microsoft-edge/webview2/). Pour les vignettes, installez [FFmpeg](https://ffmpeg.org/download.html) avec `ffmpeg` et `ffprobe` dans le PATH. Choisissez votre langue au premier démarrage.
2. **Connectez le PC à la caméra.** Si nécessaire, terminez l’activation dans l’application Insta360, puis déconnectez le téléphone. Activez le Wi-Fi de la caméra. Dans LunaConnect, ouvrez **Réseaux Wi-Fi de Windows** et saisissez le mot de passe de la caméra dans Windows. Si la galerie ne s’ouvre pas, cliquez sur **Se connecter**. L’accès à Internet peut être interrompu pendant le transfert.
3. **À gauche, choisissez votre dossier.** Utilisez **Parcourir…** pour cette session ou **Paramètres → Dossier par défaut du PC** pour vos prochains imports. L’icône maison vous ramène au dossier enregistré.
4. **À droite, sélectionnez un clip.** Agrandissez l’aperçu avec l’icône en haut à droite de la vignette. Commencez par **Copier** et relisez le résultat sur le PC avant d’utiliser **Déplacer vers le PC**.

[![Dossier du PC à gauche et galerie de la Luna Ultra à droite. Le clip de la carte SD est sélectionné avec son LRV.](docs/images/fr-light.png)](docs/images/fr-light.png)

*Captures réelles de LunaConnect sous Windows avec une caméra simulée et des paysages de démonstration générés par IA. Le comportement peut varier selon le micrologiciel de la caméra.*

## Que reste-t-il sur la caméra ?

Un **.LRV** est une version légère de la vidéo qui facilite les aperçus. Si vous montez vos images à partir des originaux, le MP4 suffit. Si votre logiciel utilise les aperçus de la caméra, emportez aussi le LRV.

| Action pour un clip avec son LRV | Sur le PC | Sur la caméra |
| --- | --- | --- |
| Copier · Vidéo seule | MP4 | MP4 + LRV |
| Copier · Vidéo + LRV | MP4 + LRV | MP4 + LRV |
| Déplacer · Vidéo seule | MP4 | Aucun des deux |
| Déplacer · Vidéo + LRV | MP4 + LRV | Aucun des deux |

> **Déplacer le MP4 seul supprime aussi son LRV de la caméra sans le copier sur le PC.** La confirmation en indique le nombre. Dans ce mode, un LRV isolé ou dont l’association est ambiguë reste sur la caméra.

Pour récupérer aussi les autres fichiers reconnus, par exemple les sous-titres du clip, choisissez **Tous les fichiers du clip**. Les paires photo JPG et RAW restent groupées. Les extensions sous la vignette indiquent ce qui sera transféré.

## Comment la copie est-elle vérifiée ?

LunaConnect enregistre chaque fichier sous un nom temporaire dans le dossier choisi. Une fois les données écrites sur le disque, il relit la copie et compare sa taille et son empreinte SHA-256 à celles du flux reçu. Un suffixe numérique protège les fichiers de même nom. Pour une deuxième lecture complète en Wi-Fi, activez **Paramètres → Vérification du transfert → Relire aussi l’original sur la caméra**.

La suppression n’est demandée qu’après vérification des fichiers à transférer pour ce clip. **Si la suppression reste incertaine, vérifiez les deux emplacements avant de reprendre.** LunaConnect ne renvoie pas automatiquement la demande. Arrêter un lot ne rétablit pas les clips déjà déplacés.

| [Galerie en mode sombre](docs/images/fr-dark.png) | [Confirmation avant suppression](docs/images/confirm.png) |
| --- | --- |
| [![Galerie française en mode sombre](docs/images/fr-dark.png)](docs/images/fr-dark.png) | [![La confirmation distingue le MP4 transféré du LRV supprimé sans copie](docs/images/confirm.png)](docs/images/confirm.png) |

**Raccourcis** · `Ctrl+F` rechercher · `Ctrl+K` commandes · `F5` actualiser. Changer de recherche ou de filtre de stockage annule la sélection.

Utilisez uniquement le Wi-Fi de votre caméra. Le protocole local repose sur HTTP et TCP sans chiffrement applicatif. [Confidentialité et signalement](SECURITY.md) · [Compatibilité et crédits](docs/BUILD.md#credits) · [English guide](README.md)
