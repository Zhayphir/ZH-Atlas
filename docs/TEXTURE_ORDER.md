# Modifier la texture du sol

## Peindre la terre ou la mer

1. Choisis un calque visible et déverrouillé. Appuie sur **B** et garde **Texture du sol**. Ce mode est actif à l’ouverture du projet.
2. Choisis **Sur terre**, **Sur l’eau** ou **Partout**. La zone doit être compatible avec l’écrêtage du calque. Sélectionne une matière ou une couleur.
3. Passe le pinceau pour retoucher une zone. **Remplir la carte** recouvre la surface choisie. **Seau · zone connexe** suit une seule île ou étendue d’eau, y compris les trous de son contour.
4. Avec **Gomme → Texture du sol**, repasse sur la même surface du même calque. Tu retrouves le fond ou la matière des calques inférieurs. Pour retirer toute la peinture du calque, choisis **Options → Effacer la peinture du sol** et confirme. **Ctrl+Z** annule, **Ctrl+Y** rétablit.

La matière se mélange au terrain avant les ombres côtières, les plages et l’écume. Elle reste sous les biomes, les symboles, les tracés et le texte de toute la carte. Chaque calque conserve sa peinture. Un petit pinceau la signale sur sa vignette. La visibilité, le statut secret, l’opacité et l’écrêtage du calque s’appliquent au sol. Les masques artistiques, les filtres, le tri vertical et les modes de fusion du décor ne modifient pas la matière du terrain.

Les retouches restent attachées aux coordonnées de la carte. Le trait de côte les découpe si la terre change. Le compteur, la liste des objets, le clic, le lasso, le rectangle et **Ctrl+A** ignorent ces retouches. **Maj+clic** dans Peinture retrouve les matières au point choisi, avant les gommes et les masques. **Alt+clic** prélève la couleur finale affichée.

## Obtenir une lisière naturelle

Avec **B → Texture du sol**, règle **Bord doux** à 60 % pour obtenir une large transition. **Fondu naturel** dose les variations qui font pénétrer les matières l’une dans l’autre. Il démarre à 78 %. À zéro, le dégradé est régulier. Les bords durs et les remplissages restent nets. Le motif de la matière conserve sa position, même en passant d’une taille de pinceau à une autre. **Mes pinceaux** enregistre aussi ce réglage.

Peins par exemple un sol herbeux puis passe une brosse de 150 px en sable à cheval sur la prairie. Pour rendre la lisière plus franche, réduis la largeur du bord. **Appliquer au sol peint** modifie le fondu de toutes les peintures à bord doux du calque actif. Chaque trait garde sa largeur, son opacité et sa matière. Le bouton épargne les coups de gomme, aplats et biomes. **Ctrl+Z** annule l’ensemble.

## Peindre les biomes

**C** peint de véritables zones sur terre. Les touches successives proches du même biome se joignent. Les arbres et rochers du biome suivent cette zone. **Modifier → Largeur de transition** règle la lisière du biome. **Maj + clic** avec B ou C liste les matières et biomes des traits sous le pointeur avant les gommes et les masques.

La dernière matière posée sur ce calque recouvre les précédentes selon son opacité. Repeins une prairie sur une forêt pour ouvrir une clairière. **Gomme du sol** retire ensemble biomes et peintures sur le calque actif. Pour gommer uniquement la végétation et retrouver la prairie, place les biomes sur un calque distinct au-dessus du sol peint. Les villes, routes et autres objets restent au-dessus de toutes les matières.

## Reprendre une ancienne carte

Les anciennes cartes gardent leur rendu initial. Sur un calque avec d’anciens biomes, utilise **C → Intégrer les biomes au sol**. Cette action convertit ensemble les anciens biomes, peintures et gommes compatibles. L’ordre des gestes peut changer les raccords, en particulier lorsqu’une texture sépare deux biomes. Pour un calque sans biome, sélectionne le calque contenant les anciennes peintures, puis **Peinture → Texture du sol → Intégrer les peintures au sol**. Les traits passent sous tout le décor. Vérifie l’image et utilise **Ctrl+Z** pour annuler l’ensemble. Une peinture ancienne encore en mode objet peut masquer une nouvelle retouche du sol.

