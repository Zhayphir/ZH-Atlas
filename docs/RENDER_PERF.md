# Rendu logiciel et placement de tampons

Mesures locales du 18 décembre 2026 sur Windows 11 x64, SDK .NET 10.0.405 et SkiaSharp 4.159.0, configuration Release. Les tableaux isolent le calcul logiciel. Le transfert du résultat à WPF, le traitement des entrées et l'affichage par le moniteur ont leurs propres délais.

## Déplacer une sélection de 500 objets

Le [test comparatif](../tests/ZHAtlas.Tests/RenderPerformanceTests.cs) reprend la disposition du [scénario WPF](../src/ZHAtlas.App/DragBenchmark.cs). Un calque de 2 400 × 1 600 contient 8 000 tampons, 1 000 étiquettes et 1 000 rivières sur une grille de 100 × 100 emplacements. Une sélection centrale de 25 × 20 objets se déplace alternativement de 16 pixels en abscisse et de 8 pixels en ordonnée.

Deux moteurs indépendants reçoivent le même état de la carte. Après un affichage initial et trois déplacements de chauffe, chaque paire commence par le rendu complet, puis le rendu incrémental. Le chronomètre s'arrête après le calcul de chaque image BGRA prémultipliée. Une comparaison hors chronométrage vérifie ensuite l'égalité de tous les octets. Les deux moteurs bénéficient des caches usuels de terrain et de ressources. Les déplacements des objets dans le modèle sont effectués avant le chronométrage.

| Méthode sur 24 déplacements | Médiane | 95e centile | Maximum |
|---|---:|---:|---:|
| Rendu complet avec `Draw` | 88,92 ms | 115,15 ms | 125,70 ms |
| Rendu incrémental avec `DrawIncremental` | 7,83 ms | 10,75 ms | 10,87 ms |

La zone à transférer a représenté **6,16 %** de l'image. Les chiffres du tableau proviennent de la validation après intégration des filtres locaux. Une exécution précédente avait mesuré respectivement 62,45 et 5,85 ms de médiane, 118,19 et 9,50 ms au 95e centile. D'autres activités sur la machine peuvent faire varier ces résultats. L'ordre des opérations est fixe. La médiane est la valeur d'indice 12 après tri des 24 durées et le 95e centile est la 23e valeur. Une sélection dispersée peut imposer de redessiner l'image entière. Ce banc ne suffit pas à établir une cadence de 60 images/s dans l'application.

## Utiliser la surface persistante

- Conserver un [MapRenderer](../src/ZHAtlas.Rendering/MapRenderer.cs) et un `SKBitmap` BGRA8888 prémultiplié modifiable par vue. Un seul travailleur utilise le moteur et la surface à la fois.
- Appeler [DrawIncremental](../src/ZHAtlas.Rendering/Preview.cs) sur un instantané du document. Le moteur adapte le dessin aux dimensions du bitmap. Il reprend les calques dans leur ordre et conserve le tri vertical, la fusion et les effets.
- Le rectangle en pixels renvoyé couvre le nouvel emplacement des objets modifiés et leur ancienne emprise. Un rectangle vide signale qu'aucun transfert n'est requis. Si une image calculée n'a pas été présentée, transmettre aussi son rectangle lors de la prochaine mise à jour ou recopier le bitmap complet.
- Remplacer les objets, tableaux de sommets et octets des images lors des modifications. Le cache s'appuie sur leur identité. Une écriture directe dans le bitmap entre deux appels rend la comparaison invalide.

Le moteur parcourt les références des objets et conserve leurs emprises par calque. Il rejoue les primitives qui chevauchent le rectangle modifié sur une surface temporaire aux dimensions de l'image, puis recopie le rectangle seul. Cette méthode garde la même géométrie de rastérisation aux bords des tracés. À l'échelle 1:1, la copie du terrain se limite aussi au rectangle. La surface de travail représente au plus 32 Mio pour 8 388 608 pixels. Les autres caches et surfaces de composition s'ajoutent à ce montant. Au-delà de ce seuil, le moteur utilise le rendu complet.

Les changements de cible, de ressources privées, de vue joueur, de réglages généraux et de propriétés de calque imposent un nouveau calcul complet. Un changement de masque, de trait à pression, de courbe avec poignées ou d'étiquette à mise en page complexe invalide également toute l'image. Après une erreur, le prochain calcul repart d'une image entière. Les exports conservent leur moteur indépendant et leur propre découpage en bandes.

## Masques, colorimétrie et raccords

Les traits `MaskHide` et `MaskReveal` sont appliqués dans l'ordre de création sur un masque blanc. Le premier retire de l'opacité et le second en restitue. La douceur et l'opacité du pinceau modulent le résultat. L'inversion s'applique après les traits, quand le masque est actif et possède au moins un trait visible. L'écrêtage terre ou eau s'applique ensuite aux objets du calque. Le fond géographique reste commun à toute la carte. Le masque est un outil graphique. Pour protéger une information, la marquer secrète et exporter en vue joueur.

