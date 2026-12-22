# OpenCode Skin — injecteur d'apparence pour OpenCode Desktop

Personnalise l'apparence d'**OpenCode Desktop** (police, couleurs, arrondis, couleurs du code)
avec un aperçu en direct et une application à chaud, sans redémarrer l'application.

![Aperçu de l'injecteur](docs/apercu.png)

## Ce que ça fait

- **Aperçu en direct** d'une fenêtre OpenCode miniature qui réagit à chaque réglage.
- **Couleurs** : fond, panneaux, texte, accent, bordures.
- **Fond d'écran** : images locales (PNG, JPG, WEBP, BMP, GIF) **et vidéos** (MP4, M4V, WEBM, MOV, OGV) avec **diaporama**, ordre aléatoire, **transitions animées**, voile de lisibilité, flou et opacité des panneaux. Le fond est **étiré pour remplir tout l'écran**, sans recadrage.
- **Personnage animé** dans la barre de saisie : suit le modèle choisi (DeepSeek, GLM, Big Pickel), change d'animation quand OpenCode travaille, s'adapte au nombre de lignes et peut être retiré.
- **Typographie** : police d'interface, police du code, taille du texte.
- **Arrondis** des coins.
- **Palettes de code** : automatique (dérivée de l'accent), GitHub, Nord, Dracula, Tokyo Night.
- **11 pré-réglages** prêts à l'emploi (Nuit, Amoled, Nord, Dracula, Tokyo, Matrix, Rose Pine, Gruvbox, Clair, Papier, Brume).
- **CSS personnalisé** pour les cas particuliers.
- Le thème est **appliqué à chaud** dans OpenCode, sans redémarrage, dès que l'injecteur est connecté.
- **Injection permanente** : reconnexion automatique, réinjection après rechargement d'OpenCode, préparation automatique de `app.asar` quand OpenCode est fermé.
- **Lancement normal d'OpenCode** : une fois le mode injection activé, ouvrir OpenCode depuis son raccourci habituel suffit — le thème et le fond d'écran s'appliquent tout seuls.
- **Mises à jour d'OpenCode bloquées** : l'updater intégré est neutralisé (aucune mise à jour proposée ni installée) et l'installateur déjà téléchargé est supprimé.
- **Menus corrigés** : les listes déroulantes du paramétrage s'ouvrent en accordéon, et les sous-menus du menu hamburger d'OpenCode (Fichier, Édition, Affichage…) ne se superposent plus quand on passe de l'un à l'autre.
- **Favoris** : une étoile sur chaque session (liste de l'accueil et en-tête de la conversation) et un onglet **★ Favoris** en haut de l'accueil qui regroupe les sessions favorites par projet. Les projets favoris sont épinglés en tête de la liste des projets. Les favoris sont conservés d'une session à l'autre.
- **Icône d'OpenCode Desktop** : remplace l'icône d'OpenCode (raccourcis Windows, barre des tâches et fenêtres ouvertes) par une image ICO, PNG, JPG, BMP ou GIF convertie en icône multi-tailles ; l'icône d'origine se rétablit en un clic.
- **Télécommande téléphone** : depuis un téléphone sur le **même réseau local**, ouvre une petite page web protégée par **code PIN à 6 chiffres** (adresse + QR code dans les réglages). Tu peux y lancer une demande sur **une ou plusieurs sessions**, suivre les réponses en direct (Markdown, blocs de code avec bouton Copier), filtrer les sessions, conserver brouillon et cibles, changer de session, **choisir le modèle d'IA**, **importer des fichiers ou documents** dans la session active, **répondre aux questions à choix multiples** ou les **refuser**, avec alertes vibration/son, titre dynamique et bandeau hors ligne.
- **Version portable d'OpenCode** : détecte automatiquement le paquet portable (dossier `app\OpenCode.exe` + `profile\`) ou laisse choisir le lanceur/dossier dans l'onglet **Système** ; le profil isolé, le port d'injection et le lancement sont gérés comme pour l'installation classique.
- **Mode portable** : en plaçant un fichier marqueur `portable` à côté de l'exécutable, la configuration et les GIF sont stockés dans un dossier `data` voisin de l'exe — rien n'est écrit dans `%APPDATA%`.
- **Icône de notification** + raccourci clavier global **Ctrl+Alt+O** pour rouvrir le paramétrage.
- **Icône dédiée** (fenêtre de code repeinte au rouleau) dans l'exécutable, la fenêtre de paramétrage et la zone de notification.
- **Raccourci « invisible »** (icône transparente) et **démarrage avec Windows** pour garder l'injection active.

## Pré-requis

- Windows 10/11.
- OpenCode Desktop installé (`%LOCALAPPDATA%\Programs\ai.opencode.desktop`).
- .NET 8 Desktop Runtime.

## Utilisation

1. Lance **`Démarrer OpenCode Skin.bat`** (ou `dist\OpenCodeSkin.exe`).
2. Si le bandeau *« Mode injection inactif »* apparaît, clique sur **« Activer le mode injection »**.
   - OpenCode doit être fermé : l'injecteur le ferme lui-même.
   - Une sauvegarde `app.asar.ocx-backup` est créée automatiquement.
3. Après l'activation initiale, tu peux ouvrir OpenCode normalement depuis son raccourci. Tant que OpenCode Skin reste ouvert, il le détecte, établit la connexion automatiquement et applique le thème. Si OpenCode tournait déjà avant l'activation (donc sans le canal de debug), une notification te demande de le fermer et de le rouvrir ; le bouton **« Appliquer à OpenCode »** permet aussi de le relancer.
4. Le panneau de réglages est organisé en onglets (**Apparence**, **Fond d'écran**, **Icône**, **Téléphone**, **Système**) ; les boutons **Appliquer à OpenCode** et **Réinitialiser** restent toujours visibles en bas du panneau. Modifie les couleurs, la police, les arrondis : l'aperçu et OpenCode se mettent à jour en direct. Les listes déroulantes s'ouvrent en accordéon : ouvrir l'une referme automatiquement la précédente. Dans OpenCode, les sous-menus du menu hamburger (Fichier, Édition, Affichage…) se comportent de la même façon : passer d'un onglet à l'autre referme le volet précédent.
5. Pour un fond d'écran : coche **« Activer un fond d'écran »**, clique sur **« Ajouter des images / vidéos… »**, puis choisis une image ou une vidéo dans la **galerie défilante** (vignettes cliquables, croix pour retirer) et règle le diaporama (durée, ordre aléatoire), la **transition**, le voile, le flou et l'opacité des panneaux.
6. Les réglages sont sauvegardés dans `%APPDATA%\OpenCodeSkin\skin.json` et rechargés au prochain démarrage (ou dans `data\skin.json` à côté de l'exe en **mode portable**, voir plus bas).

> Si `dist\OpenCodeSkin.exe` est absent (archive du code sans compilation), `Démarrer OpenCode Skin.bat` compile l'application automatiquement quand le **SDK .NET 8** est installé. Sinon, il indique où récupérer l'exécutable déjà compilé (archive `OpenCodeSkin-win-x64` des GitHub Actions) et où le placer.

> OpenCode Skin doit rester ouvert (fenêtre ou zone de notification) pour surveiller les ouvertures d'OpenCode et appliquer le thème.

## Injection permanente, raccourcis et démarrage

- **Réinjection automatique** : toutes les 4 secondes, l'injecteur vérifie que le thème est toujours présent dans OpenCode. S'il a disparu (rechargement, navigation), il le réinjecte. Si la connexion tombe, il se reconnecte. Si tu fermes la fenêtre d'OpenCode (l'application reste dans la zone de notification) puis que tu la rouvres, il se rattache automatiquement à la nouvelle page et réapplique le thème.
- **Lancement habituel d'OpenCode** : une fois le mode injection préparé, l'injecteur déclare le canal de debug au niveau de Windows (`OPENCODE_DESKTOP_REMOTE_DEBUGGING_PORT`, sur un port local libre). Ouvrir OpenCode depuis son raccourci normal (menu Démarrer, Bureau, barre des tâches) suffit alors : la connexion se fait en quelques secondes et le thème s'applique, sans ouvrir le paramétrage. Si OpenCode était déjà ouvert avant l'activation, il suffit de le redémarrer une fois.
- **Préparation automatique** : au démarrage, si OpenCode est fermé et n'est pas encore préparé, `app.asar` est patché sans intervention (case **« Préparer OpenCode automatiquement »**).
- **Lancer avec Windows** : dès que l'injection permanente est active, un raccourci `OpenCode Skin` est ajouté au dossier Démarrage de Windows. L'application démarre alors en arrière-plan, dans la zone de notification : aucune fenêtre n'apparaît (pas même un flash noir). Décocher **« Lancer avec Windows (injection permanente) »** supprime le raccourci et empêche sa recréation.
- **Raccourci invisible** : le bouton **« Créer le raccourci invisible (paramétrage) »** crée un raccourci sur le Bureau et dans le menu Démarrer, avec une **icône entièrement transparente**, qui ouvre le paramétrage (et réveille l'instance déjà lancée).
- **Raccourci clavier global** : `Ctrl+Alt+O` rouvre le paramétrage même quand la fenêtre est masquée.
- **Fenêtre discrète** : la fenêtre de paramétrage n'apparaît pas dans **Alt+Tab** ni dans la barre des tâches (elle se comporte comme une fenêtre d'outil). Le bouton de réduction la range dans la zone de notification ; `Ctrl+Alt+O` ou un double-clic sur l'icône la rappelle.
- Pour quitter complètement : clic droit sur l'icône de notification → **Quitter**.

> Le fond coloré d'OpenCode est automatiquement neutralisé quand un fond d'écran est actif, sinon il recouvrirait l'image ou la vidéo. Les panneaux deviennent translucides selon le réglage **« Opacité des panneaux »**.

## Version portable d'OpenCode

OpenCode Skin prend en charge les paquets portables d'OpenCode (par exemple `C:\Users\Eleve\Documents\OpenCode-Portable\OpenCode 2.2.7 Portable`, ou une copie sur clé USB).

- **Détection automatique** : un dossier `OpenCode-Portable` placé dans `Documents` ou à côté de l'injecteur est reconnu, ainsi que le dossier indiqué par la variable `OPENCODE_DESKTOP_TEST_ROOT` du lanceur portable.
- **Choix manuel** : onglet **Système** → **Installation d'OpenCode** → **Choisir une installation…**. Sélectionne le lanceur (`OpenCode 2.2.7 Portable.exe`), `app\OpenCode.exe`, le dossier du paquet portable ou son dossier parent : le skin retrouve tout seul `app\OpenCode.exe` et `profile\`. Le choix est conservé dans `skin.json` (`OpenCodePath`). **Détection automatique** revient à la recherche automatique.
- **Profil isolé** : le skin lit le port d'injection dans `profile\session\DevToolsActivePort` et lance `app\OpenCode.exe` avec `OPENCODE_DESKTOP_TEST_ROOT=<paquet>\profile`, exactement comme le lanceur portable.
- **Sans toucher à l'installation classique** : les processus sont distingués par leur chemin ; fermer ou relancer la version portable ne ferme pas l'installation classique, et inversement. Ferme quand même l'OpenCode classique avant de lancer la version portable : les deux partagent le même service de fond OpenCode et ne peuvent pas tourner en même temps.
- Si le paquet portable intègre déjà son propre fond d'écran natif, choisis l'un des deux fonds (natif ou celui d'OpenCode Skin) pour éviter qu'ils se superposent.

## Fond d'écran, diaporama et transitions

Images et vidéos se mélangent dans la même galerie et le même diaporama. Une vignette **▶ vidéo** signale les vidéos, qui sont lues **en boucle et sans son**, étirées pour remplir l'écran. Pendant le chargement d'une vidéo, l'image précédente reste affichée en poster.

Les images sont encodées en `data:` URI et injectées directement. Une vidéo serait trop lourde pour cette méthode : elle est servie par un **petit serveur HTTP local** (`127.0.0.1`, port libre choisi au démarrage) qui gère les requêtes *Range* nécessaires à la lecture et à la boucle. Rien n'est exposé sur le réseau : seul le PC local peut lire le fichier, et le serveur s'arrête avec l'application.

Chaque changement de fond peut être animé. Le réglage **« Transition entre les fonds »** propose :

| Effet | Rendu |
|---|---|
| **Fondu enchaîné** (défaut) | l'ancien fond s'efface pendant que le nouveau apparaît |
| **Fondu au noir** | l'ancien fond s'assombrit jusqu'au fond, puis le nouveau émerge |
| **Zoom avant** | le nouveau fond arrive légèrement agrandi et se stabilise |
| **Glissement latéral** | le nouveau fond glisse par-dessus l'ancien, qui s'efface en sortant |
| **Coupe franche** | changement instantané, sans animation |
| **Aléatoire à chaque fond** | un effet animé est tiré pour chaque nouveau fond (jamais la coupe franche) |

La **durée de la transition** se règle de 200 ms à 4 s. L'option **« Zoom lent (Ken Burns) »** ajoute un très léger zoom continu sur l'image affichée (désactivé avec les effets *Zoom* et *Glissement*, qui utilisent déjà la mise à l'échelle ; sans effet sur les vidéos).

Les transitions sont rendues par deux calques CSS superposés (`html::before` pour le nouveau fond, `html::after` pour le précédent). Chaque effet anime **les deux** calques : le nouveau fond entre pendant toute la durée, l'ancien reste en place puis s'efface sur la fin. Le fondu reste donc visible quel que soit l'ordre de peinture réel des pseudo-éléments, et l'ancien fond finit toujours par disparaître. Ces calques sont injectés dans une feuille de style séparée : la réinjection périodique du thème (toutes les 4 s) ne rejoue donc jamais l'animation en cours. De même, un changement de réglage pendant une transition ne réécrit plus les couches : l'animation va jusqu'au bout de la durée choisie.

Pour les vidéos, une couche dédiée (`#ocx-wall-video`, au-dessus des calques d'image) contient **deux éléments `<video>`** qui alternent : le nouveau démarre et apparaît pendant que l'ancien s'efface, ce qui donne le même fondu enchaîné. Le voile et le flou sont appliqués à cette couche, donc ils restent corrects même sans image en poster.

## Personnage dans la barre de saisie

Un personnage animé est posé sur le haut de la barre de saisie d'OpenCode (ses pieds reposent sur le bloc, il peut dépasser au-dessus sans être rogné) :

- il utilise l'animation **idle** au repos et l'animation **working** pendant qu'OpenCode travaille (bouton « Arrêter ») ;
- en mode **Automatique**, il suit le modèle sélectionné dans OpenCode : **DeepSeek**, **GLM** (y compris les modèles **BEAM**) ou **Big Pickel** ;
- il est transparent (pas de cadre) et mesure 192 px, puis grandit de 24 px par ligne de ta demande, jusqu'à 288 px ;
- survole-le et clique sur le **×** pour le retirer, ou décoche **« Afficher un personnage quand j'écris »** dans les réglages pour le désactiver complètement.

Les GIF sont embarqués dans l'exécutable puis extraits dans `%APPDATA%\OpenCodeSkin\chan` (ou `data\chan` en mode portable) au premier lancement. Tu peux les remplacer par les tiens en gardant les mêmes noms (`deepseek-chan-idle.gif`, `deepseek-chan-working.gif`, `glm-…`, `bigpickel-…`), puis relancer OpenCode Skin. Une nouvelle version de l'application rafraîchit les GIF embarqués (les tiens sont donc à recopier après une mise à jour).

## Télécommande depuis le téléphone

Dans les réglages, coche **« Activer le contrôle depuis le téléphone »** (section *Télécommande téléphone*). L'application affiche alors :

- l'**adresse** à ouvrir sur le téléphone (par exemple `http://192.168.1.42:8787/`) et un **QR code** à scanner. L'adresse choisie est celle de la carte Wi-Fi ou Ethernet connectée au réseau (celle qui a une passerelle) : les cartes virtuelles comme VirtualBox, Hyper-V, WSL ou un VPN sont ignorées ;
- un **code PIN à 6 chiffres**, généré automatiquement (bouton **« Nouveau PIN »** pour en changer, **« Copier l'adresse »** pour copier l'URL).

Le serveur n'écoute que sur le **réseau local** : seules les adresses privées (192.168.x.x, 10.x.x.x, 172.16–31.x.x, lien-local, localhost) sont acceptées, il n'y a **aucun tunnel**. Le téléphone doit donc être connecté au même Wi-Fi ou réseau que le PC. Le code PIN est obligatoire : après 5 essais faux, l'adresse est bloquée 30 secondes. Une session reste ouverte 12 heures (cookie `HttpOnly`), puis le PIN est redemandé ; le bouton **« Verrouiller »** de la page ferme la session immédiatement.

Depuis la page du téléphone :

- **Sessions** : liste des onglets ouverts dans OpenCode, avec leur activité (● en cours). Touche une session pour l'afficher dans OpenCode. Coche une ou plusieurs cases pour envoyer la même demande à plusieurs sessions à la fois (la session d'origine est remise au premier plan après l'envoi ; une session occupée est signalée et ignorée). Un champ **filtrer** et un bouton **Tout cocher / Tout décocher** facilitent la sélection ; le filtre et les cibles cochées sont mémorisés sur le téléphone.
- **Conversation** : suit les derniers messages de la session active (rafraîchissement automatique toutes les 2 secondes). Le Markdown est rendu (titres, listes, liens, tableaux, gras, code en ligne) et les blocs de code ont un bouton **Copier** (avec repli compatible HTTP local). Si tu as remonté dans la conversation, un bouton **↓ Nouveaux messages** apparaît ; ton brouillon de demande est conservé même après rechargement de la page.
- **Questions** : quand OpenCode pose une question à choix multiples, elle apparaît en priorité en haut de la conversation (avec défilement et flash). Touche une ou plusieurs réponses puis **Valider** ; une réponse libre s'écrit dans le champ prévu. Le bouton **Refuser** ferme la question en attente.
- **Modèle d'IA** : la barre du composeur affiche le modèle courant ; touche-la pour ouvrir la liste des modèles proposés (avec recherche) et en choisir un autre. La sélection s'applique immédiatement dans OpenCode Desktop.
- **Fichiers et documents** : le bouton **📎 Joindre** ouvre le sélecteur de fichiers du téléphone (plusieurs fichiers acceptés, images ou documents, 20 Mo maximum par fichier et 12 pièces jointes au total). Chaque fichier est transféré au PC et ajouté aux pièces jointes du composeur d'OpenCode ; les pastilles affichent les fichiers joints et permettent de les retirer. Les pièces jointes partent avec le message vers la **session active** uniquement (retire une éventuelle sélection multiple avant d'envoyer).
- **Demande** : écris ton message en bas puis **Envoyer** (ou `Ctrl+Entrée`). Pendant qu'OpenCode travaille, le bouton **Arrêter** permet d'interrompre la réponse.
- **Alertes et hors ligne** : vibration et son (Web Audio) quand une question arrive ou qu'une réponse se termine, titre d'onglet dynamique, bouton **🔔 / 🔕** pour couper les alertes. Un bandeau signale si le PC est injoignable ou si OpenCode Desktop n'est pas connecté.

La page est autonome (HTML/CSS/JS embarqués dans l'exécutable), compressée en gzip et ne charge aucune ressource externe. Le port par défaut est **8787** ; s'il est occupé, le suivant libre est utilisé et l'adresse affichée est mise à jour. Le serveur redémarre automatiquement au lancement de l'application si l'option est restée cochée. Les tentatives HTTPS (qui feraient attendre le navigateur) sont fermées immédiatement ; les chargements de page et les requêtes lentes sont journalisés dans `remote.log` (dossier de configuration).

> Le code PIN circule en clair sur le réseau local (HTTP sans TLS) : réserve cet usage à un réseau domestique de confiance et ne redirige pas le port sur Internet.

## Icône d'OpenCode Desktop

La section **« Icône d'OpenCode »** des réglages remplace l'icône d'OpenCode Desktop sans toucher à celle d'OpenCode Skin :

1. clique sur **« Choisir une icône… »** et sélectionne une image **ICO, PNG, JPG, BMP ou GIF** ;
2. l'image est convertie en icône multi-tailles (16 à 256 px), enregistrée dans `%APPDATA%\OpenCodeSkin\opencode-icon.ico` (ou `data\` en mode portable) puis copiée dans `resources\icons\icon.ico` de l'installation d'OpenCode (l'original éventuel est sauvegardé dans `opencode-icon-orig.ico`) ;
3. les raccourcis Windows d'OpenCode (Bureau, menu Démarrer, barre des tâches, épinglés) sont mis à jour et l'icône est appliquée aux fenêtres déjà ouvertes ;
4. au lancement suivant d'OpenCode, l'icône personnalisée est réappliquée automatiquement.

Le bouton **« Rétablir l'icône d'origine »** supprime l'icône personnalisée (ou remet l'originale sauvegardée), restaure l'emplacement d'icône d'origine des raccourcis (mémorisé dans `opencode-icon-shortcuts.json`) et remet l'icône d'OpenCode dans les fenêtres ouvertes. La réinitialisation complète des réglages rétablit aussi l'icône d'origine.

## Mode portable

Pour emporter OpenCode Skin sur une clé USB ou dans un dossier sans rien laisser dans `%APPDATA%` :

1. copie `OpenCodeSkin.exe` dans un dossier accessible en écriture ;
2. crée à côté un fichier vide nommé **`portable`** (ou `OpenCodeSkin.portable`) ;
3. lance l'exécutable.

La configuration (`skin.json`) et les GIF extraits (`chan\`) sont alors rangés dans le sous-dossier **`data`** créé à côté de l'exécutable. La mention **« portable »** apparaît dans la barre d'état. Sans le fichier marqueur, le comportement classique est conservé (`%APPDATA%\OpenCodeSkin`).

## Favoris

Chaque session de chat peut être mise en favori avec une **étoile** :

- survole une session dans la liste de l'accueil : l'étoile apparaît à droite de la ligne ;
- dans une conversation, l'étoile se trouve en haut à droite, à côté de « Détails de la session ».

En haut de l'accueil, un onglet **★ Favoris** (à côté de « Récents ») regroupe les sessions favorites par projet, les plus récentes d'abord. Un clic sur une ligne rouvre la session ; l'étoile de la ligne la retire des favoris. Les projets peuvent aussi être étoilés depuis la liste des projets : ils sont alors épinglés en tête, sous un intertitre « Favoris ».

Le nom affiché dans les favoris suit automatiquement le titre actuel de la session : si tu renommes une session dans un onglet, le nouveau nom apparaît dans l'onglet Favoris (et dans la télécommande).

Les favoris sont enregistrés dans le stockage local du renderer (`ocx.favorites.v1`) : ils survivent aux redémarrages et ne touchent à aucun fichier d'OpenCode.

## Mises à jour d'OpenCode

L'injecteur neutralise durablement l'updater intégré d'OpenCode dans `app.asar` :

- la vérification de mise à jour renvoie toujours « à jour » : aucune notification ni proposition d'installation ;
- l'installation est refusée, même si elle est déclenchée manuellement ;
- l'installateur déjà téléchargé (`%LOCALAPPDATA%\@opencodedesktop-updater`) est supprimé ;
- une mise à jour déjà extraite par l'installateur (`%LOCALAPPDATA%\Programs\ai.opencode.desktop.update-*`) est supprimée aussi, pour qu'elle ne puisse jamais être appliquée.

Le blocage est réappliqué automatiquement après une réinstallation, une réparation ou une mise à jour d'OpenCode, dès qu'OpenCode est fermé. Pour l'annuler, utilise **« Restaurer OpenCode d'origine »** : le fichier `app.asar.ocx-backup` d'origine est remis en place et les mises à jour redeviennent possibles.

## Comment ça marche

OpenCode Desktop est une application Electron. Deux mécanismes sont utilisés :

1. **Déverrouillage du canal de debug** — la version stable d'OpenCode désactive le débogage
   Chromium dans les builds packagés. L'injecteur modifie **un seul caractère logique** de
   `resources\app.asar` (fonction `k()` du processus principal) pour le réactiver, en
   conservant la taille du fichier. C'est réversible et sauvegardé.
2. **Injection CSS** — l'injecteur se connecte au protocol DevTools (CDP) du renderer et
   injecte une feuille de style qui redéfinit les variables de thème d'OpenCode
   (`--v2-*`, `--background-*`, `--text-*`, `--syntax-*`, `--font-*`, `--radius-*`).
   Pour un fond d'écran, l'image est encodée en `data:` URI et posée sur deux calques
   (`html::before` / `html::after`) animés en CSS pour les transitions, tandis que les
   surfaces colorées deviennent translucides.

Aucun fichier de configuration d'OpenCode n'est modifié.

## Désinstaller / restaurer

- Dans l'injecteur : bouton **« Désactiver le mode injection »** → restaure `app.asar` d'origine (les mises à jour d'OpenCode redeviennent possibles).
- Ou manuellement : ferme OpenCode, puis remplace
  `%LOCALAPPDATA%\Programs\ai.opencode.desktop\resources\app.asar`
  par `app.asar.ocx-backup`.
- Les réglages se trouvent dans `%APPDATA%\OpenCodeSkin\skin.json` (ou `data\skin.json` en mode portable).

## Dépannage

| Problème | Cause / solution |
|---|---|
| « Version d'OpenCode non reconnue » | La version d'OpenCode a changé et le motif du patch a bougé : l'injection ne peut pas être activée. |
| Le thème ne s'applique pas | Vérifie que le mode injection a été activé et qu'OpenCode Skin est ouvert (fenêtre ou zone de notification). |
| OpenCode ne s'applique pas au lancement normal | Ferme complètement OpenCode puis rouvre-le depuis son raccourci habituel. Si besoin, ouvre le paramétrage et clique sur **Appliquer à OpenCode**. |
| Une notification demande de rouvrir OpenCode | L'instance ouverte date d'avant l'activation du canal de debug. Ferme-la complètement et rouvre-la : les lancements suivants seront détectés directement. |
| Le fond d'écran n'apparaît pas | Vérifie que l'image ou la vidéo est toujours accessible, que le diaporama n'est pas sur un fichier supprimé, et baisse l'opacité des panneaux ou le voile. Une vidéo dans un format que Chromium ne décode pas (certains MOV) reste invisible : convertis-la en MP4 (H.264) ou WEBM. |
| Le fond d'écran est trop sombre / le texte illisible | Baisse le **voile de lisibilité** ou monte l'**opacité des panneaux**. |
| Windows Defender / antivirus réagit | Le patch binaire d'`app.asar` peut être signalé ; le code source complet est dans `src/`. |
| Le raccourci invisible ne s'ouvre pas | Vérifie que `OpenCodeSkin.exe` n'a pas été déplacé depuis la création du raccourci, puis recrée-le. |
| Le `.bat` dit que `dist\OpenCodeSkin.exe` est absent | L'archive ne contient que les sources. Installe le **SDK .NET 8** puis relance le `.bat` (il compile), ou télécharge `OpenCodeSkin-win-x64` dans l'onglet **Actions** du dépôt et copie `OpenCodeSkin.exe` dans `dist\`. |
| Le téléphone affiche « site inaccessible » | Vérifie que le téléphone est sur le même Wi-Fi que le PC et que l'adresse affichée est bien celle du Wi-Fi (192.168.1.x en général, pas une adresse virtuelle type 192.168.56.x), que le pare-feu Windows autorise `OpenCodeSkin.exe` sur les réseaux privés, et que le serveur est actif (adresse et port affichés dans les réglages). |
| La page téléphone dit « PC injoignable » | L'application s'est fermée ou a changé de port : rouvre l'adresse affichée dans les réglages. |
| « Code PIN incorrect » puis blocage | Après 5 erreurs, patiente 30 secondes ou génère un nouveau PIN dans les réglages. |
| La session est « occupée » | OpenCode est encore en train de répondre : attends la fin, ou utilise **Arrêter** sur le téléphone. |

## Compiler depuis les sources

```powershell
dotnet build src\OpenCodeSkin\OpenCodeSkin.csproj -c Release
dotnet publish src\OpenCodeSkin\OpenCodeSkin.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

## Structure

```
src/OpenCodeSkin/
  Core/ColorMath.cs       opérations couleur (HSL, mélanges, contraste)
  Core/SkinConfig.cs      modèle de thème + pré-réglages + fond d'écran
  Core/ThemeCss.cs        génération du CSS (palette + tokens OpenCode + wallpaper)
  Core/WallpaperService.cs chargement/redimensionnement des images et data URI
  Core/WallpaperMediaServer.cs serveur HTTP local qui sert les vidéos (Range)
  Core/WallpaperVideo.cs  couche vidéo du fond d'écran (script injecté)
  Core/ComposerChan.cs    personnages GIF de la barre de saisie (assets + script)
  Core/MenuFix.cs         correction des sous-menus du menu hamburger d'OpenCode
  Core/Favorites.cs       étoiles et onglet Favoris des sessions et projets
  Core/AppPaths.cs        chemins des données et détection du mode portable
  Core/RemoteServer.cs    serveur HTTP local (LAN) + code PIN + cookie de session
  Core/RemotePage.cs      page mobile française embarquée (HTML/CSS/JS)
  Core/RemoteControl.cs   scripts CDP : sessions, envoi, messages, questions, refus
  Core/OpenCodeIconService.cs icône d'OpenCode : conversion ICO, raccourcis, fenêtres
  Assets/app.ico          icône de l'application (exe, fenêtre, zone de notification)
  Core/ShortcutManager.cs raccourcis Windows et icône transparente
  Core/OpenCodeApp.cs     détection, patch asar, lancement, connexion CDP
  Core/CdpClient.cs       client DevTools minimal
  Ui/PreviewControl.cs    rendu de l'aperçu (dessin vectoriel + fond d'écran)
  Ui/ColorRow.cs          ligne de couleur (nuancier + hex)
  MainWindow.xaml(.cs)    interface, diaporama, reconnexion, tray, hotkey
  MainWindow.Remote.cs    API de la télécommande (état, envoi multi-sessions, réponses)
  MainWindow.Icon.cs      réglage de l'icône d'OpenCode Desktop (aperçu, choix, rétablissement)
dist/OpenCodeSkin.exe     version compilée
```

Projet non officiel, sans lien avec l'équipe OpenCode 🐰.
