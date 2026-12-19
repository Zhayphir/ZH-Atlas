# Feuille de route

## Préversion 0.5.12-preview.1

**Paramètres → Apparence** propose Cabinet doré (sombre, par défaut) et Papier (clair). Sélectionne une vignette et clique sur **Valider**. Ce choix est enregistré sur le PC. Les couleurs de la carte et des exports restent indépendantes du thème.

Prochain contrôle sur deux moniteurs de densités différentes.

## Préversion 0.5.11-preview.2

Le portable et le programme installé incluent le guide DEMARRER.txt. Tester le premier lancement sur une autre machine Windows 11 x64 reste à faire.

**Couleur et tracé** donne un aperçu des routes, voies ferrées, rivières et tracés sur la carte. Le spectre et les couleurs personnelles accompagnent chaque champ couleur. Mesurer ensuite le coût du sélecteur sur un calque comportant plusieurs milliers de voies et les temps de mise à jour des ponts pendant une retouche continue.

Les territoires et les frontières se retouchent sur la carte avec aperçu direct, comparaison, spectre HSV et palette personnelle. Vérifier ensuite cette interaction avec un stylet sur un écran haute densité et mesurer son coût sur les frontières longues.

Le logo Boussole apparaît à l’accueil et dans la barre de travail. L’application et l’installateur utilisent sa déclinaison carrée. **Remplissage et frontière** conserve les choix de chaque côté pendant la retouche et permet de retrouver une surface transparente. Pour la suite, vérifier sur une machine Windows jetable les icônes des raccourcis et des associations après mise à niveau.

Les biomes et les textures se peignent dans l’ordre des gestes sous les objets. Le réglage de fondu naturel peut aussi modifier les anciens bords doux. Prochaine mesure sur les longues alternances forêt, prairie, forêt et le coût du premier rendu.

La [peinture du terrain](TEXTURE_ORDER.md) se modifie au pinceau, au seau et avec la gomme, sans ajouter d’objet. Les ajouts sur le dernier calque peint disposent d’un cache. Mesurer ensuite les annulations et les retouches sous ce calque en longue session.

Les [raccords ferroviaires, le contact des villes avec le sol et les lisières](WORKSHOP.md) sont réglables. Prochain contrôle visuel sur les couches isolées, les entrées de tunnels en courbe et les cartes comportant des milliers de tampons teintés.

La refonte de [l’atelier](WORKSHOP.md) couvre l’accueil, les modèles, la navigation clavier, les bibliothèques et les petits écrans. Vérifier la navigation au lecteur d’écran, la taille du texte Windows et la stabilité en changeant d’écran. Reprendre ensuite les dialogues d’export et d’univers avec les mêmes conventions.

Le gestionnaire [Plugins](PLUGINS.md) filtre et active 67 packs publics ainsi que les packs personnels. Tester la navigation avec des milliers de grandes images, les erreurs de disque et les installations concurrentes. Maintenir la séparation des packs privés et des deux archives Kenney publiques fournies à part.

Les [nouveaux tracés](VOIES.md) ajoutent quatre types de routes, trois cours d’eau, deux territoires et une frontière bornée. La découpe automatique par frontière et par littoral, les motifs réglables et les garde-fous de placement sont intégrés. Les frontières mobiles, la capture du littoral et les ponts automatiques sur rivières vectorielles sont intégrés. La subdivision, la réunion de deux parties et les viaducs ferroviaires entre îles sont disponibles. La prochaine étape vise les aiguillages et les carrefours à plusieurs branches, avec adaptation des tangentes au raccord. La bibliothèque atteint 1 000 ressources. Le [plan des collections](ASSET_ROADMAP.md) décrit les prochains lots.

Le [panneau de calques, les biomes et les aperçus de placement](WORKSHOP.md) sont disponibles. Étendre les biomes aux matériaux importés et aux règles spécifiques à chaque paire de matières. Contrôler la réactivité des miniatures sur les grands projets, les facteurs DPI mixtes et le comportement à la souris des glisser-déposer.

Le [classement des textures](TEXTURE_ORDER.md) et le [zoom par tuiles](DEEP_ZOOM.md) sont utilisables. Réduire le temps de calcul des zones encore jamais affichées, contrôler le profil mémoire et les changements d’écran avec facteurs DPI différents.

Les fondations restent couvertes par le parcours WPF. Les pinceaux, les composites et les calques disposent maintenant d’outils d’édition et de tests. Les royaumes, la diplomatie et le brouillard sont disponibles en préversion. L’export et les gestes ont des bancs de mesure. Les prochains contrôles portent sur les grandes bibliothèques, les zooms profonds, les performances des terrains et l’installation normale. La 1.0 reste ouverte.

La numérotation représente des critères de sortie. La préversion incorpore des éléments des étapes suivantes. Voir la [matrice](FEATURE_MATRIX.md) et [l’avancement](STATUS.md).

| Palier | Portée et condition de sortie |
|---|---|
| 0.1 | Fondations WPF, sauvegarde, réouverture et PNG local. Conserver le parcours de test en continu. |
| 0.2 | Consolider les masques et pinceaux, tester la pression sur tablette, lisser le bord en direct et vérifier les raccords à plusieurs échelles. |
| 0.3 | Catalogue indexé, variantes et collections, ancrage configurable et compositions. Atteindre 250 contenus distincts contrôlés. |
| 0.4 | Éprouver les nouveaux outils sur grandes cartes, y compris les dossiers, les masques, les poignées, la largeur variable, le texte sur chemin et la sélection alpha. |
| 0.5 | Effets localisés, éclairage, export de très grands projets et profils d’impression. Comparer Skia GPU et CPU. Objectif de 1 000 contenus atteint. |
| 0.6 | Étendre l’hydrologie et l’érosion, garantir les propriétés de chaque graine par tests statistiques. |
| 0.7 | Entités reliées, diplomatie, territoires datés, vues thématiques, chronologie et brouillard de guerre. |
| 0.8 | Reprendre chaque écart de parité documenté et enrichir les styles. 3 000 contenus distincts. |
| 0.9 | Profiler les gestes de bout en bout, durcir les archives, tester les migrations et le cycle complet d’installation sur machine vierge. |
| 1.0 | Revue des licences, documentation validée, carte vitrine et 5 000 ressources contrôlées. Publication uniquement après autorisation. |

Le développement de la bibliothèque suit son [plan spécifique](ASSET_ROADMAP.md). Une fiche de licence accompagne chaque ajout. La distribution de base reste autonome. Les téléchargements futurs de collections seraient initiés par l’utilisateur et facultatifs.\n