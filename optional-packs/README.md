# Packs optionnels pour ZH Atlas

Les 13 dessins sont aussi intégrés à ZH Atlas et directement accessibles dans **Plugins**. Ces deux archives séparées permettent de les installer sur un autre PC qui ne les possède pas encore.

| Archive | Tampons | Usages |
|---|---:|---|
| [Chemins à l’encre](Chemins%20%C3%A0%20l%E2%80%99encre.zhpack) | 5 | Route droite, virage, bifurcation, carrefour et place terminale |
| [Flèches tactiques](Fl%C3%A8ches%20tactiques.zhpack) | 8 | Pointe, segment, deux virages, embranchement, croisement, terminaison et flèche courte |

## Installer hors connexion

1. Dans ZH Atlas, ouvre **Plugins** puis **Installer des .zhpack**. Sélectionne une archive ou les deux. Garde les fichiers compressés.
2. Retrouve le pack parmi les ressources personnelles et active-le si nécessaire. Son nom reprend celui du fichier. Une nouvelle installation du même contenu conserve les réglages locaux.
3. Sélectionne un tampon. Pour commencer, règle la grille carrée et la largeur des tampons à 128 px. Place les motifs sur des centres régulièrement espacés et tourne les virages par quarts de tour. Désactive l’ombre et le contour pour conserver le dessin à l’encre.

Chaque pièce est un tampon indépendant. Tu peux déplacer, tourner, redimensionner et grouper les pièces. Les pièces ne se raccordent pas automatiquement. Une seule archive suffit pour utiliser sa série.

## Provenance et droits

Kenney a créé ces images pour le [Cartography Pack](https://opengameart.org/content/cartography-pack) du 16 juin 2020. Les PNG proviennent du dossier `PNG/Retina/` de [l’archive originale](https://opengameart.org/sites/default/files/cartographypack.zip). Les pixels, la transparence et les dimensions de 128 × 128 ont été conservés.

La [notice originale de Kenney](LICENSE-Kenney.txt) indique [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). L’utilisation commerciale et la redistribution sont permises. Le crédit « Kenney.nl » est apprécié et facultatif.

Le [catalogue](catalog.json) rassemble les noms français et anglais, les identifiants de contenu, les empreintes SHA-256 des packs et des images, les chemins source, les métadonnées d’auteur et les droits. L’application embarque les crédits dans chaque archive. Seuls les deux fichiers `.zhpack` sont nécessaires pour l’installation.

## Reconstruction et vérification

Avec le SDK .NET 10 et l’archive source déjà présente, exécuter à la racine du dépôt sous Windows.

```powershell
dotnet run --file scripts/optional-packs.cs -- "C:\Sources\cartographypack.zip"
```

Le [générateur](../scripts/optional-packs.cs) vérifie l’empreinte de l’archive et l’absence de doublons entre les deux packs. Il installe puis réinstalle les deux packs dans une bibliothèque temporaire, ouvre à nouveau le catalogue, compare les données graphiques et les crédits, puis teste la désactivation, la réactivation et la suppression. Il refuse d’écraser un fichier de contenu différent. Un second argument désigne un autre dossier de sortie.

## English

**Ink paths** includes five modular road stamps. **Tactical arrows** includes eight route markers and segments. In ZH Atlas, open **Plugins → Install .zhpack files** and select one or both archives. Keep them compressed. The installed names use the French filenames. English keywords are available for search.

Start with 128 px stamps at 128 px grid intervals. Disable shadows and outlines, then rotate the independent pieces in quarter turns. Kenney’s original PNGs are distributed under CC0 1.0. See the [source and license inventory](catalog.json) and [Kenney’s notice](LICENSE-Kenney.txt).
