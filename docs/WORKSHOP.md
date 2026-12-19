# Calques, biomes et placement · Layers, biomes and placement

## Prendre en main l’atelier

1. **Accueil** donne accès aux projets récents, aux favoris et aux dossiers. Clique sur **Descordia** ou **Auriane** pour modifier une copie. Les récupérations disponibles se trouvent au-dessus des exemples.
2. **Nouveau projet** ouvre douze modèles illustrés. Un ratio recalcule la hauteur à partir de la largeur. Le bouton ⇄ échange les deux valeurs. Choisis **Générer un monde** pour essayer une graine et voir le résultat avant de créer la carte. Le modèle de départ sert alors à choisir les dimensions.
3. **Fichier** rassemble la sauvegarde, les versions, l’export et les préférences. Le point doré signale des changements à enregistrer. **Carte** regroupe les réglages, les dimensions, les plugins et l’univers. Des raccourcis supplémentaires apparaissent quand la fenêtre est assez large.
4. **Ctrl+K** ouvre les commandes. Tape « pont », « foret » ou « calque », navigue avec les flèches et valide par Entrée. Échap ferme la recherche. **F6** et **Maj+F6** passent d’une partie de l’éditeur à l’autre. Sur la carte, **Tab** active la concentration. Dans un formulaire, Tab passe au contrôle suivant.
5. **Outil** et **Calques** en bas à gauche replient les panneaux séparément. Utilise aussi **Ctrl+Maj+I** et **Ctrl+Maj+L**. Sur un écran étroit, la pile se replie automatiquement. Clique sur le nom du calque sous le titre de l’outil pour en changer ou en créer un. Le premier bouton de la barre verticale affiche les noms des outils.
6. Tire un séparateur pour changer la largeur ou double-clique pour la rétablir. La carte conserve le centre de la vue zoomée et suit les bords en vue ajustée. **Carte → Réinitialiser la disposition** restaure les panneaux. La largeur, l’affichage des noms et la visibilité de la miniature sont enregistrés localement.
7. Dans **Terres** ou **Océan**, choisis **Pinceau**, **Contour** ou **Seau**. Entre une valeur directement à droite du réglage. Entrée l’applique, Échap l’abandonne. Une valeur hors limites restaure le réglage précédent.
8. Pour un tampon ou une matière, utilise la recherche et les filtres de catégorie et de pack. Les résultats arrivent par pages de douze. Le nom exact du dessin passe avant celui de la collection. Survole le dessin pour l’agrandir. Cliquer sur l’aperçu de la sélection efface les filtres et retrouve sa page.

## Ajuster les proportions et les transitions

**Voie ferrée.** Dans Route, choisis Voie ferrée puis **Voie et raccords du pont**. Sur une voie existante, active son calque et sélectionne-la avec **V**. **Ctrl+K** puis « raccords » ouvre aussi les réglages. La largeur est exprimée en pixels de la carte. Pour une île dessinée sur une carte de 1 200 × 750 px, commence par 8 px, un tablier de 136 %, un raccord de 2,5 et des piles espacées de 6. Cela donne un tablier de 10,88 px et une transition de 20 px à chaque entrée si les appuis le permettent. Les deux rails gardent le même écartement. Le pont entre îles et la détection des rivières s’activent séparément. Le réglage vaut pour les ponts d’une voie entière. Sur une sélection de voies, la largeur de chacune est conservée sauf si tu coches **Uniformiser la largeur des voies**.

**Villes et décor.** Sous Tampons, coche **Taille selon le décor** pour choisir une taille de départ qui tient compte de la carte et du sujet. Saisir ta propre largeur suspend cette adaptation. **Fondu au sol** compare le pied du dessin sur deux échantillons. Le choix du sol concerne uniquement l’aperçu. Essaie 52 % de fondu sur les 26 % du bas avec une teinte de 31 % pour une gare sur l’herbe. Réduis la hauteur si le mur disparaît. L’orientation du fondu suit celle du dessin. Un calque normal opaque laisse la teinte reprendre le terrain sous le bâtiment. Les masques, effets et modes de fusion qui isolent le calque peuvent limiter la teinte aux pixels de ce calque. Le curseur en cours de pose montre le fondu sur fond transparent.

Sur une carte existante, sélectionne les tampons sur leur calque, puis **Fondu au sol**. L’option **Adapter la taille de chaque décor à la carte** est facultative. Les objets verrouillés sont ignorés. Les réglages communs partent du premier objet compatible. **Appliquer** crée une seule opération annulable avec **Ctrl+Z**. Dans les outils de dessin, les réglages concernent les prochaines poses. La réouverture du projet conserve les réglages des objets posés.

