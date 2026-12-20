# LunaConnect

Utilitaire Windows pour déplacer les médias d’une Insta360 Luna Ultra vers le PC par Wi-Fi. Le logiciel est indépendant d’Insta360. Les essais de compatibilité utilisent des simulateurs.

## Première connexion

1. Si la caméra est neuve, terminer son activation dans l’application mobile Insta360. Fermer la connexion du téléphone.
2. Sur la caméra, activer le Wi-Fi dans Réglages → Paramètres Wi-Fi et relever son réseau et son mot de passe.
3. Dans LunaConnect, ouvrir **Réseaux Wi-Fi de Windows**, sélectionner ce réseau et saisir le mot de passe dans Windows. Windows peut mémoriser le réseau. LunaConnect ne conserve aucun mot de passe.
4. La caméra est détectée sur son réseau habituel. Cliquer sur **Se connecter** si nécessaire. Sur un PC doté d’une seule connexion Wi-Fi, Internet peut être indisponible pendant le transfert.

## Déplacer

Le panneau gauche affiche la destination locale. **Paramètres → Dossier par défaut du PC** définit le dossier à l’ouverture. Le choix initial est le dossier Vidéos de Windows. **Parcourir** et la navigation dans les sous-dossiers changent uniquement la destination courante. L’icône maison rappelle le dossier par défaut.

Le panneau droit permet de filtrer la mémoire interne ou la carte SD. Les vignettes vidéo sont extraites à 10 % du temps de lecture, en privilégiant la version légère LRV quand elle est disponible. L’icône en haut à droite agrandit la vignette. Les originaux sont transférés tels quels, y compris lorsqu’un aperçu est indisponible. Un nombre précédé de + indique des fichiers associés. Survoler le nom pour les consulter.

Sélectionner les médias, cliquer sur **Déplacer vers le PC**, vérifier la destination puis confirmer. Le changement de filtre ou de recherche annule la sélection. Ctrl + K ouvre les commandes, Ctrl + F lance une recherche et F5 actualise la caméra.

## Protection des fichiers

- Un déplacement est traité par groupe de fichiers associés. Un nom déjà pris reçoit un suffixe numérique. Le transfert commence dans un fichier temporaire unique.
- LunaConnect contrôle la taille, calcule le SHA-256 du flux reçu, demande l’écriture sur le disque puis relit la copie et compare son SHA-256. La copie finale reste verrouillée pendant la suppression. La taille et les métadonnées HTTP disponibles sont à nouveau contrôlées avant la commande.
- **Relire aussi l’original sur la caméra** permet une comparaison SHA-256 avec une deuxième lecture complète de la source. Cette option double approximativement le volume transféré. Le mode normal ne dispose pas d’une empreinte fournie directement par le firmware.
- En cas d’échec avant la commande de suppression, l’original est conservé. Une copie complète peut déjà exister sur le PC. Si la caméra ne confirme pas la suppression ou si le fichier reste accessible, le lot s’arrête sans renvoi de la commande. Actualiser et contrôler les deux côtés avant de reprendre.
- Arrêter ou fermer la fenêtre ne rétablit pas les éléments déjà déplacés. Une suppression déjà envoyée est contrôlée avant la fermeture. Éviter de filmer, de changer de carte ou de modifier la galerie pendant le transfert. Pour une première utilisation avec un nouveau firmware, commencer par un clip de test.

## Compatibilité et développement

Windows x64, runtime .NET Desktop 10, WebView2 et commandes ffmpeg et ffprobe installées via WinGet ou disponibles dans PATH. Aucun service Windows, aucune icône de notification. Réglages dans %LOCALAPPDATA%\LunaConnect. L’interface et l’icône sont intégrées à l’exécutable. Les aperçus restent en mémoire.

Le protocole de contrôle UCD2 passe par TCP 6666. La commande 13 liste les médias des deux stockages par pages. Les anciennes galeries HTTP sont aussi prises en charge. Les octets sont lus en HTTP sur le réseau de la caméra, à 192.168.42.1. La commande 12 ne reçoit que des chemins de médias validés de la sélection. Le logiciel ne parcourt pas les autres fichiers système de la caméra.

Depuis PowerShell 7 à la racine du dépôt, avec le SDK .NET 10 et Node.js pour la simulation.

```powershell
.\tools\Icon.ps1
.\tests\Fixtures.ps1
dotnet run --project tests/Checks.csproj -c Release
.\tools\Publish.ps1
.\tests\Ui.ps1
```

Le contrôle visuel local utilise le script de placement de fenêtres de l’environnement de développement. Il démarre une caméra en boucle locale et emploie un dossier d’essai isolé. Pour le contrôle facultatif de compatibilité avec l’ancien index, lancer le simulateur de Luna Ultra Desktop sur 127.0.0.1, ports TCP 16666 et HTTP 18081, avec artifacts/media/internal pour racine. Ajouter `-- --legacy` à la commande des tests.

Références de compatibilité et licences dans [NOTICE.txt](NOTICE.txt). [Guide Insta360](https://onlinemanual.insta360.com/lunaultra/en-us/operation-tutorials/connection/phones-tablets).
