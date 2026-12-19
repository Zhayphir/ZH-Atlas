# Importer une illustration SVG

ZH Atlas convertit les illustrations SVG simples en PNG transparent sur la machine. Le tampon obtenu reste déplaçable, redimensionnable et orientable. Ses points vectoriels ne sont plus modifiables dans l’application. Conserver le fichier source pour refaire un export plus grand si nécessaire.

Les projets et packs enregistrent uniquement les pixels PNG et le nom de la ressource importée. Pour un fichier complexe, convertir le texte en chemins, appliquer les transformations à la géométrie et utiliser des couleurs unies. Si le dessin exige des dégradés ou des effets, exporter un PNG depuis le logiciel d’origine.

## Exemple accepté

Cette montagne illustrée tient dans un carré de 64 unités. Le tampon importé mesure 512 × 512 pixels.

```xml
<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512" viewBox="0 0 64 64">
  <g stroke="#382f3a" stroke-width="2" stroke-linejoin="round">
    <path fill="#a28b77" d="M3 53L19 29L23 33L34 8L45 30L49 26L61 53Z"/>
    <path fill="#60586a" d="M34 8L45 30L49 26L61 53H44L37 39L30 36Z"/>
    <path fill="#fff2d4" d="M34 8L43 26L35 22L31 27L27 23Z"/>
  </g>
</svg>
```

## Sous-ensemble accepté

- Une racine `svg` dans l’espace de noms SVG standard, ou sans espace de noms. Préciser `width` et `height` ou une `viewBox` valide. Unités numériques ou `px`, point décimal, mise à l’échelle uniforme centrée `xMidYMid meet`. Sans dimensions explicites, les dimensions de la boîte de vue sont utilisées.
- Groupes `g` et formes `rect` avec coins arrondis facultatifs, `circle`, `ellipse`, `line`, `polygon`, `polyline`, `path`. Les chemins utilisent les commandes SVG géométriques de Skia, notamment les droites et courbes de Bézier.
- Présentation par attributs `fill`, `stroke`, `stroke-width`, `stroke-linecap`, `stroke-linejoin`, `fill-rule`, `fill-opacity` et `stroke-opacity`. Ces attributs peuvent être hérités. L’attribut `opacity` est admis sur les seules formes. Il multiplie séparément les opacités du fond et du trait.
- Couleurs `#RGB`, `#RRGGBB`, `none`, `transparent`, `black`, `white`, `red`, `green`, `blue`, `yellow`, `gray`, `grey`. Les opacités sont comprises entre 0 et 1.

## Contrôles et limites

Un élément ou un attribut hors liste entraîne le refus du document. Aucun navigateur n’intervient. Les scripts, gestionnaires d’événement, DTD, instructions de traitement, références de fichiers ou réseaux, images incorporées, liens, polices, texte, CSS, transformations, calques SVG imbriqués, filtres, masques, symboles référencés et animations sont exclus. Les formes sans résultat visible sont refusées lorsque le rendu entier est transparent.

| Limite par fichier | Valeur |
|---|---:|
| Entrée | 1 Mio |
| Éléments XML | 2 048 |
| Profondeur XML, racine à 0 | 24 |
| Attributs par élément | 24 |
| Largeur ou hauteur de sortie | 4 096 px |
| Surface de sortie | 8 388 608 px |
| Longueur du champ de chemin | 65 536 caractères |
| Commandes et nombres par chemin | 8 192 jetons |
| Points Skia cumulés | 24 000 |
| Valeur absolue des coordonnées | 65 536 |
| Largeur du trait avant et après mise à l’échelle | 1 024 unités et 8 192 px |
| Budget de surfaces dessinées, estimation par boîtes englobantes | 160 millions de pixels |

Le contrôle XML précède la construction du document. Il interdit les DTD et désactive le résolveur de ressources, conformément aux paramètres documentés par Microsoft pour [DtdProcessing](https://learn.microsoft.com/en-us/dotnet/api/system.xml.xmlreadersettings.dtdprocessing?view=net-10.0) et [XmlResolver](https://learn.microsoft.com/en-us/dotnet/api/system.xml.xmlreadersettings.xmlresolver?view=net-10.0). La géométrie passe ensuite par le [lecteur de chemins de SkiaSharp](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.skpath.parsesvgpathdata) et le moteur raster. La [spécification SVG 2](https://www.w3.org/TR/SVG2/coords.html) décrit l’ajustement de la boîte de vue.

Le traitement se déroule dans le processus de l’application. Les limites réduisent la charge des documents complexes. Elles ne constituent pas une isolation du décodeur natif. Voir [SafeSvg.cs](../src/ZHAtlas.Storage/SafeSvg.cs) et [les tests d’import](../tests/ZHAtlas.Tests/SvgTests.cs).\n