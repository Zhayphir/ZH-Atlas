# Provenance des ressources

Révision du 18 décembre 2026. Voir aussi le [registre des droits](ASSET_LICENSES.md) et l’[étude des catalogues](PREMIUM_PACK_ANALYSIS.md).

## Identité Boussole

ZH Entertainment a conçu l’identité avec OpenAI ImageGen. Les deux PNG transparents et les consignes de création sont conservés dans le dossier source `branding/ZH-Atlas-Compass`. Les fichiers de l’interface sont distincts du catalogue de cartes. Voir le [registre des droits](ASSET_LICENSES.md).

| Identifiant | Source | Fichier livré | Usage |
| --- | --- | --- | --- |
| zh-atlas-compass-wordmark | ZH-Atlas.png | [atlas-logo.png](../assets/atlas-logo.png) | Accueil et éditeur |
| zh-atlas-compass-emblem | ZH-Atlas-Embleme.png | [atlas.png](../assets/atlas.png) | Barre compacte et création |
| zh-atlas-compass-ico | ZH-Atlas-Embleme.png via scripts/build-icon.ps1 | [atlas.ico](../assets/atlas.ico) | Application, installateur et désinstallateur Windows |

## Inventaire graphique

Le catalogue réunit **1 000 ressources distinctes** dans [67 packs et 14 catégories](PLUGINS.md). Les 982 tampons comprennent 768 illustrations ZH issues de [48 planches originales](ARTWORK.md) et 214 dessins de Kenney. Les [18 textures du moteur](../assets/textures.json) complètent la bibliothèque. L’icône de l’application, les miniatures, les copies redimensionnées et les copies en packs de transfert sont exclues du total.

### Les 640 nouveaux tampons

Chacune des quarante nouvelles planches fournit seize tampons. Les consignes textuelles et les inventaires par série sont regroupés dans les notices suivantes.

| Notice | Collections représentées | Tampons |
|---|---|---:|
| [9 à 18 · Civilisations et habitats](ART_09_18.md) | ZH Fantasy World, ZH Historical Empires, ZH Medieval Cities, ZH Fantasy Regional | 160 |
| [19 à 28 · Merveilles et légendes](ART_19_28.md) | ZH Dark Fantasy, ZH Enchanted Realms, ZH Arcanum, ZH Descordia, ZH Adventure | 160 |
| [29 à 38 · Paysages naturels](ART_29_38.md) | ZH Fantasy Regional, ZH Maritime | 160 |
| [39 à 48 · Transports, domaines et emblèmes](ART_39_48.md) | ZH Steampunk, ZH Medieval Cities, ZH Fantasy Regional, ZH Political Maps | 160 |

