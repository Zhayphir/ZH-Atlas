# Carnet des voies · Paths and regions

![Les dix styles rendus par ZH Atlas](voies.png)

## Dessiner une province avec F

1. Dessine une île avec **Terres** (M). Sélectionne **Territoires** (F) sur un calque visible et modifiable. Le mode initial **Frontière et territoire** lie le tracé à la zone qu’il ferme. Tu peux indiquer son nom avant le premier clic ou choisir **Frontière seule** pour dessiner le trait sans remplissage.
2. Pour une **boucle intérieure**, place trois sommets ou davantage. Reviens près du départ ou clique sur **Fermer la boucle**. Tu peux aussi composer la boucle avec plusieurs traits. Termine chaque trait par Entrée. Un raccord à une frontière existante termine le segment.
3. Pour une **province côtière**, commence tout près du rivage. Continue sur terre puis clique dans la mer. Le dernier segment s’arrête à la première rive. Le logiciel suit le vrai contour de l’île pour fermer la zone. Décide avant le dernier clic si tu veux le **Petit territoire**, le **Grand territoire** ou **Les deux territoires**. Les deux surfaces reçoivent des teintes différentes.
4. Choisis **Province** ou **Zone hachurée** et le pourcentage de remplissage. La couleur du trait sert à la première surface. Le territoire est placé sous la frontière dans le même calque. **Ctrl+Z** annule ensemble la dernière frontière et les surfaces créées par ce geste. Une frontière ouverte sans nouvelle surface fermée reste éditable.
5. Avec **Sélection** (V), clique dans le territoire puis sur **Remplissage et frontière** pour le nommer, le recolorer ou modifier sa transparence. Le nom est consultable dans la liste des objets. Pour l’afficher sur la carte, utilise **Texte** (T). Dans le mode **Île ou polygone** (G), dessine directement un polygone sur la terre.

### Retoucher le remplissage et la frontière

![Réglages de la province et de sa frontière commune](territory.png)

- Le dernier territoire créé est proposé dans **Territoires → Modifier un tracé**. Sélectionne une autre entrée du calque pour retrouver une ancienne zone, même après réouverture ou avec une opacité nulle. Tu peux aussi utiliser **V** sur la carte. Clique sur **Remplissage et frontière**.
- L’onglet **Territoire** propose le nom, la couleur, la proportion de remplissage et l’opacité globale. À 50 % de remplissage et 80 % d’opacité, l’aplat de base atteint 40 % avant les effets de calque. Les hachures et le contour éventuel s’ajoutent à cette base. Pour un polygone libre, coche **Contour de la surface** et règle sa taille. Son contour reprend la teinte du polygone.
- L’onglet **Frontière** règle la couleur, l’épaisseur en pixels de carte et l’opacité du trait. Une limite commune a un seul aspect. Depuis cette limite, choisis la zone dans la liste de l’onglet **Territoire**. Depuis une zone délimitée par plusieurs traits, choisis le trait dans **Frontière**. Les coordonnées distinguent leurs extrémités. Une ligne ouverte seule ne possède aucun remplissage.
- **Aperçu en direct** montre tes réglages sur la carte, avec les textures, les autres calques et le littoral. Décoche pour comparer avec la version d’origine. Recoche pour revoir tes retouches. La molette zoome sous le curseur. Fais glisser la carte pour déplacer la vue. Le bouton **Ajuster la carte** rétablit la vue complète.
- **Appliquer** valide ensemble les retouches des deux onglets et des différents côtés. **Ctrl+Z** les annule en une fois. **Annuler** ou **Échap** abandonne le brouillon. La sauvegarde automatique ne contient que les changements validés. Affiche le calque d’un trait masqué et déverrouille les éléments à modifier.

### Choisir et garder une couleur

