[**English**](README.md) · [Installer sur Mac](#mac) · [Linux](#linux) · [Windows](#windows) · [Sécurité](SECURITY.md)

![Transfert Wi-Fi depuis l’Insta360 Luna Ultra avec LunaConnect pour Windows, macOS et Linux. Validation sur matériel réel en attente sous Linux.](docs/images/social-fr.png)

# LunaConnect

Je voulais une petite appli toute simple, uniquement pour **transférer les prises de ma Luna Ultra en Wi-Fi vers le dossier de mon choix sur mon ordinateur**.

Repasser chaque fois par l’appli du téléphone, je trouvais ça un peu lourd pour récupérer trois plans. Et tout débrancher pour passer en USB, à la longue, ça m’ennuyait aussi.

Alors j’ai « vibe codé » **LunaConnect**. À gauche, je choisis mon dossier de montage. À droite, je coche les prises qui m’intéressent. Je clique sur **Copier** ou **Déplacer**, et c’est tout.

Et comme la première image ne me dit pas toujours de quoi parle la vidéo, j’ai choisi de prendre la vignette à **10 % du clip**. Sur une vidéo de deux minutes, je vois directement ce que je filmais à la douzième seconde.

Ça correspond à ma façon de travailler. Si ça peut vous servir aussi, je le partage volontiers. Essayez-le, utilisez-le et, si vous avez envie de l’améliorer, le code est là !

— **TechNapa**

**Windows x64 · macOS Apple Silicon · Linux amd64 · Français et anglais · [Licence MIT](LICENSE)**

[Versions sur GitHub](https://github.com/technapa/LunaConnect/releases) · [Compiler soi-même](docs/BUILD.md) · Projet indépendant d’Insta360

| Édition | À choisir pour… |
| --- | --- |
| **Copy** | Copier depuis la mémoire interne ou la carte SD en gardant les originaux. C’est celle que je conseille pour commencer. |
| **Full** | Copier, déplacer avec vérification ou supprimer directement de la caméra. Testez d’abord avec des prises sans importance. |

> **Si vous utilisez Full, passez à la version 1.4.4 avant de déplacer une vidéo.** Les versions précédentes pouvaient demander l’effacement d’une partie de la prise avant d’avoir copié les autres. Pour les images irremplaçables, utilisez **Copy** et gardez une sauvegarde indépendante.

### Créer un dossier de destination

Dans le volet de gauche, ouvrez le dossier parent puis cliquez sur **Nouveau dossier**. Saisissez un nom et appuyez sur **Entrée**. LunaConnect ouvre le nouveau dossier pour les prochains transferts et conserve votre dossier par défaut. Le raccourci est **Ctrl + Maj + N** sous Windows et Linux ou **⌘ + Maj + N** sur Mac.

### Trier les prises avant de les importer

Depuis la version 1.3, chaque vignette indique la date et l’heure inscrites par la caméra dans le nom du fichier, si elles sont valides. Cliquez sur **▶** pour lire le clip en Wi-Fi. Le lecteur privilégie le LRV pour économiser la bande passante. Choisissez **Original** pour voir la vidéo source si votre système prend en charge son format.

Dans **Full**, cochez les prises à écarter, cliquez sur **Supprimer** et vérifiez la liste par stockage. **Supprimer définitivement** efface les fichiers indiqués directement sur la caméra, sans copie sur l’ordinateur. Le LRV associé sans ambiguïté est inclus, même en mode vidéo seule. Les autres fichiers annexes restent sur la caméra. Arrêter un lot ne restaure pas les prises déjà supprimées.

## Premiers pas

### Mac

J’ai testé **LunaConnect Full sur mon Mac Apple Silicon**. Il faut macOS 15 ou ultérieur. Le ZIP inclut .NET et les aperçus utilisent le décodeur vidéo du Mac.

1. Dans les [versions GitHub](https://github.com/technapa/LunaConnect/releases), choisissez le ZIP **macos-arm64** de l’édition **Copy** ou **Full**. Pour le vérifier, ouvrez Terminal, tapez `shasum -a 256` suivi d’une espace, glissez le ZIP dans la fenêtre et appuyez sur Entrée. Comparez l’empreinte obtenue à la ligne du même fichier dans `SHA256SUMS.txt` de cette version.
2. Décompressez le ZIP, glissez **LunaConnect.app** dans **Applications**, puis ouvrez-la par un double-clic. Si elle démarre, passez directement à la connexion Wi-Fi.
3. **Si macOS ne peut pas vérifier l’éditeur ou l’application**, fermez l’alerte. LunaConnect a une signature locale ad hoc, sans certificat Developer ID ni notarisation Apple. Si vous avez vérifié le fichier et faites confiance à sa provenance, ouvrez **Menu Pomme → Réglages Système → Confidentialité et sécurité**. Dans la section **Sécurité**, repérez LunaConnect et cliquez sur **Ouvrir quand même**. Confirmez avec **Ouvrir** et authentifiez-vous si le Mac le demande.
4. Le bouton apparaît pendant environ une heure après la tentative. S’il a disparu, relancez l’application puis revenez dans les réglages. L’autorisation concerne uniquement LunaConnect. Les prochaines ouvertures se font par double-clic. [Procédure d’Apple](https://support.apple.com/fr-fr/guide/mac-help/mh40616/mac)

> **Arrêtez-vous** si l’empreinte diffère ou si macOS indique que l’application est endommagée ou malveillante. Ne désactivez pas Gatekeeper. [Comprendre les alertes de macOS](https://support.apple.com/fr-fr/102445)

**Connexion Wi-Fi.** Rejoignez le réseau de la Luna Ultra dans les réglages Wi-Fi du Mac. Autorisez l’accès au réseau local si macOS le demande. Vérifiez le nom du réseau avant de confirmer dans LunaConnect. Choisissez un dossier à gauche et essayez **Copier** sur un premier clip.

### Linux

Le paquet **linux-amd64** inclut .NET. Le gestionnaire de paquets installe FFmpeg pour les aperçus. [Installation sur Debian et Ubuntu](docs/Desktop.md#français)

> **Linux · À confirmer sur matériel réel.** Les tests ont été réalisés sous Ubuntu via WSL avec une caméra simulée. La connexion Wi-Fi, la copie et le déplacement restent à confirmer sur un ordinateur sous Linux avec une vraie Luna Ultra.

### Windows

Les archives Windows sont **non signées**. Dans la rubrique Releases, vérifiez l’empreinte du ZIP avec [le guide de vérification](SECURITY.md#verification), puis extrayez-le dans un dossier et ouvrez `LunaConnect.exe`. En l’absence d’archive publiée, utilisez le guide de compilation.

1. **Préparez le PC.** Installez le [runtime .NET Desktop 10 pour Windows x64](https://dotnet.microsoft.com/fr-fr/download/dotnet/10.0) et [WebView2 Runtime](https://developer.microsoft.com/fr-fr/microsoft-edge/webview2/). Pour les vignettes, installez [FFmpeg](https://ffmpeg.org/download.html) avec `ffmpeg` et `ffprobe` dans le PATH. Choisissez votre langue au premier démarrage.
2. **Connectez le PC à la caméra.** Si nécessaire, terminez l’activation dans l’application Insta360, puis déconnectez le téléphone. Activez le Wi-Fi de la caméra. Dans LunaConnect, ouvrez **Réseaux Wi-Fi de Windows** et saisissez le mot de passe de la caméra dans Windows. Vérifiez le nom du réseau dans la demande de connexion. Si la galerie ne s’ouvre pas, cliquez sur **Se connecter**. L’accès à Internet peut être interrompu pendant le transfert.
3. **À gauche, choisissez votre dossier.** Utilisez **Parcourir…** pour cette session ou **Paramètres → Dossier par défaut du PC** pour vos prochains imports. L’icône maison vous ramène au dossier enregistré.
4. **À droite, sélectionnez un clip.** Agrandissez l’aperçu avec l’icône en haut à droite de la vignette. Commencez par **Copier** et relisez le résultat sur le PC avant d’utiliser **Déplacer vers le PC**.

[![Dossier du PC à gauche et galerie de la Luna Ultra à droite. Le clip de la carte SD est sélectionné avec son LRV.](docs/images/fr-light.png)](docs/images/fr-light.png)

*Captures réelles de LunaConnect Full sous Windows avec une caméra simulée et des paysages de démonstration générés par IA. Le comportement peut varier selon le micrologiciel de la caméra.*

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

LunaConnect enregistre chaque fichier sous un nom temporaire dans le dossier choisi. Une fois les données écrites sur le disque, il relit la copie et compare sa taille et son empreinte SHA-256 à celles du flux reçu. Si une copie du même nom, éventuellement numérotée, existe déjà, LunaConnect ne la réutilise qu’après comparaison des empreintes complètes. Un contenu différent reçoit un autre nom, sans écrasement. Pour ajouter une deuxième lecture complète en Wi-Fi aux copies, activez **Paramètres → Vérification du transfert → Relire aussi l’original sur la caméra**.

**Pendant le transfert**, LunaConnect continue à envoyer un signal de présence. Si la caméra transmet la vidéo mais tarde à répondre aux commandes, la copie et sa vérification continuent. Après un délai de réponse dépassé, LunaConnect attend une nouvelle réponse valide et revérifie les fichiers avant toute suppression. Si la caméra reste silencieuse, le déplacement s’arrête. Le clip et son LRV restent sur la caméra et la copie vérifiée reste dans le dossier choisi.

Sous Windows, LunaConnect demande au système de rester éveillé et au pilote Wi-Fi d’utiliser son mode multimédia si disponible. Ces demandes prennent fin après le lot, y compris en cas d’arrêt ou d’erreur. L’écran peut s’éteindre normalement.

**En cas de coupure**, LunaConnect tente jusqu’à trois nouvelles lectures tant que la session reste valide. Si la caméra ignore la demande de reprise, la lecture repart du début. Si la session est perdue, gardez LunaConnect ouvert, reconnectez la caméra, vérifiez son réseau et relancez le transfert du clip vers le même dossier. L’application peut conserver un seul téléchargement interrompu jusqu’à sa fermeture. Elle relit intégralement la source pour vérifier une copie reprise. Un déplacement doit être confirmé de nouveau après une reconnexion.

Dans Full, le déplacement copie et vérifie **tout le lot** avant le premier effacement. La deuxième lecture est systématique. Si une copie échoue ou si vous arrêtez la copie, les originaux restent sur la caméra.

**Vidéos découpées.** La Luna peut associer plusieurs MP4 à un même enregistrement. Pour déplacer ou supprimer un enregistrement, sélectionnez toutes ses parties. Si des segments manquent à la sélection ou si les métadonnées ne permettent pas de vérifier les liens, LunaConnect bloque la suppression et garde les copies vérifiées. Utilisez **Copier** pour importer une partie seule. Une suppression directe, confirmée séparément, ne crée aucune copie.

LunaConnect contrôle de nouveau le catalogue avant chaque suppression vidéo. **Si la suppression reste incertaine, vérifiez les deux emplacements avant de reprendre.** LunaConnect ne renvoie pas automatiquement la demande. Arrêter le nettoyage ne rétablit pas les enregistrements déjà supprimés.

| [Galerie en mode sombre](docs/images/fr-dark.png) | [Confirmation avant suppression](docs/images/confirm.png) |
| --- | --- |
| [![Galerie française en mode sombre](docs/images/fr-dark.png)](docs/images/fr-dark.png) | [![La confirmation distingue le MP4 transféré du LRV supprimé sans copie](docs/images/confirm.png)](docs/images/confirm.png) |

**Raccourcis** · `Ctrl+F` rechercher · `Ctrl+K` commandes · `F5` actualiser. Changer de recherche ou de filtre de stockage annule la sélection.

Utilisez uniquement le Wi-Fi de votre caméra. Le protocole local repose sur HTTP et TCP sans chiffrement applicatif. [Confidentialité et signalement](SECURITY.md) · [Compatibilité et crédits](docs/BUILD.md#credits) · [English guide](README.md)
