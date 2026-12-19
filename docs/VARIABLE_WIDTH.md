# Largeur par nœud

Une rivière peut commencer par un filet d’eau et s’élargir jusqu’à son embouchure. Une route peut aussi se resserrer au passage d’un col. La largeur de chaque nœud est un pourcentage de la taille du trait. Une modification de cette taille redimensionne tout le profil.

## Dessiner un cours d’eau

1. Trace une rivière de la source vers la côte. Place quelques nœuds aux changements de direction et aux confluences.
2. Sélectionne uniquement ce tracé et ouvre **Largeur par nœud…**. Le tracé et son calque doivent être déverrouillés. Si le trait est pointillé, désactive les pointillés dans ses propriétés.
3. Choisis **Source → mer** pour une progression de 12 à 100 %. Utilise **Mer → source** si tu as dessiné dans l’autre sens. La progression initiale suit l’ordre des nœuds, indépendamment de la distance entre eux.
4. Choisis un **Nœud** selon son numéro et ses coordonnées. Règle **Largeur au nœud %** de 1 à 100 %. Avec une taille de 24 px, 25 % donnent un trait de 6 px hors contour.
5. Valide la boîte de dialogue. Enregistre le fichier `.zhatlas` pour retrouver les nœuds, leurs largeurs et les poignées de Bézier à la réouverture.

**Largeur constante** remet tous les nœuds à 100 %. Pour affiner localement le profil, double-clique sur le tracé pour insérer un nœud. Alt + clic supprime un nœud. L’interpolation est recalculée au voisinage des points ajoutés ou supprimés. Si deux nœuds sont très rapprochés, leur joint arrondi peut masquer une partie du rétrécissement. Éloigne les nœuds pour rendre la transition plus progressive.

## Compatibilité et export

| Cas | Comportement |
| --- | --- |
| Route, rivière, frontière, ligne continue | Le trait, son contour, son ombre et l’éventuel filet central ont le même profil. Le décalage de l’ombre reste lié à la taille globale. |
| Pointillés | Largeur constante. Repasser en trait continu réactive les valeurs enregistrées. |
| Région fermée | Le bord conserve une largeur constante. |
| PNG et tuiles | Le profil suit l’échelle de sortie. Le découpage utilise les mêmes points de calcul dans toutes les bandes. |
| SVG hybride | Sur les calques vectorisables, chaque passe du trait est une forme remplie. L’édition nœud par nœud reste disponible dans le projet d’origine. Les calques nécessitant une composition matricielle, les exports joueur et les recadrages suivent les règles habituelles d’aplatissement. |

### Notes pour le développement

`Item.Pressure` contient un coefficient de 0,01 à 1 par point. L’absence du tableau correspond à un trait uniforme. `WidthProfile.WidthAt` utilise une interpolation cubique d’Hermite monotone dans le paramètre du segment. Les tangentes s’annulent aux extrema locaux. Le moteur partage les valeurs de contrôle avec l’édition et subdivise ensemble les coordonnées et le diamètre, dans l’espace de la carte. La profondeur de subdivision est bornée en fonction du nombre de segments afin de contenir le coût des tracés importés. Les jonctions arrondies sont remplies en une seule passe par couleur afin de préserver l’opacité aux croisements.

Les tests de `VariableWidthTests` couvrent les largeurs, les courbes automatiques et manuelles, les nœuds confondus, les pointillés, les régions, l’actualisation du rendu, les projets portables et les exports SVG et PNG.

---

# Node widths

Select one unlocked continuous river, road, border or line. Open **Node widths…** and choose **Source → sea** to widen a river from 12% to 100% along the node sequence. Use **Sea → source** if you drew upstream. Choose a node by number and coordinates to adjust **Width at node %** from 1% to 100% of the overall line size. A 24 px line at 25% measures 6 px before the outline. Confirm the dialog and save the editable `.zhatlas` project.

**Uniform width** resets all values to 100%. Double-click the curve to insert a node and Alt-click to remove one. Neighboring widths are interpolated again after insertion or deletion. Increase the spacing between nodes when a wide round join hides a narrow section.

Dashed mode suspends the profile and returning to a continuous line restores it. Closed regions keep a uniform border. PNG and tile exports use the same map-space geometry. In hybrid SVG, eligible lines become filled vector outlines. Keep the original project for editing width values. Player views and cropped exports remain flattened.\n