Les réglages de saturation, de luminosité et de sépia agissent sur la surface isolée des objets après application des masques et avant sa fusion avec les autres calques. La saturation et la luminosité valent 1 au repos, le sépia vaut 0. Ces valeurs sont implicites pour les anciens fichiers. Les illustrations et couleurs sources restent intactes. Pour obtenir une variante monochrome, régler la saturation à 0 et le sépia à 0. Un sépia de 1 applique la matrice sépia complète aux couleurs sources. La luminosité multiplie les couleurs résultantes. Les réglages généraux de la carte s'appliquent ensuite à l'ensemble de la scène avant la grille.

Le test de découpage superpose une texture, un masque doux, une révélation partielle, un écrêtage sur terre, des réglages de couleur locaux et une fusion par multiplication. Les neuf tuiles du ZIP de 2 440 × 2 336 pixels sont comparées au PNG par bandes sur tous les pixels. Un second contrôle compare 705 pixels de la première jonction à un dessin continu. Il tolère au plus 9 niveaux cumulés de différence sur les trois composantes RVB en raison de l'anticrénelage.

## Espacement de 100 000 tampons

L'[index de placement](../src/ZHAtlas.Editor/StampIndex.cs) utilise des grilles de plusieurs tailles. Un tampon occupe une seule cellule selon son centre et son diamètre après application du coefficient d'espacement. Les cellules candidates sont recherchées à chaque échelle, puis la règle de distance d'origine détermine la collision. Les éléments tangents restent autorisés. Ajouter les nouvelles poses à l'index au fil du geste et le reconstruire si le calque ou le coefficient change.

Le [test de charge](../tests/ZHAtlas.Tests/StampIndexTests.cs) répartit 100 000 tampons de largeur 7 à 56 sur 16 384 × 16 384 unités, avec un coefficient de 0,55. Les 2 048 recherches ont produit les mêmes 974 collisions avec les deux méthodes.

| Opération | Temps total |
|---|---:|
| Parcours linéaire direct | 732,91 ms |
| Construction de l'index | 32,35 ms |
| Requêtes sur l'index construit | 5,22 ms |

La construction a alloué 11,77 Mio sur le thread de mesure, cumul des allocations pendant cette opération. Les gestes très courts peuvent ne pas amortir ce coût. Une concentration inhabituelle de tampons dans une même cellule augmente le coût local. Les essais différentiels couvrent aussi l'ajout en cours de geste, les coordonnées négatives, les tangences et cinq coefficients d'espacement.

## Préversion 0.4.2 · éviter les parcours répétés

Quand une côte est modifiée, l’aperçu invalide tout le cadre. Un dessin partiel ou une tuile de détail peut donc reprendre directement l’image de fond recalculée lors du dernier dessin complet. Le cadre de prévisualisation compte les gommes, les traits de masque visibles pour le public courant et les tampons par calque. Il met les compteurs à jour lors du remplacement, de l’ajout ou du retrait des objets. Un changement de calque ou de public réinitialise les indicateurs concernés. Le rendu complet des exports et le calcul des bornes des objets restent indépendants.

Test `MixedLayerMoves500Of10000` sous .NET 10.0.16 le 18 décembre, 24 déplacements après chauffe. Surface modifiée de 6,16 % et pixels identiques à une image complète après chaque déplacement. Les médianes du dessin local passent de 5,48 à 4,80 ms et les p95 de 11,33 à 7,89 ms. Le dessin complet passe de 55,57 à 60,18 ms en médiane sur les mêmes exécutions. Ces relevés ponctuels sur une machine partagée ne prédisent pas les temps de présentation WPF. Les deux scénarios `IndexedLayerFlagsFollowReplacementsRemovalAndTerrainChanges` vérifient séparément les pixels de la vue d’ensemble et d’une tuile après chaque mutation, avec et sans secrets.

## Reproduire les mesures

Depuis la racine du dépôt après restauration des dépendances, exécuter séparément les deux suites pour éviter qu'elles ne se concurrencent. La variable de session augmente le nombre de mouvements de trois à vingt-quatre et les recherches de 64 à 2 048. Aucun test ne suppose une durée maximale sur d'autres machines.

```powershell
$env:ZH_RENDER_BENCH = '1'
dotnet test tests/ZHAtlas.Tests --no-restore -m:1 -c Release --filter FullyQualifiedName~RenderPerformanceTests --logger 'console;verbosity=detailed'
dotnet test tests/ZHAtlas.Tests --no-restore -m:1 -c Release --filter FullyQualifiedName~StampIndexTests --logger 'console;verbosity=detailed'
Remove-Item Env:ZH_RENDER_BENCH
```\n