Le bouton s’affiche pour les calques compatibles. Déverrouille ou dissocie les traits si nécessaire. Les effets du calque, les liens à la chronologie et les anciennes gommes susceptibles d’effacer des objets peuvent empêcher la conversion. Tu peux gérer ces traits dans **Objets du calque**. Utilise **Enregistrer sous** avant conversion. Une version antérieure à la 0.5.8 peut refuser le journal de biomes ou perdre les réglages de fondu.

## Modes objet

- **Objet sur le calque** dépose une peinture dans la pile des objets. La gomme peut alors effacer les dessins précédents, y compris les biomes. Le tri vertical du calque s’applique. Cette option permet aussi d’utiliser les modes de fusion et les filtres de calque.
- **Objet sous le décor** reprend le classement antérieur. Vérifie la ligne **Cible**. Si le calque comporte d’anciennes superpositions, **Replacer les textures** réordonne les objets sans les convertir en matière du sol. Contrôle le résultat des anciennes gommes et annule au besoin. L’ordre explicite de ces traits est conservé à la sauvegarde.
- Peinture et gomme partagent le mode courant. Les traits en mode objet se gèrent dans la liste **Objets du calque**. La sélection ordinaire sur la carte les ignore.

### Cible du mode Objet sous le décor

- Sur un calque unique sans tri vertical, le prochain trait est inséré avant le premier objet de décor. Sur plusieurs calques, un calque de fond actif placé sous tous les décors est respecté.
- Si le calque actif est plus haut, l’éditeur recherche un fond existant à la limite du premier décor. Les calques intermédiaires vides ne détournent pas la gomme des biomes déjà peints. La cible automatique extérieure conserve le même statut **Secret MJ** et utilise un calque sans masque actif, correction colorimétrique, écrêtage ni fusion particulière.
- Au besoin, le premier trait crée un calque **Textures** juste sous le décor. C’est notamment le cas si un tri vertical empêcherait de fixer la profondeur. Le tri existant reste activé. Le nom affiché **Textures (nouveau)** indique cette création à venir.
- Un calque actif ou cible verrouillé ou invisible bloque le geste. Les traits verrouillés ne sont pas déplacés. Un déplacement entre calques est refusé si le calque source modifie le rendu par son opacité, un effet, un écrêtage, un masque actif ou un mode de fusion. Les groupes mixtes doivent d’abord être dissociés. Les masques, le littoral et les identifiants des objets restent intacts.

## English quick guide

Press **B** and keep **Ground texture** selected. Choose land, water or both. Paint with the brush, choose **Fill map** to cover that surface or use the bucket on one connected island. Ground material appears below all scenery and retains shore shading. It has no selectable objects. Use **Eraser → Ground texture** on the same layer to restore the underlying surface. Layer opacity, clipping, visibility and privacy apply. Artistic masks, blend modes and layer color filters affect artwork only.

With **B**, choose **Soft edge** for the width and **Natural blend** for the irregularity. Try 60% and 78%. Zero blend restores a uniform gradient. **Apply to painted ground** changes existing soft paint edges on the active layer in one undoable edit. It skips fills, hard edges, erasers and biomes.

Use **C** to paint connected land biomes. Adjust **Edit → Transition width** for a biome. Shift-click with B or C to pick a material. New paint covers earlier biomes. **Ground eraser** clears both paint and biomes on this layer. Use a separate layer above your painted terrain to erase only the biomes. **Apply biomes to ground** converts legacy biomes, paints and compatible erasers together. Save a copy before conversion. Builds older than 0.5.8 may reject the new biome journal or discard the blend.

For older maps, select the layer with paint objects and choose **Brush → Ground texture → Apply paint to ground**. Undo with **Ctrl+Z**. Locked, grouped, linked, filtered or potentially destructive edits can block conversion. **Object below scenery** retains legacy ordering. **Object on layer** enables deliberate overlays and erasing artwork. Manage both through **Layer objects**. Keep a separate copy before saving through an older build, which ignores ground edits.\n