**Lisières.** Appuie sur **C** et peins sur un même calque. La zone reste sous les chemins et les bâtiments. Choisis **Modifier** pour mettre à jour les zones de ce biome ou **Variante** pour conserver celles qui existent déjà. Décoche **Conserver le rendu classique** si nécessaire. Règle **Largeur de transition** vers 15 % pour des rocailles ou 80 % pour un bois sur prairie. L’**Espacement** à 135 % éloigne les arbres sans agrandir leur dessin. Le biome voisin de l’aperçu permet de juger la jonction. Peins ensuite ce voisin sur la carte, au contact du premier. Une gomme sépare les groupes de touches.

Pour changer uniquement la matière sous le décor, choisis **[Texture du sol](TEXTURE_ORDER.md)**. Le pinceau dessiné sur la vignette du calque signale cette peinture.

## Lire la pile

L’objet du dessus est au premier plan. Fais glisser une rangée vers le haut ou le bas pour changer l’ordre de dessin, ou utilise les flèches. L’œil règle la visibilité, le cadenas protège le contenu. Le calque actif est violet et son nom apparaît aussi à gauche, sous le nom de l’outil.

- **Objets** permet de retrouver un dessin couvert et de centrer la vue dessus. **Options** ouvre les réglages, le tri, le secret MJ, l’écrêtage et les masques. **Pile** ramène aux miniatures.
- **Navigation** replie la miniature de la carte pour afficher davantage de calques. Tire les séparateurs verticaux pour régler les panneaux. **Tab** masque les panneaux.
- Une miniature représente le contenu individuel du calque. Le damier représente la transparence. Les calques denses sont échantillonnés. Le résultat combiné se lit sur la carte centrale. Les miniatures sont cachées en vue joueur.

### Essayer une fusion

Dessine la terre, ajoute un calque de peinture et règle **Peinture → Objet sur le calque**. Peins en bleu foncé. Ouvre la liste **Fusion** en haut à droite, survole **Produit** et clique pour valider. Ajuste ensuite **Opacité**. Pour revenir en arrière, appuie sur **Ctrl+Z**. Survoler les modes laisse l’historique intact. Le masque terrestre est commun à la carte. La fusion agit sur les objets du calque, y compris la peinture en mode objet. Le sol et les nouveaux biomes conservent leur matière.

| Effet recherché | Modes |
| --- | --- |
| Conserver le dessin | Normal |
| Ombrer | Produit, Obscurcir, Densité couleur + |
| Éclairer | Superposition, Éclaircir, Densité couleur – |
| Travailler le contraste | Incrustation, Lumière tamisée, Lumière crue |
| Comparer les teintes | Différence, Exclusion |
| Transférer une composante | Teinte, Saturation, Couleur, Luminosité |

## Peindre une forêt continue

1. Crée une île avec **M**. Ajoute un calque **Biomes** au-dessus du terrain pour retrouver sa texture en gommant un biome.
2. Appuie sur **C** ou clique sur la feuille. Choisis **Forêt de feuillus**. Clique deux fois à des endroits proches, puis prolonge la zone par un glissement. Les bords de la même matière se rejoignent et les arbres se répartissent sur le sol. Le littoral laisse l’océan dégagé.
3. Clique sur **Variante**. Nomme-la, choisis la matière du sol, la famille de décor, la taille des détails, la densité, l’échelle de texture et l’irrégularité du bord. L’aperçu montre des touches voisines. **Créer** sélectionne la variante pour le prochain geste. **Nouveau** part d’un sol en herbe sans décor.
4. **Modifier** met à jour les traits de ce biome dans le projet. Une zone verrouillée protège sa définition commune. **Variante** conserve le style initial. **Maj + clic** retrouve une matière. Utilise **Gomme du sol** sur une zone à remplacer, puis repeins. **Ctrl+Z** annule.
5. Les définitions sont enregistrées dans le projet. Seule une définition inutilisée peut être retirée de la palette. Les illustrations du biome restent ancrées aux coordonnées de la carte. Pour un arbre déplaçable, utilise **Tampons**.

Les touches consécutives d’une même définition se réunissent sur le même calque. Leur proximité dépend du diamètre. Repasser au pinceau ou à la gomme du sol termine la série. Consulte le [guide du fondu et de la conversion](TEXTURE_ORDER.md). Un espace important, un autre calque ou une variante crée une zone distincte. Les tampons déjà placés et les cartes anciennes conservent leur dessin.

## Déplacer la terre et poser des tampons

Avec **V**, clique sur une terre ou un creux d’eau du calque actif. La surbrillance montre le geste d’origine, avec son numéro dans le calque. L’irrégularité finale du littoral résulte de tous les gestes combinés. Maintiens **Maj** pour démarrer une sélection rectangulaire au-dessus de la terre.

Avec **O**, choisis un tampon. Le point de couleur repère son ancrage. Maintiens le clic, ajuste la position et relâche. **Maj + molette** change la taille, **Ctrl + molette** la rotation, **H** et **J** les symétries. L’image en surimpression est atténuée. En dispersion, elle indique un exemple. La composition finale tient compte des masques et des autres calques.

