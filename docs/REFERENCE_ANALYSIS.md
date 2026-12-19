# Étude fonctionnelle publique d’Inkarnate 2.0

**Relevé du 17 décembre 2026 · ZH Entertainment**

Le parcours à privilégier consiste à dessiner le rivage, peindre les sols, placer les reliefs et les villes, tracer les voies, puis poser les noms. Une carte doit rester exploitable lors d’un retour en arrière, d’une réouverture ou d’un changement de taille de sortie. La [matrice de suivi](FEATURE_MATRIX.md) distingue les cibles des fonctions livrées.

## Portée et méthode

- **Observé** signifie visible sur une page publique, une capture officielle ou un passage de démonstration. Le tableau comparatif a été lu dans la [page tarifaire rendue](https://inkarnate.com/pricing) avec JavaScript, y compris les lignes détaillées sous les quatre offres.
- **Documenté** signifie décrit par le [centre d’aide](https://help.inkarnate.com/) ou le [journal des changements](https://feedback.inkarnate.com/changelog). Les interactions décrites ci-dessous appartiennent à cette catégorie sauf indication contraire. Le [site public](https://inkarnate.com/) montre la création de terres, la pose de décors et l’éclairage. Le bouton de création conduit à l’authentification. La [FAQ](https://inkarnate.com/faq/) exige un compte et une connexion. Aucun compte n’a été créé ou utilisé. Les fonctionnalités gratuites derrière ce point n’ont pas été manipulées en direct.
- **Retour** désigne une expérience individuelle qui oriente les essais d’ergonomie. **Hypothèse** désigne une interaction dont le détail reste à confirmer. Les recommandations pour Atlas sont des choix de conception indépendants.
- On s’intéresse aux entrées, aux sorties et aux changements visibles de l’état. Aucun code, fichier de carte, paquet, élément graphique ou média de la référence n’a été incorporé au dépôt. Aucune hypothèse sur son moteur, ses algorithmes ou son format interne ne sert de preuve.

## Offres et portée des fonctions

Les chiffres sont ceux affichés le jour du relevé. Les volumes d’illustrations sont des annonces du fournisseur. Ils ne permettent pas de déduire le nombre de dessins uniques. L’unité K est celle de la page commerciale.

| Offre | Cartes | Imports | Édition | Export | Calques et instantanés | Ressources annoncées |
| --- | ---: | ---: | ---: | ---: | --- | ---: |
| Hobby / Free | 3 | 0 | 2K | 2K | 10 calques et 1 instantané | 787+ |
| Base | 25 | 10 | 2K | 4K | Illimités | 7 500+ |
| Creator | 100 | 100 | 4K | 8K | Illimités | 25 000+ |
| Studio | Illimité | 10 000 | 4K | 16K | Illimités | 25 000+ |

Sources croisées entre [la comparaison par abonnement](https://inkarnate.com/pricing), [les styles officiels](https://help.inkarnate.com/articles/1317639-official-styles) et [l’annonce de Base du 27 novembre 2026](https://feedback.inkarnate.com/changelog/introducing-the-base-plan-and-more). La FAQ omet Base et parle de Free là où l’en-tête commercial affiche Hobby.

- **Hobby** donne accès à des extraits de cinq styles. La documentation des [filtres](https://help.inkarnate.com/articles/3073862-filter-layer) y mentionne notamment saturation, clarté, netteté, aspect délavé et noir et blanc.
- **Base** ouvre les collections Fantasy World, Fantasy Battlemaps et Watercolor Cities. Elle apporte entre autres l’application de bureau, le ratio libre, le redimensionnement, la couleur unie, le réglage des couleurs, les effets de côte, les favoris, la dispersion, les options typographiques avancées et les sorties pour tables virtuelles.
- **Creator** ajoute les brosses personnalisées, la commande de sauvegarde comme tampon et les autres collections grand public, dont Parchment World 2.0 et Sci-Fi Battlemaps.
- **Studio** inclut la gestion avancée des ressources, l’accès anticipé, le rendu sur serveur et la licence d’usage commercial des cartes sous les conditions du fournisseur. Il faut distinguer les droits sur une carte des droits sur les images constitutives. Voir [les conditions du service](https://help.inkarnate.com/) et [les licences des ressources Atlas](ASSET_LICENSES.md).
- **Ambiguïté**. L’article [Composites](https://help.inkarnate.com/articles/8574702-composites) réserve l’export composite à Studio. Le tableau accorde *Save as Stamp* dès Creator. On conserve deux entrées tant qu’une observation contrôlée ne précise pas la différence.

Atlas ne reprend aucun palier, quota commercial, abonnement, stockage distant ou service communautaire. Le budget mémoire et la validation des fichiers ont pour rôle de protéger la machine. Une ressource privée reste soumise à sa propre licence.

## Parcours et interactions

### Démarrage et lecture de l’interface

Le [tableau de bord](https://help.inkarnate.com/articles/8362508-dashboard-overview) propose deux démarrages rapides au format 4:3 en 2K, un assistant personnalisé, les dernières cartes, des modèles et un didacticiel. La [page des cartes](https://help.inkarnate.com/articles/3621891-managing-your-scenes) regroupe recherche, tri, dossiers, restauration et commandes par carte. Pour Atlas, un dossier Windows et une liste de fichiers récemment ouverts suffisent pour commencer. Une miniature seule ne doit jamais être confondue avec le fichier modifiable.

**Observé** sur la [capture annotée de l’éditeur](https://help.inkarnate.com/articles/6452044-editor-overview), le canevas est au centre. Une colonne étroite d’outils ouvre les réglages à gauche. Les commandes courantes se répartissent en haut. Deux listes distinctes à droite montrent les objets et les calques. La documentation situe en bas le statut, la résolution de travail, le magnétisme et le zoom.

**Observé** dans le [début de la démonstration 2.0](https://www.youtube.com/watch?v=QifZDEvGvBo&t=2s), la scène de combat démarre sur un sol texturé, avec une liste d’objets vide, une grille masquée et la couleur de fond en bas. [Vers 9 min 12 s](https://www.youtube.com/watch?v=QifZDEvGvBo&t=552s), chaque brosse est accompagnée d’un échantillon de trait. Le calque de fond actif reste identifiable pendant l’ouverture du sélecteur. Les autres chapitres repérés via le sommaire couvrent [les tracés](https://www.youtube.com/watch?v=QifZDEvGvBo&t=1768s), [les compositions](https://www.youtube.com/watch?v=QifZDEvGvBo&t=3329s) et [l’historique](https://www.youtube.com/watch?v=QifZDEvGvBo&t=6358s). Le [court tutoriel sur l’outil Terre](https://www.youtube.com/watch?v=ny4nmc9fRbQ) fournit un repère supplémentaire. La consultation vidéo a été ponctuelle.

### Raccourcis de référence

Les raccourcis dépendent du contexte. Ce tableau sert à comparer les gestes. Il ne définit pas les commandes implémentées dans Atlas.

| Contexte | Entrée | Résultat documenté |
| --- | --- | --- |
| [Terre](https://help.inkarnate.com/articles/3883631-land-tool) | M, X | Activer l’outil, puis inverser ajout et retrait |
| [Peinture](https://help.inkarnate.com/articles/4018103-brush-tool) | B, W/S, Maj + molette, E/D | Choisir la brosse, régler la taille au clavier ou à la souris, doser l’opacité |
| [Tampons](https://help.inkarnate.com/articles/2431733-stamp-tool) | O, F, Alt + molette | Activer la pose, ouvrir le catalogue, changer de variante |
| Tampons et groupes | H, J, Ctrl + molette, touches inférieur et supérieur | Miroir horizontal ou vertical, rotation à la souris ou par pas de 15°. Alt affine le pas |
| [Sélection](https://help.inkarnate.com/articles/5125737-select-tool) | Clic, Ctrl + clic, glisser sur le fond | Cibler, ajouter ou retirer de la sélection, encadrer |
| [Groupes](https://help.inkarnate.com/articles/2367372-groups) | Ctrl + G, Ctrl + Maj + G, double-clic | Grouper, dissocier, entrer dans un groupe |
| [Tracés](https://help.inkarnate.com/articles/3822773-line-and-shape-tools) | L ou R, clic, glisser, Ctrl | Ligne ou forme, sommet droit, poignée de courbure, angle contraint |
| Tracé en cours | Double-clic ou Entrée, clic droit, Échap | Terminer, terminer sans le sommet prévisualisé, abandonner |
| Édition des sommets | Clic sur segment, Suppr, C, Alt sur poignée | Insérer, supprimer, changer la nature du sommet, rendre les tangentes indépendantes |
| [Texte](https://help.inkarnate.com/articles/5385303-text-tool), [note](https://help.inkarnate.com/articles/2020732-note-tool) | T ou N puis clic | Placer un libellé visible ou une annotation privée |
| [Sauvegarde](https://help.inkarnate.com/articles/8433122-recovery), [export](https://help.inkarnate.com/articles/8519002-export) | Ctrl + S, Ctrl + P | Enregistrer la scène ou ouvrir le dialogue d’export |

**Incertitudes à lever**. Les pages sur la sélection et les tampons ne donnent pas le même sens à Ctrl + molette dans tous les contextes. Le point fixe exact du zoom et la loi d’accélération n’ont pas été mesurés. Pour Atlas, le zoom sous le curseur, le panoramique au bouton central ou par Espace + glisser et des raccourcis modifiables viennent du cahier des charges. Un raccourci à une lettre ne doit jamais intercepter la saisie d’un nom. Les claviers AZERTY et QWERTZ nécessitent des essais distincts.

### Surfaces, textures et masques

1. L’[outil de terre](https://help.inkarnate.com/articles/3883631-land-tool) modifie une silhouette. Un trait irrégulier fabrique une côte, un cercle lisse crée une limite nette et le seau remplit une composante fermée. Le retrait au milieu d’une masse crée un lac. Déplacer une masse isolée est une option payante. Ajouter un calque terrestre rend l’outil disponible même pour les styles qui le cachent au départ.
2. Le [masque de terre](https://help.inkarnate.com/articles/7465533-land-layer) est binaire. La matière peinte et la visibilité se règlent séparément. Les effets de rivage comprennent trait, contour extérieur, ombres internes et externes et lignes de vague. Une mer doit pouvoir apparaître dans un trou sans déplacer les objets.
3. Le [pinceau](https://help.inkarnate.com/articles/4018103-brush-tool) agit sur la peinture du calque actif. La gomme enlève de la matière à cet endroit. L’annulation revient sur l’opération précédente. Taille, douceur et opacité s’appliquent au trait. Échelle, orientation, décalage et correction de couleur s’appliquent au motif. Les [préréglages](https://help.inkarnate.com/articles/1076003-brush-presets) décrivent espacement, dispersion et dynamique du stylet.
4. Un [masque de calque](https://help.inkarnate.com/articles/2788019-mask-layers) multiplie la visibilité du parent par une valeur du noir au blanc. Un gris intermédiaire masque partiellement. Un [masque d’écrêtage](https://help.inkarnate.com/articles/0935445-clip-masks) permet d’intégrer une partie du décor au sol visible en dessous. C’est une troisième opération.
5. La [pipette de texture](https://help.inkarnate.com/articles/6223437-texture-picker) propose les matières superposées à l’emplacement du clic. La couleur visible d’un pixel ne suffit pas à retrouver cette pile.

### Ressources et profondeur

Le [catalogue](https://help.inkarnate.com/articles/5242141-catalog) filtre par créateur, style, pack et étiquette. La recherche porte sur les noms, packs et tags. Plusieurs packs peuvent coexister dans une sélection. Les éléments récents mémorisent des réglages liés à la carte, les favoris permettent de les rappeler ailleurs.

Le [gestionnaire graphique](https://help.inkarnate.com/articles/1531863-art-manager-overview) sépare les types d’éléments. Les [imports multiples](https://help.inkarnate.com/articles/6836412-uploading-assets) peuvent proposer des noms et étiquettes d’après les fichiers. Images de masque, extrémités et parties répétables ont des associations propres. Le format de pack Atlas doit référencer explicitement les identifiants, droits et dépendances. La capacité d’importer SVG, WebP ou un format Atlas relève du cahier des charges local.

Le [tampon](https://help.inkarnate.com/articles/2431733-stamp-tool) actif produit un élément sélectionnable par clic. Une série peut fournir une variante aléatoire ou fixée. La pose continue utilise une aire et une densité. Alt permet d’effacer les variantes correspondantes dans cette aire. Taille, orientation, sous-calque, symétries, opacité, ombre, mode de fusion, flou et correction de couleur restent réglables. Le bouton de synchronisation détermine si une sélection remplace les réglages du prochain tampon.

La [pile](https://help.inkarnate.com/articles/4641701-layer-panel) se compose de bas en haut. Chaque famille d’outils retrouve son dernier calque compatible. Le [panneau des objets](https://help.inkarnate.com/articles/3510856-object-panel) cible le calque objet actif. Les [calques d’objets](https://help.inkarnate.com/articles/9696284-object-layer) comportent 21 niveaux de profondeur. Dans chaque niveau, les cartes de dessus privilégient l’ordre manuel, les scènes isométriques l’ordonnée de l’ancre. Les [groupes](https://help.inkarnate.com/articles/2367372-groups) gardent leurs enfants. L’aplatissement produit des pixels et perd l’édition individuelle.

### Tracés, annotations, grilles et effets

Les [lignes et formes](https://help.inkarnate.com/articles/3822773-line-and-shape-tools) se dessinent à main levée ou par nœuds. Les contours peuvent être unis, pointillés ou composés d’un motif répétitif. Une forme fermée accepte un remplissage. La modification d’un sommet doit laisser les autres objets intacts. Un [libellé](https://help.inkarnate.com/articles/5385303-text-tool) accepte notamment plusieurs lignes, alignement, interligne, espacement et courbure en arc. Les [notes locales à un point](https://help.inkarnate.com/articles/2020732-note-tool) disparaissent hors de l’outil et à l’export de référence. Pour Atlas, un export joueur doit également exclure les données privées, y compris les métadonnées et les images cachées.

Les [grilles](https://help.inkarnate.com/articles/1668203-grid-layer) en rectangle, losange et hexagones dans deux orientations peuvent se superposer. Une seule pilote le [magnétisme](https://help.inkarnate.com/articles/7569191-snap-to-grid) aux intersections, aux milieux d’arêtes et aux centres. Les [filtres](https://help.inkarnate.com/articles/3073862-filter-layer) touchent les couches placées en dessous. Empiler les effets permet de combiner correction, surimpression de texture et flou variable. Le résultat dépend de leur ordre, à contrôler visuellement avec deux couches de test contrastées.

### Conservation et export

Les [instantanés nommés](https://help.inkarnate.com/articles/8751126-autosave-and-snapshots) sont distincts de la récupération après incident. La restauration crée une copie. Le [fichier de secours hors ligne](https://help.inkarnate.com/articles/0089640-offline-backups) reste lié au compte créateur chez la référence. Atlas doit permettre une restauration locale sur un autre poste sans compte.

La [résolution de travail](https://help.inkarnate.com/articles/3876000-understanding-resolution) est indépendante de la sortie. Le [dialogue d’export](https://help.inkarnate.com/articles/8519002-export) propose JPEG, PNG, WebP, des dimensions standard ou libres et un calcul à partir d’une grille carrée en pixels par case. Le format Universal VTT associe image et obstacles à la lumière. Atlas doit pouvoir rendre localement une image entière sans dépendre du zoom, de la fenêtre ou d’une capture d’écran. TIFF, SVG compatible et PDF sont des objectifs Atlas supplémentaires.

## Retours et essais de comparaison à réaliser

| Signal | Déduction pour Atlas | Essai proposé |
| --- | --- | --- |
| [Confusion sur l’eau, la terre et les masques](https://www.reddit.com/r/inkarnate/comments/1r0izp7/i_dont_understand_how_to_use_brushes_and_masks/) | Toujours nommer la cible actuelle | Alterner mer, terre, objet, peinture. Vérifier quel support change à chaque geste |
| [Reprise d’un dessin papier](https://www.reddit.com/r/inkarnate/comments/1tlyspv/inkarnate_map/) | Un import semi-transparent et verrouillable facilite le décalque | Importer un dessin local, l’estomper, tracer, masquer puis rouvrir |
| [Carte diplomatique](https://www.reddit.com/r/inkarnate/comments/1umylq3/diplo_map_question/) | Distinguer territoire, bordure et visibilité politique | Colorer deux régions en transparence puis retirer la couche sans altérer le relief |
| [Correctifs de novembre 2026](https://feedback.inkarnate.com/changelog) | Inclure vues très larges, texte en haute définition, duplication de grille et calques de filtres dans les essais | Vérifier absence de lignes parasites, proportions, types conservés et restauration des propriétés après annulation |

Ces cas définissent des critères à appliquer sur les versions Atlas. Ils n’attestent d’aucun test passé. Les limites d’accès, les choix de produit et les états d’implémentation sont suivis séparément dans la [matrice](FEATURE_MATRIX.md).

## Complément du 18 décembre 2026 · traits et surfaces

Les contrôles ont suivi le [guide navigateur de REA](https://rea.tools/fr/guides/browser/). REA 7.2.0 a observé l’arbre d’accessibilité de [l’accueil](https://inkarnate.com/) et du [guide officiel des lignes et des formes](https://help.inkarnate.com/en/articles/3822773-line-and-shape-tools) dans deux profils Chrome temporaires, sans connexion à un compte. La lecture visait les intitulés et les descriptions publiques. Aucun code source, corps de requête, fichier graphique ou contenu payant intégré au projet. REA et le runtime Node local restent dans le répertoire de développement ignoré .tools.

Le guide distingue les chemins ouverts et les objets fermés, décrit les traits à motif répété le long de la ligne, les réglages d’échelle et les remplissages. Ces observations documentaires ont orienté la séparation entre largeur et échelle de matière dans ZH Atlas. La création automatique d’une province par le rivage, les choix de côté et le refus des traversées maritimes répondent aux demandes de ZH Entertainment. Ils ne sont pas présentés comme des comportements vérifiés chez Inkarnate. Les pigments, textures de voie et algorithmes de liaison sont développés dans [le moteur local](ARCHITECTURE.md).\n