Pour chaque série, le fichier `assets/zh-N.json` associe le nom bilingue, le chemin du PNG et ses droits à une empreinte de planche, un rectangle source et une empreinte de découpe. Le [registre des packs illustrés](../src/ZHAtlas.Storage/IllustratedPacks.cs) associe le numéro de série à l’identifiant stable du pack et à sa catégorie dans Plugins. Par exemple, la [série 19](../assets/zh-19.json) porte la catégorie de fichier `night-bastions`, l’identifiant de pack `zh-night` et le libellé « Bastions de la nuit » dans « Merveilles et légendes ». Les [contrôles de découpe](ARTWORK.md#découpe-et-contrôle) détaillent les marges et les cinq PNG à très faible alpha résiduel.

### Les 128 illustrations des séries 1 à 8

Les [séries 1 à 4](ARTWORK.md#1) fournissent 64 scènes de monde, édifices et lieux fantastiques. Leur répartition dans les packs de l’interface est définie dans [BuiltInPacks.cs](../src/ZHAtlas.Storage/BuiltInPacks.cs).

Les [planches 5 à 8](ARTWORK.md#5) ont été produites avec l’outil intégré OpenAI ImageGen, à partir de textes originaux. Le [script de découpe](../scripts/artwork.ps1) conserve l’alpha et les pixels du rectangle source. Chaque fiche de ces séries indique l’empreinte de la planche, les coordonnées du rectangle dans l’ordre X, Y, largeur, hauteur, les dimensions du tampon et l’empreinte du PNG livré. Les sources de travail restent séparées du catalogue installé.

| Pack | Identifiant stable | Contenu |
|---|---|---|
| [Ports et flottes](../assets/zh-5.json) | `maritime-fleet` | Huit embarcations et épaves, huit équipements portuaires |
| [Bastions des hautes terres](../assets/zh-6.json) | `regional-bastions` | Ouvrages défensifs, franchissements et engins de siège |
| [Lieux maudits](../assets/zh-7.json) | `dark-sites` | Failles, mégalithes, sépultures et ruines fictives, sans lien canonique avec une campagne |
| [Terres sauvages](../assets/zh-8.json) | `regional-biomes` | Milieux aquatiques, peuplements d’arbres, reliefs et biomes |

## Ressources externes retenues

### Kenney · Cartography Pack

L’[auteur](https://kenney.nl/assets/cartography-pack) et sa [publication sur OpenGameArt](https://opengameart.org/content/cartography-pack) indiquent CC0. La notice contenue dans l’archive précise la date de création du 16 juin 2020, l’auteur Kenney et la dispense de crédit obligatoire. Le [fichier de licence fourni](../assets/kenney-license.txt) est inclus.

L’archive examinée comporte **83** PNG dans le dossier Retina, malgré les 85 éléments annoncés sur les pages publiques. La première sélection contient **60 illustrations distinctes**. Les [13 éléments d’itinéraire](#itinéraires-à-lencre) ont ensuite été intégrés séparément. Les versions de définition inférieure, les formes élémentaires, quelques variantes très proches, les planches, les raccourcis et les sources exécutables ou vectorielles restent exclus. Les fichiers PNG sont repris tels quels sous un nom plus descriptif. Le dessin, le cadrage et la transparence restent ceux de l’original.

- [Archive de l’auteur sur OpenGameArt](https://opengameart.org/sites/default/files/cartographypack.zip)
- SHA-256 de l’archive vérifiée `5E0C41C70A4BF54FB7607520EFDA9A1D03A92082E258EC83C6F95C6730B27D85`
- [Catalogue élément par élément](../assets/kenney-catalog.json) avec le chemin d’origine, le nom français, l’identifiant stable, les droits, les dimensions et l’empreinte de chaque PNG.
- [Script d’import reproductible](../scripts/kenney-import.ps1) sans accès réseau. Il ne traite que la liste autorisée après contrôle de l’empreinte de l’archive.

Pour reproduire cet import depuis la racine du dépôt, dans PowerShell 7, donner le chemin de la copie locale de l’archive vérifiée.

```powershell
./scripts/kenney-import.ps1 -Archive "C:\Sources\cartographypack.zip"
```

Le script remplace uniquement les fichiers sélectionnés et les deux fichiers du catalogue Kenney. Le logiciel installé les possède déjà. Aucune récupération réseau au démarrage.

### Kenney · ZH Isometric Miniatures

Sélection du 18 décembre 2026. Le [catalogue isométrique](../assets/iso-catalog.json) réunit **141 tampons** à partir de trois lots publiés par l’auteur sous CC0. Les fiches de son site et les notices des archives sur OpenGameArt ont été recoupées. Les versions indiquées ci-dessous sont celles des fichiers de licence inclus.

| Fonds d’origine | Archive vérifiée | Motifs examinés | Retenus | Utilisation |
|---|---|---:|---:|---|
| [Isometric Miniature Dungeon](https://kenney.nl/assets/isometric-miniature-dungeon) | [Dungeon Pack 2.3](https://opengameart.org/content/isometric-miniature-dungeon) | 72 | 66 | Dallages, marches, piliers, portails, ouvertures, murs courbes, réserves et mobilier |
| [Isometric Miniature Library](https://kenney.nl/assets/isometric-miniature-library) | [Library Pack 2.1](https://opengameart.org/content/isometric-miniature-library) | 36 | 29 | Rayonnages, pupitres, sièges, vitrines, chandeliers et tables |
| [Isometric Miniature Farm](https://kenney.nl/assets/isometric-miniature-farm) | [Isometric Miniature Farm 2.0](https://opengameart.org/content/isometric-miniature-farm) | 57 | 46 | Cultures, meules, clôtures, charpentes, toitures et accès aux granges |

La vue isométrique de ces miniatures en pierre blonde et bois sombre convient aux intérieurs et aux bâtiments. Les ombres de contact présentes dans certains dessins sont conservées. Pour une scène homogène, désactiver l’ombre supplémentaire et le contour de l’outil, puis commencer avec une largeur de dalle de 256 pixels. La largeur native indiquée dans le catalogue conserve l’échelle des objets par rapport à cette dalle.

Une seule orientation par modèle a été retenue. Les parties trop semblables, les simples miroirs, les séries d’animation, les variantes d’angle et les scènes de présentation sont exclues. Les états ouverts, fermés, vides, garnis ou brisés ont une utilité distincte en jeu. Les marges totalement transparentes des planches de 256 × 512 ont été retirées pour que le tampon soit centré sur le dessin. Aucun redimensionnement ni recoloriage. Le tableau `sourceBounds` donne la colonne, la ligne, la largeur et la hauteur d’origine de la zone conservée.

| Fichier original | SHA-256 |
|---|---|
| [Dungeon Pack (2.3).zip](https://opengameart.org/sites/default/files/Dungeon%20Pack%20%282.3%29.zip) | `187A0888451317FE47CAAC5F26E984BB79C5DDCE9B8630926F0F5D9C0247D343` |
| [Library Pack (2.1).zip](https://opengameart.org/sites/default/files/Library%20Pack%20%282.1%29.zip) | `E8AC573B289E04D06AE2FEB174C526AEB6456C0655663CC4B3820942C8BD128F` |
| [kenney_isometricminiaturefarm.zip](https://opengameart.org/sites/default/files/kenney_isometricminiaturefarm.zip) | `6DD0DB7D26CB2999FD4A7A28E25B4727E61DAFAF1662CAC364EB97172A027268` |

Le [script de reconstruction](../scripts/iso-import.ps1) utilise PowerShell 7 et System.Drawing sous Windows et ne nécessite aucun accès réseau. Il refuse les archives dont l’empreinte diffère.

```powershell
./scripts/iso-import.ps1 -Dungeon "C:\Sources\Dungeon Pack (2.3).zip" -Library "C:\Sources\Library Pack (2.1).zip" -Farm "C:\Sources\kenney_isometricminiaturefarm.zip"
```

## Ressources originales

Les inventaires JSON du dossier [assets](../assets/) identifient séparément les collections illustrées ZH et leurs sources. Les textures calculées proviennent de [Pigments.cs](../src/ZHAtlas.Rendering/Pigments.cs). Les contours, les réseaux et les choix de placement proviennent du [générateur local](../src/ZHAtlas.Generation/). La démo Descordia emploie des toponymes inventés pour montrer les possibilités d’édition. Ils ne définissent aucun élément canonique de l’univers RP.

## Itinéraires à l’encre

Les cinq chemins et les huit flèches de [routes-catalog.json](../assets/routes-catalog.json) proviennent du [Cartography Pack de Kenney](https://opengameart.org/content/cartography-pack) sous CC0. Les 13 PNG Retina de 128 × 128 sont conservés sans modification. Les [deux archives de transfert](../optional-packs/README.md) emploient les mêmes octets sous les identifiants par empreinte du format .zhpack. Les références publiques et privées servent des usages différents dans l’éditeur. L’inventaire recense chaque dessin une fois.

## Pistes libres évaluées

| Source et auteur | Licence déclarée | Potentiel et limite | État |
|---|---|---|---|
| [Fantasy Town Kit, Kenney](https://kenney.nl/assets/fantasy-town-kit) | CC0 | Architectures modulaires 3D. Une campagne de rendu cohérente en vue oblique et verticale serait nécessaire | Non intégré |
| [Fantasy Parchment Set, MELLE / Melissa Krautheim](https://opengameart.org/content/fantasy-parchment-set) | CC0 | Feuillets, parchemins et lettres pour les fiches du monde, distincts des textures répétables. Crédit apprécié par l’autrice | Non intégré |
| [Ink Hand Drawn Forest Tileset, GaidamakUA](https://opengameart.org/content/ink-hand-drawn-forest-tileset) | CC0 déclaré sur la fiche | Forêt à l’encre. Des brosses tierces sont mentionnées. Vérifier les conditions d’origine avant toute reprise | En attente de clarification |
| [Topographic Map Images, Of Far Different Nature](https://opengameart.org/content/topographic-map-images) | CC0 déclaré sur la fiche | Reliefs d’après des données réelles. La provenance de chaque élément est à confirmer et le style correspondrait davantage à une carte moderne | Non intégré |

Une licence libre ne dispense ni de vérifier les sources tierces ni d’évaluer la qualité graphique. Les candidates restent en dehors des archives tant que leurs fichiers et droits n’ont pas été vérifiés. Les illustrations des concurrents citées dans l’étude servent uniquement de références documentaires.

## Textures générées localement

Les [18 motifs de ZH Entertainment](../assets/textures.json) sont calculés par [Pigments.Make](../src/ZHAtlas.Rendering/Pigments.cs). Des champs de bruit périodique, des nuances propres à chaque milieu et des marques de surface produisent des tuiles de 512 × 512 pixels. Aucune photographie ni texture tierce n’entre dans ce calcul.

Chaque fiche associe un identifiant public à la clé `rendererKey` du moteur. Le chemin `procedural://texture/…` identifie un motif généré à la demande en mémoire. Les [tests du rendu](../tests/ZHAtlas.Tests/RenderTests.cs) vérifient la correspondance des clés, l’unicité des identifiants, les droits déclarés et la reproductibilité des vignettes.\n