Avec **V** ou **O**, fais un clic droit sur un tampon visible du calque actif. **Reprendre la pose** reprend le dessin, les symétries, la rotation, la taille et l’opacité d’un tampon disponible et non secret. **Supprimer ce tampon** ne retire que celui dont le nom figure dans le menu. **Ctrl+Z** le restaure.

## Territoires

Le même outil réunit **Frontière et territoire** (F), **Île ou polygone** (G) et **Frontière seule**. Donne un nom facultatif avant le tracé. **Modifier une province** filtre les surfaces du calque pour retrouver la frontière, diviser ou réunir des territoires. Voir le [carnet des voies](VOIES.md).

## English

## Scale, bridges and ground blending

Choose **Road → Railway → Track and bridge approaches** or search for “rail approaches” with **Ctrl+K**. On a 1200 × 750 map, try 8 px, 136 % deck width, a 2.5-width approach and 6 widths between piers. A ramp then takes up to 20 map pixels per bank. Rail gauge stays constant. River and island detection have independent switches. Settings apply to the whole track. Multi-selection preserves each width until you opt into a common width.

**Stamps → Size by subject** suggests an initial scale. A manual width overrides it. **Ground blending** compares the original with the result on a sample surface. Start with 52 % fade, 26 % base height and 31 % tint for buildings. The ground choice only affects the preview. On isolated layers, tint draws from existing colors within that layer. The cursor preview uses a transparent background. Use **V** on the correct layer to edit existing objects. Compatible unlocked items share the first item's settings in a single undoable edit. Resizing existing stamps is optional.

Press **C** to paint adjoining biomes on a common layer. They stay beneath roads and scenery. **Edit** updates the definition across the map. **Variant** keeps the original areas intact. Uncheck **Use legacy edges** if necessary. Try a transition width of 15 % for rock or 80 % for woodland. At 135 % spacing, trees are farther apart. The neighbouring biome in the preview is an example. Paint it on the map to create the transition. Painting another texture or using Ground eraser separates stroke groups.

Home opens editable copies of Descordia and Auriane. New project offers twelve illustrated presets. Pick a ratio, swap width and height or preview a generated world by seed. The gold dot by the document name indicates unsaved changes. Use File for saving, versions and settings. Map includes dimensions, plugins and world records.

Press **Ctrl+K** to find a command by name or purpose. Try “forest” or “bridge”. Use the arrow keys and Enter. Esc closes search. **F6** and **Shift+F6** move between the toolbar, inspector, layers, map, status and header. On the canvas Tab toggles focus mode. Inside a form Tab moves to the next control.

Toggle Tool and Layers independently with **Ctrl+Shift+I** and **Ctrl+Shift+L**. Use the name under the tool title to pick a layer even on a narrow screen. Toggle labels from the first toolbar button. Double-click a divider to restore its width. Resizing keeps a zoomed view centered. Choose **Map → Reset workspace** to restore the layout.

Choose Brush, Outline or Bucket in Land or Ocean. In numeric fields use Enter to apply and Esc to cancel. Filter stamps and textures by category or pack and hover over artwork for a larger view. Click the current asset to reset the filters and find its page.

Layers are shown front to back. Drag a row or use the arrows to change depth. Toggle the eye or lock, choose **Objects** to find an item and **Options** for masks, clipping, folders and adjustments. Collapse **Navigator** to make more room. Thumbnails show individual layers with sampling on dense scenes. Player view hides the stack. Hover over any of the 16 blend modes to preview it, click to apply, then adjust **Opacity**. Blending affects artwork. Terrain geometry is shared across the map.

Use **C** on a separate layer above your base paint. Choose a biome and click or paint. Nearby strokes using the same definition merge into a continuous area. An eraser stroke on that layer starts a new group. **New** starts from grass. **Variant** copies the current definition. **Edit** updates existing strokes together. Choose the ground, texture scale, border roughness, natural features, density and feature size. A locked use protects the shared definition. Shift-click to resume a biome and use **Ground eraser** to remove part of it. See [natural blending](TEXTURE_ORDER.md#english-quick-guide). Only unused definitions can be removed. Save the project to keep your library.

Select land with **V** to highlight the original operation before coastline irregularity. Hold Shift to drag a selection box over terrain. Use **O** to preview a stamp, drag and release to place it. Shift + wheel scales, Ctrl + wheel rotates. H and J flip. In V or O, right-click an eligible stamp and choose **Reuse placement** or **Delete this stamp**. Undo with Ctrl+Z.

Choose **Territories** for linked borders and regions (F), an island or a polygon (G), or a border only. Optionally name the new territory before drawing. **Edit a province** finds existing regions on the active layer. See [Paths and regions](VOIES.md#english).

This preview adds optional project data and new blend modes. Keep a separate copy of projects you still edit in older versions.\n