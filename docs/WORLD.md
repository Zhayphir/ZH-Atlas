# Univers et chronologie de campagne

Les fiches et les zones font partie du projet local `.zhatlas`. Elles sont facultatives. Une ancienne carte s’ouvre en mode **Géographie**, à l’époque actuelle, avec ses fiches existantes et une chronologie vide.

## Construire un univers

1. Choisir **Univers** et cliquer sur la carte pour placer une fiche. Indiquer le type, le nom, les notes, l’année d’apparition et la position. Cocher la confidentialité MJ pour un secret. Le nom peut être identique à celui d’une autre fiche.
2. Ouvrir **Fiches de l’univers** pour chercher, trier, centrer, modifier ou supprimer des fiches. Une suppression retire les zones et les relations de la fiche. L’annulation restaure l’ensemble.
3. Dans **Univers**, choisir **Tracer un territoire**, puis sélectionner le polygone seul sur un calque modifiable. **Associer à l’univers** propose **Territoire daté** et **Brouillard de guerre**. La conversion déplace le polygone du dessin vers les données d’univers. Les côtés deviennent droits.
4. Pour un territoire, choisir sa fiche, son thème, son année de début, sa couleur et sa confidentialité. La carte affiche alors ce thème à cette date. La légende reprend les noms et les couleurs actifs.
5. Dans **Gérer les zones et les liens**, modifier les propriétés, retirer une zone ou ajouter une relation entre deux fiches. Pour refaire un contour, tracer son remplaçant puis retirer l’ancien. Les zones de brouillard restent actives à toutes les époques jusqu’à leur suppression.

## Lire l’histoire

Le curseur **Chronologie** avance par changement historique. L’année s’affiche pendant le déplacement et s’applique au relâchement. Le champ **Aller** accepte aussi les années négatives et les dates intermédiaires. **Époque actuelle** montre la dernière situation connue et les relations sans date de fin. Le projet mémorise le thème et l’époque.

Pour chaque couple fiche et thème, l’année la plus récente atteinte donne les contours actifs. Tous les polygones de cette année se cumulent. Pour représenter un royaume continental et ses deux îles en l’an 80, attribuer l’année 80 aux trois zones. Pour montrer la perte d’une île en l’an 125, créer les deux contours conservés à l’année 125. Les zones de 80 restent consultables en revenant dans le temps. Les changements sont instantanés, sans interpolation.

| Thème | Informations visibles en plus du fond de carte |
|---|---|
| Géographie | Fond, dessins et éventuel brouillard |
| Politique, démographie, religions, répartition des races | Zones et légende du thème choisi |
| Économie | Zones et liens commerciaux |
| Armées | Zones, alliances et guerres |
| Diplomatie | Zones et toutes les relations actives |

Une relation est active du début à la fin inclus. Les sept types disponibles sont alliance, guerre, commerce, neutralité, rivalité, vassalité et rattachement. Pour une vassalité ou un rattachement, la première fiche est le vassal ou le lieu dépendant. Le sens figure sur les fiches. Les traits sur la carte relient les deux positions à vol d’oiseau. Les données démographiques ou économiques sont renseignées manuellement.

## Générer des royaumes

Avec au moins un royaume et la création des fiches activée, le générateur choisit en priorité des capitales éloignées les unes des autres et à l’intérieur des terres. Un calcul de temps de parcours depuis chaque capitale répartit le territoire. Les pentes, le relief élevé et les traversées maritimes coûtent davantage que les plaines. Une île peut dépendre d’un royaume voisin. La superficie est estimée sur la grille initiale en utilisant l’échelle de la carte. Les pourcentages de chaleur et d’humidité sont des indices de génération. Ces valeurs dans les notes restent modifiables et ne sont pas recalculées après une retouche.

Les fiches de royaume se placent sur les capitales. Les autres villes reçoivent une relation de rattachement à leur royaume en l’an zéro. Le nombre de capitales peut rester inférieur à la demande si les terres ne permettent pas d’espacer les étiquettes. La quantité de symboles de ville dépend du réglage des villes. Sans royaume, avec l’option désactivée ou dans la démonstration Descordia, les nouveaux liens et territoires automatiques sont désactivés.

