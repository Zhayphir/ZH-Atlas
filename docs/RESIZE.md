# Dimensions et recadrage

Dans la barre supérieure de l’éditeur, choisir **Redimensionner la carte**, à côté de **Carte**. Cette commande est disponible dans la vue du maître du jeu. Pour obtenir une image de résolution différente en gardant les dimensions du projet, utiliser directement **Exporter**.

## Mise à l’échelle

1. Choisir **Échelle uniforme**.
2. Saisir la largeur ou la hauteur voulue en pixels. L’autre champ se calcule en conservant les proportions du document. Les deux dimensions doivent être comprises entre 64 et 16 384 pixels.
3. Vérifier les dimensions et le pourcentage, puis sélectionner **Redimensionner**. Par exemple, passer de 2 400 × 1 600 à 3 600 × 2 400 multiplie les distances sur la toile et les tailles de dessin par 1,5.

La transformation emploie un même facteur horizontal et vertical. Seules les dimensions du cadre sont arrondies au pixel. Les tailles des symboles, polices, brosses et traits suivent les positions. Le profil de pression, les angles et la forme des courbes sont conservés. Le logiciel adapte la maille, puis la distance représentée par maille si la taille atteint une limite du format. Les distances mesurées sur le terrain restent ainsi cohérentes.

## Extension et recadrage

Choisir **Étendre ou recadrer la toile**. Les deux champs deviennent indépendants. Le schéma gris représente l’ancienne toile, le violet montre la nouvelle. L’ancrage détermine le point commun aux deux rectangles.

| Ancrage | Effet pour 1 200 × 800 → 1 600 × 600 |
|---|---|
| Haut gauche | Ajoute 400 px à droite et retire 200 px en bas |
| Centre | Ajoute 200 px de chaque côté et retire 100 px en haut et en bas |
| Bas droite | Ajoute 400 px à gauche et retire 200 px en haut |

Les neuf ancrages combinent gauche, centre ou droite et haut, centre ou bas. Ce mode conserve les tailles. Les points hors champ restent dans le projet, y compris les tracés qui traversent les bords. Pour retrouver le cadrage précédent, utiliser **Annuler** ou ressaisir les anciennes dimensions avec le même ancrage. Le recadrage ne change aucune autorisation de lecture. Marquer explicitement les données privées et ne distribuer qu’un export joueur contrôlé.

## Intégrité du projet

Les deux modes transforment ensemble les calques visibles, cachés, secrets et verrouillés, les masques, les poignées de Bézier, les fiches, les territoires de toutes les époques et le brouillard de guerre. Les ressources originales, les liens d’univers et les groupes sont conservés. La nouvelle carte est calculée puis validée avant son insertion en une opération d’historique. Si une taille ou une coordonnée dépasse les limites du format, la commande laisse le document initial intact.

Les textures répétées, le grain, les effets de côte et la grille sont recalculés dans le repère du document. Le décalage de grille repart de l’origine de la nouvelle toile. Ces détails peuvent donc différer après transformation. Les notes de génération et autres textes libres restent inchangés.

## English quick guide

Choose **Resize map** next to **Map** in GM view. **Uniform scaling** links width and height, scales drawings and keeps measured distances consistent. **Extend or crop canvas** changes the frame only. Pick one of nine anchors. Grey shows the current frame, purple shows the new one. Offscreen content stays in the document. Undo restores the previous layout. Use the export dialog to change only the output image resolution.

## Tests

Les [tests automatisés](../tests/ZHAtlas.Tests/MapSizeTests.cs) vérifient les neuf ancrages, le retour à la toile initiale, les positions et poignées, l’échelle, la grille, les masques, l’opacité du brouillard à l’export joueur, les limites du format et l’annulation.

```powershell
dotnet test tests/ZHAtlas.Tests/ZHAtlas.Tests.csproj -c Debug --no-restore --filter 'FullyQualifiedName~MapSizeTests' -m:1
```\n