1. Sélectionne **Territoire** ou **Frontière**. Chaque onglet a sa propre teinte. Déplace le curseur sur la bande arc-en-ciel puis dans le rectangle. La saturation augmente vers la droite, la luminosité vers le haut. Sur du noir ou du gris, remonte le curseur et décale-le vers la droite pour retrouver une couleur vive.
2. Tu peux aussi saisir un code `#RRGGBB`, cliquer sur une pastille ou rétablir la couleur de départ avec **Origine**. Au clavier, utilise **Tab** pour passer d’une zone du spectre à l’autre, puis les flèches. **Maj** multiplie le pas par dix.
3. Dans **Ma palette**, clique sur **+ Enregistrer**. La couleur apparaît parmi tes pastilles personnelles. Un clic la réutilise sur le côté ou le trait actif. L’icône de corbeille retire la teinte sélectionnée de la palette. Les couleurs ne se dupliquent pas, même si la casse du code change.
4. La palette conserve les couleurs RVB sur ce PC pour toutes tes cartes. Les opacités et les remplissages restent attachés aux éléments. Un enregistrement ou un retrait de couleur reste acquis même si tu annules les retouches de la carte. Le partage d’une carte ne transmet pas la palette personnelle.

### Ajuster une frontière

Avec **V**, prends le trait ou l’un de ses sommets. Tu peux aussi cliquer dans une surface liée puis utiliser **Choisir la frontière**. Au relâchement, les deux côtés d’une découpe se redessinent en conservant leur nom et leur couleur. **Ctrl+Z** annule ce geste en une fois. Si un voisin est verrouillé, si le tracé traverse l’eau ou si la fermeture devient ambiguë, la carte reste intacte. Lis le message en bas de la fenêtre.

**Détacher le territoire** conserve la forme actuelle et rend ses sommets indépendants. Supprimer la frontière conserve aussi les surfaces en place. Les contours automatiques des anciens projets sont reconnus au premier déplacement si leur géométrie et leurs caractéristiques de création correspondent exactement. Une province dessinée à la main ou une fiche historique reste indépendante.

### Suivre une île avec G

Laisse **Suivre le littoral** coché. Le cercle bleu indique le point retenu sur le bord terrestre, même si le clic vient juste de l’autre côté de la rive. Trois points distincts sur la même côte suivis d’Entrée délimitent l’île entière. Pour ne garder qu’une partie, clique sur deux points du rivage puis place un ou plusieurs sommets à l’intérieur. La liaison entre les deux points côtiers suit l’arc le plus court, y compris à la fermeture. Pour tracer un autre arc, ajoute des points intermédiaires. Les lacs restent visibles. Trois points autour d’un lac seul ne créent pas de surface vide.

**Alt** contourne l’aimant de proximité. Pour un polygone libre, désactive **Suivre le littoral**. Retour arrière enlève un clic même si le contour calculé comprend des centaines de sommets. Le dessin est inséré sous les tracés et le décor du même calque.

### Diviser une province existante

Avec **V**, sélectionne la surface sur son calque déverrouillé, puis **Diviser le territoire**. Choisis le nom, la couleur et la partie qui gardera le nom initial. Clique sur le contour doré, ajoute au besoin des points à l’intérieur et rejoins le contour. Le dernier clic crée la frontière et les deux territoires. **Échap** annule le dessin. **Ctrl+Z** annule l’opération complète.

Le bouton apparaît sur un territoire polygonal sans lissage, limité aux terres. Pour un ancien polygone, vérifie **Autres propriétés → Lissage** et **Limiter aux terres**. Tu peux diviser une partie à son tour. Déplace la frontière avec **V** pour ajuster les surfaces. Pour revenir en arrière plus tard, sélectionne la partie dont tu veux conserver l’aspect puis **Réunir les territoires**. Remonte les divisions de la plus récente à la plus ancienne. Les deux voisins issus de la même coupe doivent être disponibles, déverrouillés et sur le même calque.

## Routes et cours d’eau

| Outil | Utilisation |
|---|---|
| R · Route | **Chemin de terre** pour les ornières, **Chaussée pavée** pour les rangs décalés de pierres médiévales, **Sentier** pour les pistes et **Voie ferrée** pour les rails, traverses et ballast. |
| I · Rivière | Commence à la source, choisis **Cours naturel** ou **Rapides**, puis active **Élargir vers l’aval**. Clique dans l’eau pour arrêter le cours à la première rive rencontrée. Choisis **Canal maçonné** pour des berges régulières. |
| V · Sélection | Sélectionne un seul tracé pour changer son style. **Source → mer** recalcule les largeurs et **Inverser le profil** les échange. Les poignées de Bézier restent éditables. |

### Retoucher une voie, un cours d’eau ou un tracé