Choisir **Politique** pour découvrir les territoires de l’an zéro, écrêtés aux terres. Les frontières pointillées du dessin géographique initial s’effacent dans ce thème afin de suivre les modifications historiques. Les étiquettes et symboles générés conservent leurs propres coordonnées et leur propre texte. Les originaux suivent la confidentialité et la date de la fiche. Les copies manuelles ont leurs propres réglages. Par prudence, les pointillés initiaux disparaissent dans l’aperçu joueur dès qu’une fiche liée est cachée. Si une fiche cachée est supprimée, ses dessins liés restent marqués privés.

## Préparer une partie

**Conserver le projet, ses sauvegardes et sa miniature du côté MJ.** La vue joueur sert à vérifier le rendu sur le poste du MJ. Elle ne verrouille pas le logiciel. Partager une image exportée avec l’option joueur. Contrôler l’aperçu avant de la transmettre.

- Les fiches futures, secrètes ou ancrées dans le brouillard, bord compris, disparaissent de la vue joueur avec leurs zones et leurs relations. Les liens et territoires marqués secrets sont exclus avant le calcul de la chronologie publique. Une conquête secrète laisse donc visible la dernière frontière publique.
- Les objets et les calques marqués secrets sont écartés avant le dessin. Le brouillard couvre le reste en dernier, avec un aperçu translucide pour le MJ et un aplat opaque pour les joueurs. Entourer intégralement les dessins à cacher, y compris ombres et textes qui pourraient dépasser.
- Les notes publiques, les noms des calques publics, les textes libres et les copies d’objets doivent être relus par le MJ. Le logiciel ne déduit aucune confidentialité du sens de ces contenus.
- Les exports joueur PDF et SVG sont aplatis. Les fichiers de tuiles conservent le brouillard. L’export joueur par calque est refusé en présence de brouillard. Le modèle de rendu intermédiaire peut contenir des objets recouverts, il doit rester en mémoire et ne doit jamais être distribué.

## English quick guide

In **World**, place a record on the map. Use **Draw a region**, select one unlocked polygon and choose **Dated territory** or **Fog of war**. Assign territories to a record, theme and year. All areas at the latest applicable year for that record and theme are shown together. Use **Timeline** or type a year, then choose **Go**. Open **Manage zones and links** to update areas, create dated relationships and remove fog. Return to **Present day** to show the latest state.

Keep the project, backups and thumbnails private. Player view is a GM preview. For players, share a flattened player export after checking all public notes and artwork, including copies and labels. Mark sensitive layers and objects as GM only. Fog covers only the selected area.

Generate a map with kingdoms and record creation enabled. Open **Politics** for the starting borders and **Diplomacy** for towns’ jurisdiction links. The generator estimates area, heat and moisture at creation time. These editable notes remain static after a drawing change. Original labels and symbols follow their record’s visibility. Copies are independent.

## Vérification

Depuis la racine du dépôt sous Windows, avec le SDK .NET 10 et les dépendances restaurées.

```powershell
dotnet test tests/ZHAtlas.Tests/ZHAtlas.Tests.csproj -c Debug --no-restore --filter 'FullyQualifiedName~WorldTests|FullyQualifiedName~GenerationTests' -m:1
```

Les tests [WorldTests](../tests/ZHAtlas.Tests/WorldTests.cs) couvrent les thèmes, l’historique public et privé, les relations, les années négatives, les homonymes, l’annulation, la sérialisation, les références invalides, la comparaison de pixels entre aperçu et PNG, le brouillard en tuiles et le refus des calques joueurs en présence de brouillard. Les [tests de génération](../tests/ZHAtlas.Tests/GenerationTests.cs) contrôlent aussi la reproductibilité, les capitales à l’intérieur de leurs territoires, les rattachements, la compatibilité de Descordia et le maintien du secret après suppression. Ils n’automatisent pas les gestes WPF.\n