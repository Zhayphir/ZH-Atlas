# Érosion thermique

À la création d’une carte procédurale, régler **Érosion thermique** de 0 à 100. La valeur initiale 0 préserve la génération habituelle. Pour comparer deux reliefs, garder la même graine, les mêmes dimensions et les autres paramètres identiques. Essayer 40 pour adoucir les crêtes ou 100 pour renforcer l’effet. La démonstration Descordia garde sa recette d’origine.

Le moteur travaille avant de définir le niveau marin et les biomes. À chaque passage, une cellule plus haute cède une fraction de sa différence de hauteur au voisin plus bas, uniquement pour la partie qui dépasse le seuil de pente. Les échanges utilisent les quatre voisins directs et s’appliquent simultanément. Aucun transfert ne franchit les bords. La somme des hauteurs est conservée à l’arrondi numérique près.

L’intensité commande jusqu’à 25 passages sur les hauteurs continentales et les crêtes locales. Le quota de terres reste celui demandé avant l’ajout des îlots et lacs. Les côtes, le relief rocheux et les emplacements favorables aux villes et aux cours d’eau peuvent changer. La graine et les paramètres reproduisent la même carte. Les contours, textures, objets, routes et fiches restent éditables.

Le projet enregistre les résultats. Pour retrouver une recette exacte, conserver les valeurs des curseurs avec la graine. Ce réglage intervient lors de la génération et ne modifie aucun projet existant. Il ne simule ni pluie ni transport fluvial de sédiments.

## English

Set **Thermal erosion** from 0 to 100 when generating a map. Zero preserves the original terrain algorithm. Increasing the setting redistributes material on steep slopes before calculating the shoreline and biomes. Keep all other values and the seed fixed for a direct comparison. Existing projects and the Descordia example are unchanged. The project stores editable results. Save your generation settings separately to reproduce a recipe.

## Tests

[ErosionTests.cs](../tests/ZHAtlas.Tests/ErosionTests.cs) couvre la stabilité des pentes douces, les bords fermés, la conservation des hauteurs, le déterminisme, la valeur par défaut, les valeurs invalides et les proportions extrêmes de la toile. [GenerationTests.cs](../tests/ZHAtlas.Tests/GenerationTests.cs) vérifie également le contenu de la démonstration.

```powershell
dotnet test tests/ZHAtlas.Tests/ZHAtlas.Tests.csproj -c Debug --no-restore --filter 'FullyQualifiedName~ErosionTests|FullyQualifiedName~GenerationTests' -m:1
```\n