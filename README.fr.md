# ZH Atlas

**Paramètres → Apparence** propose Cabinet doré (sombre, par défaut) et Papier (clair). Sélectionne une vignette et clique sur **Valider**. Ce choix est enregistré sur le PC. Les couleurs de la carte et des exports restent indépendantes du thème.

**ZH Entertainment · édition de cartes fantasy hors ligne pour Windows 11 x64**

**Vous pouvez vendre vos cartes**, y compris les commandes, les exports et les projets modifiables .zhatlas, grâce à [l’autorisation pour les cartes commerciales](LICENSE.md#autorisation-complémentaire-pour-les-cartes-commerciales). ZH Atlas ne demande ni crédit sur les cartes ni redevance. Vérifiez les droits des contenus importés, surtout les fichiers incorporés aux projets. Vendre le logiciel ou son code source exige une autorisation distincte.

Version de travail 0.5.12-preview.1. Le parcours de création locale est utilisable. Le catalogue et les outils avancés sont en développement. Aucun compte, paiement, serveur, suivi d’usage ou filigrane.

![L’éditeur ZH Atlas et la carte Descordia](docs/editor.png)

## Dans cette préversion

Sélectionne une route, une voie ferrée, une rivière ou un tracé avec **V** puis choisis **Couleur et tracé**. Prévisualise la teinte, l’épaisseur, l’opacité et l’échelle du motif sur la carte. Le bouton **Palette…** près d’un champ couleur donne accès au même spectre et aux mêmes pastilles dans les autres outils.

Pour retoucher un territoire, appuie sur **V**, sélectionne sa surface ou sa frontière puis choisis **Remplissage et frontière**. Tu vois les retouches directement sur la carte. Règle la couleur au spectre puis clique sur **+ Enregistrer** pour la garder dans ta palette locale. Pour retrouver un tracé entièrement transparent, active son calque et choisis-le dans **F → Modifier un tracé**. Le [Carnet des voies](docs/VOIES.md) explique les limites communes et la fermeture par la côte.

Les [réglages de terrain](docs/WORKSHOP.md#ajuster-les-proportions-et-les-transitions) couvrent les transitions ferroviaires, le fondu au sol des villes et la densité des lisières.

Pour découvrir [l’espace de travail](docs/WORKSHOP.md), ouvre l’une des deux cartes de démonstration ou choisis l’un des douze modèles illustrés. **Ctrl+K** trouve un outil ou une commande. Essaie « pont », « forêt » ou « zoom ». Clique sur le nom du calque sous l’outil pour en changer sans ouvrir toute la pile.

Le [guide de l’atelier](docs/WORKSHOP.md) présente les miniatures des calques, le glisser-déposer, les 16 modes de fusion avec aperçu et l’outil **Biomes (C)**. Peins des zones qui se rejoignent, modifie leur définition ou crée une variante. **Territoires** rassemble frontières et surfaces. La sélection met en évidence les opérations de terrain. L’aperçu d’un tampon suit le pointeur jusqu’au relâchement. Conserve une copie avant de modifier un projet avec les versions antérieures.

**Biomes (C)** et **Peinture → Texture du sol (B)** modifient le terrain sous le décor sans créer d’objet sélectionnable. Le bord doux et le fondu naturel se règlent séparément. Voir [Intégrer les biomes et peintures au sol](docs/TEXTURE_ORDER.md). Le [zoom détaillé](docs/DEEP_ZOOM.md) recalcule les éléments visibles pendant les pauses de navigation.

Les chemins de terre et de pierre, voies ferrées, cours d’eau et frontières ont des textures qui suivent le tracé. Avec **F**, ferme une boucle ou relie deux points de la côte et choisis le côté à remplir. Déplace la frontière avec **V** pour ajuster les surfaces liées. Trois points côtiers avec **G** puis Entrée délimitent une île. **Diviser le territoire** et **Réunir les territoires** permettent de modifier une province existante. Les ponts apparaissent aux croisements avec les rivières. Avec **R → Voie ferrée → Ponts entre îles**, clique sur une île puis sur l’autre pour créer un viaduc. Un clic droit sur un tampon de son calque actif avec **V** ou **O** permet de le supprimer. Le [Carnet des voies](docs/VOIES.md) détaille les gestes et la gestion des anciens projets.

Depuis l’accueil ou l’éditeur, **[Plugins](docs/PLUGINS.md)** donne accès à 67 packs intégrés, soit 982 tampons et 18 textures. Choisis **Source → Nouveautés** pour les 40 dernières séries. Filtre les résultats par catégorie, source et état. Installe tes fichiers autorisés `.zhpack` ou crée des packs personnels à partir d’images.

L’éditeur prépare les images en arrière-plan. Le glissement d’une sélection réutilise son cadre. Les [tracés à largeur variable](docs/VARIABLE_WIDTH.md), le [texte courbe](docs/TYPOGRAPHY.md), les [tampons composites](docs/COMPOSITES.md), les pinceaux personnalisés, les masques de calque et le [redimensionnement](docs/RESIZE.md) restent disponibles hors ligne. Les [royaumes, territoires, relations et zones de brouillard](docs/WORLD.md) sont intégrés aux cartes.

Le format de projet v2 lit les cartes v1 et écrit la nouvelle version à la prochaine sauvegarde. Conserve une copie v1 si tu utilises encore l’ancien logiciel. Les packs restent en v1.

## Démarrer

1. Décompresse entièrement `ZHAtlas-Portable-win-x64.zip` et lance `ZHAtlas.exe`, ou utilise `ZHAtlas-Setup-win-x64.exe`. Le runtime est fourni. La préversion locale est non signée.
2. Ouvre **Explorer la carte** pour modifier une copie de Descordia. Choisis **Nouveau projet** pour partir d’une carte vierge ou générer un monde à partir d’une graine.
3. Enregistre le projet avec **Ctrl + S**. Utilise **Ctrl + P** pour rendre une image.

Le [guide utilisateur](docs/GUIDE.fr.md) présente les gestes et les limites. Les fichiers de projet contiennent les illustrations importées et les secrets du maître du jeu. **Ne partage avec les joueurs que les rendus contrôlés en vue joueur.**

## Développement

Sous PowerShell x64 avec le SDK .NET 10 et un accès initial à NuGet, lance `./scripts/build.ps1`, puis `./scripts/test.ps1`. Le script `./scripts/run.ps1` ouvre l’application. `./scripts/package.ps1` crée les livrables Windows dans `dist`. Le premier empaquetage requiert aussi l’archive NSIS vérifiée par SHA-256.

- [Progression et mesures](docs/STATUS.md) · [Architecture](docs/ARCHITECTURE.md) · [Guide développeur](docs/DEVELOPMENT.md)
- [Étude publique](docs/REFERENCE_ANALYSIS.md) · [Matrice fonctionnelle](docs/FEATURE_MATRIX.md) · [Feuille de route](docs/ROADMAP.md)
- [Catalogue et droits](docs/ASSET_LICENSES.md) · [Licence du code](LICENSE.md) · [Dépendances](THIRD_PARTY_NOTICES.md)

ZH Atlas est indépendant d’Inkarnate. Le nom de la carte de démonstration reprend la graphie Descordia du cahier des charges. Sa géographie, ses toponymes et ses événements sont des exemples modifiables, sans valeur canonique pour le RP.

Créé par **Zhayphir — ZH Entertainment**. Le code original est sous [PolyForm Noncommercial 1.0.0](LICENSE.md). Toute redistribution du logiciel doit transmettre la mention obligatoire et la licence ou son URL. Les composants tiers et les illustrations conservent leurs conditions propres.
