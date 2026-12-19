# Étiquettes cartographiques

## Écrire et mettre en forme

1. Active **Texte**, choisis une police Windows et, si tu le souhaites, un modèle. Clique au point d’ancrage.
2. Saisis le nom dans la fenêtre **Étiquette**. La touche Entrée crée une nouvelle ligne. Le nom d’exemple dans l’aperçu disparaît dès la saisie.
3. Adapte les réglages et valide. Pour modifier une étiquette, double-clique dessus avec **Sélection** ou utilise **Modifier le texte**. Annuler laisse l’objet intact.
4. Pour modifier l’angle ou l’opacité d’un objet existant, utilise **Propriétés**.

Les neuf modèles couvrent les continents, royaumes, régions, capitales, villes, villages, océans, montagnes et rivières. Ils règlent la famille, le corps, la couleur, la graisse, l’italique, le contour, l’ombre, la lueur, l’alignement, l’espacement et la courbure. La boîte de dialogue conserve les réglages initiaux dans le premier choix. Les modifications d’un libellé restent individuelles.

| Réglage | Effet |
| --- | --- |
| Alignement | À gauche, au centre ou à droite du point. Sur une courbe, au début, au centre ou à la fin du tracé. |
| Espacement | De −15 % à 200 % du corps entre deux groupes de caractères. À 40 px, +10 % ajoute 4 px par intervalle. |
| Interligne | De 50 % à 400 % de l’interligne naturel de la police. |
| Arc | De −330° à 330°. À 0° le texte est droit. Avec un ancrage centré, la valeur positive abaisse les deux extrémités. |
| Lueur | De 0 % à 100 %. Halo doux et contrasté avec le texte. Le contour et l’ombre sont indépendants. |

Le trait de l’aperçu signale l’ancrage ou la trajectoire. Il disparaît du dessin final. L’aperçu ajuste le cadrage au texte et utilise un fond uni. Le zoom de la carte et ses filtres ne changent pas.

## Suivre un chemin

Sélectionne une route, une rivière, une frontière ou une ligne, puis choisis **Texte sur le tracé**. L’étiquette reçoit une copie des sommets et des éventuelles poignées de Bézier. Tu peux modifier sa trajectoire indépendamment, y compris après réouverture. Le sens initial favorise la lecture de gauche à droite. **Inverser le sens** échange les extrémités et les tangentes. Le lissage et l’alignement se règlent dans la boîte du texte.

Sur un chemin court, toutes les lignes diminuent dans la même proportion pour faire tenir la plus longue. Un chemin sans longueur utile revient à une composition droite. Pour une courbe très serrée, réduis le corps ou l’espacement afin d’éviter les chevauchements. **Détacher du tracé** replace le texte droit au centre de son emprise. La commande est réversible par annulation.

La copie est indépendante. Un changement apporté au tracé original ne déplace pas son libellé. Les restrictions de visibilité du calque ou du tracé au moment de la copie sont reportées sur le libellé. Si la source devient secrète plus tard, vérifie aussi l’étiquette indépendante avant de partager.

## Polices, formats et limites

- Les polices personnalisées installées localement dans Windows sont disponibles au même titre que les autres familles. Le fichier de carte conserve le nom sans incorporer le fichier de police. En cas d’absence, Windows et Skia peuvent substituer une autre famille. Installe la même famille sur l’autre poste pour retrouver le rendu attendu.
- Le mode courbe ou espacé conserve les graphèmes Unicode ensemble, y compris les accents combinés. La composition typographique complexe, le sens bidirectionnel automatique, les ligatures contextuelles et le placement automatique sans chevauchement ne sont pas assurés. La présence des symboles dépend de la police choisie.
- Les anciens projets sans réglages typographiques gardent le centrage, l’interligne naturel et le rendu par ligne. L’archive conserve désormais les courbes, les paramètres et la lueur. Le texte peut contenir jusqu’à 4 096 unités UTF-16.
- Le canevas, l’aperçu, le test de sélection et le SVG partagent la mise en page de `LabelTypesetter`. Sur les calques compatibles, le SVG conserve les lignes droites en texte et place une unité de texte par graphème sur une courbe ou quand l’espacement est personnalisé. Le rendu du filtre de lueur et des glyphes peut varier selon le lecteur SVG. Les poignées manuelles produisent des commandes cubiques.
- Les masques et réglages colorimétriques de calque, l’écrêtage, les opérations dépendant du fond et certains calques composites entraînent une rasterisation locale du SVG. Les vues joueur et les recadrages sont intégralement aplatis. Voir [Export](EXPORT.md).
- Les tests `TypographyTests` vérifient notamment l’ancien rendu par comparaison de pixels, les courbes, l’ajustement sur les tracés courts, les graphèmes, les archives et le repli SVG. Les dimensions des boîtes de sélection reposent sur les métriques de police, avec une marge pour les effets.

## English quick guide

Choose **Text**, pick a preset and click the map. Enter inserts a line break. Double-click a label with **Select** to edit its font, tracking, line height, alignment, signed arc, glow and other effects. Select a road, river, border or line and choose **Text on path** to create an editable, independent copy of its curve. Use **Reverse path** to change the reading direction and **Detach from path** to return to straight text. Long labels scale down to fit.

Fonts are resolved locally by name. Install the same family on other computers. Complex script shaping and automatic bidirectional layout are limited. Check the visibility of independent labels when changing a source path to GM-only. The player SVG contains only the final rendered image.\n