1. Active son calque et sélectionne le tracé avec **V**. Tu peux aussi choisir un élément dans **Modifier un tracé** avec **R**, **I** ou **L**, y compris à opacité nulle. Les coordonnées indiquent le premier sommet. Survole la liste pour lire les deux extrémités de la sélection.
2. Clique sur **Couleur et tracé…**. Déplace les curseurs et choisis une couleur dans le spectre ou dans **Ma palette**. L’échelle du motif apparaît seulement sur un trait texturé continu. La teinte se combine à la matière. Les reflets et les ombres restent visibles. La largeur relative de chaque nœud et les réglages des ponts sont conservés.
3. Décoche **Aperçu en direct** pour revoir l’original. Fais glisser la carte et utilise la molette pour inspecter le détail. **Échap** annule la retouche. **Appliquer** la valide en une opération, réversible avec **Ctrl+Z**.
4. Sous **Nouveau tracé**, **Palette…** donne accès au même nuancier que dans les territoires, la peinture unie, les textes, la lumière, la grille et les territoires datés. Pendant le dessin, le guide indique la teinte, la largeur et l’opacité. Les courbes, motifs et ponts définitifs se calculent à la fin du tracé.

### Relier deux îles en deux clics

Pour régler les dimensions et les raccords des franchissements de mer ou de rivière, voir [le guide de l’atelier](WORKSHOP.md#ajuster-les-proportions-et-les-transitions).

1. Choisis un calque dont l’écrêtage est **Partout**. Appuie sur **R**, choisis **Voie ferrée** et garde **Ponts entre îles** coché. Utilise un trait continu.
2. Clique à terre sur la première île. Vise la terre de la seconde. Le cercle doré annonce le pont.
3. Clique sur la seconde île. La voie est terminée sans appuyer sur Entrée. Les rails rejoignent les rives et le viaduc couvre l’eau. Si le tracé passe par une autre île assez large, la voie y reprend au sol.
4. Avec **V**, déplace les extrémités sur la terre pour ajuster le pont. **Ctrl+Z** retire toute la liaison créée.

Un clic en mer ne pose pas de pilier. Les deux terres doivent être séparées dans le masque créé avec **Terre** et **Océan**. Une baie ou un lac entre deux points de la même île ne suffit pas. Les routes ordinaires gardent leur contrainte terrestre.

### Franchir une rivière

Laisse **Ponts sur les rivières** activé dans **Route**. Trace un chemin à travers un cours d’eau de l’outil **Rivière**, ou dessine l’eau après la voie. Le bois suit le sentier et la terre, la pierre prolonge les pavés et le pont ferroviaire conserve ses rails. Le tablier épouse l’angle et la largeur du croisement. Déplace le cours d’eau ou la voie pour le repositionner. Il disparaît si les axes cessent de se croiser. Avec **V**, sélectionne la voie pour couper ou rétablir ses ponts.

Les pointillés, les tangences et les tracés presque parallèles sont exclus. Une simple texture d’eau ne crée pas de pont. Si la gomme ou un masque cache entièrement le croisement sur son calque, le pont disparaît aussi. Le pont est calculé dans le rendu et n’a pas de poignée indépendante.

Une largeur de 20 à 30 unités rend les détails plus visibles. **Échelle du motif** varie de 50 à 200 % indépendamment de la largeur. Les pointillés reviennent au trait simple et suspendent le décor ainsi que le profil variable. Les accessoires de gare et les trains sont dans **Plugins → Trains et industrie**.

En dehors des viaducs entre îles, les nouveaux tracés restent sur terre. Le repère vert indique un point terrestre, le rouge avertit d’un passage sur l’eau, le bleu désigne une rive et le doré la fermeture d’une boucle. L’accrochage rapproche les voies compatibles, les cours d’eau entre eux et les frontières entre elles. **Alt** évite un raccord de proximité. Pour les routes, contoure le lac ou arrête-toi au bord et place un tampon de pont. Un tampon ne transforme pas l’eau en sol. Seuls la mer et les lacs creusés avec **Océan** (X) découpent le masque. Les rivières vectorielles et la peinture bleue restent des objets de surface.

Retour arrière retire un sommet. Entrée, double-clic ou clic droit termine. Échap abandonne. Si un virage lissé déborde du sol, ZH Atlas tente d’ajuster ses poignées localement. Une traversée de l’eau conserve le brouillon pour correction. Le contrôle des déplacements, collages et poignées des tracés liés aux terres intervient avant modification de l’historique.

Les anciens objets conservent leur réglage de découpe. Pour rattacher un tracé existant avec V, choisis **Limiter aux terres** après avoir déplacé les portions maritimes. Les cartes restent au format v2. Les motifs détaillés sont matriciels dans le SVG mixte. Conserve une copie avant de réenregistrer dans une version antérieure.

## English

Choose **V → Path appearance…** for a single road, railway, river or custom path. Toggle **Live preview** to compare color, width, opacity and pattern scale. Press Esc to cancel or Apply to commit a single undo step. **Edit a path** under R, I or L can find transparent paths. All color fields share the same personal swatches via **Palette…**.

Start on land. Select **Territories** (F), choose **Border and territory** and either return to the first point, click **Close loop**, or join existing borders. To use the shoreline, start close to the coast, draw across the island and click in the ocean. Pick the smaller side, larger side or both before the last click. An open border creates no fill until an area closes. Undo removes the last border and its new territories together. Select a linked fill and use **Select border**, or drag the border itself with V. On release, the affected regions keep their IDs and styles. Undo reverts the entire move. **Detach territory** freezes a region for independent vertex editing. Locked neighbours or ambiguous cuts block the move. Use V and **Fill and border** to name and edit a region, or G to draw a polygon manually.

After drawing or reopening, use **F → Edit an existing shape** on the active layer even for invisible shapes. Select a shared stroke to edit either adjacent fill or select an area to edit its contributing strokes. Pick a swatch or enter a `#RRGGBB` color. Area opacity multiplies the base fill percentage. Set a separate width, color and opacity for the border. A free polygon uses its own outline in the area color. The map previews both tabs with the actual layer effects and shoreline. Drag to pan and use the wheel to zoom. Uncheck **Live preview** to see the original, then recheck it to resume. **Apply** saves any adjustments made across sides and visible layers in one undo step. **Cancel** discards them. Locked items stay read-only.

Choose **Territory** or **Border**. Drag the hue strip, then set saturation horizontally and brightness vertically. Use Tab, arrow keys and Shift for larger increments. Under **My palette**, click **+ Save color**. Click a saved swatch to reuse its RGB color, or select it and click the trash icon to remove it. Swatches persist on this PC across maps, independently of project edits, cancellations and undo. Opacity and fill belong to each shape.

With **Follow shoreline** enabled in G, click near either side of the coast. Three anchors on one shoreline and Enter select the whole island. Add an inland vertex to choose a portion. Consecutive coastal points follow the shorter arc. Alt skips proximity snapping.

Select an unsmoothed, land-clipped region with **V**, choose **Split territory**, assign a name and colour, then click the gold outline, optionally add interior bends and finish at another point on the outline. Move the new border to adjust both regions. To merge them, select the side to keep and choose **Reunite territories**. Reunite nested pairs from the inside out. Both parts must be unlocked on the same layer.

To connect islands, set layer clipping to **Everywhere**, choose **Road (R) → Railway** and keep **Island bridges** on with a solid stroke. Click dry land on one island and hover over a separate island. A gold ring indicates a bridge. Click once to finish the entire track. Use **V** to move its landings. A lake or bay on the same landmass does not qualify.

Keep **River bridges** checked to make wooden, masonry and railway spans appear at vector river crossings in either drawing order. Moving a participant updates its bridges. Select the road with V to turn them off. Dashed lines and grazing contacts are excluded. Fully masked crossings disappear. Only island railways can span the sea.

Choose **Road** (R) for dirt, paving, footpaths or railways. Under **River** (I), draw downstream, choose rapids or a natural river and enable **Widen downstream**. Click water to stop at the first bank. Adjust **Pattern scale** independently of width. Hold Alt to skip nearby connections. Red indicates a water crossing, blue marks the coast and gold marks loop closure. Only ocean cuts and the terrain mask determine what counts as water. Vector river art and blue paint remain on land. Use **Clip to land** on a selected legacy path to apply the new rule.

Backspace removes a point, Enter finishes and Escape cancels. Use V to adjust style and reverse river widths. Dashes suspend patterned and variable-width strokes. Keep a copy before saving with older versions.\n