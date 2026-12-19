# Exporter une carte

Dans l’éditeur, ouvrir **Exporter** avec **Ctrl + P**. Choisir la carte entière, le calque actif, la sélection ou la zone visible. Vérifier les dimensions en pixels et les options de grille et de texte avant d’enregistrer. Conserver le projet `.zhatlas` pour retravailler la carte.

## Choisir une sortie

| Usage | Format conseillé | Particularités |
| --- | --- | --- |
| Partage sans perte, grande image ou transparence | PNG | Rendu par bandes, compression sans perte |
| Aperçu léger | JPEG ou WebP | Qualité réglable. Le JPEG ne porte pas de transparence |
| Impression | TIFF ou PDF | Les dimensions physiques correspondent à 300 pixels par pouce. Une image de 3 000 × 2 100 pixels représente 25,4 × 17,78 cm |
| Retouche de chemins et de noms | SVG mixte | Géométrie et textes compatibles, rendus PNG intégrés pour le reste |
| Plateau découpé | ZIP de tuiles PNG | Plusieurs images indépendantes |
| Comparaison de couches | ZIP par calque | Les images partagent le fond de terrain |

Les formats JPEG et WebP de cette version sont limités à 70 millions de pixels et 16 383 pixels par axe pour leur encodage en mémoire. Utiliser un format par bandes pour les sorties plus grandes. Le DPI d’impression ne remplace pas la résolution réelle du document.

## Partager avec les joueurs

**Activer la vue joueur et vérifier l’aperçu.** Les objets et calques signalés secrets sont exclus avant rendu. Les fiches de l’univers ne sont pas jointes aux images. Un nom secret saisi dans un libellé ordinaire sera visible. Vérifier aussi les fonds importés et les noms de fichiers.

- En mode joueur, le SVG contient une seule image PNG intégrée. Il ne contient ni chaîne de texte cartographique, ni tracé éditable, ni image source récupérable séparément. Le PDF joueur reçoit également les pixels finaux, par bandes limitées au cadre. Un éditeur de documents ne peut pas désactiver une gomme ou déplacer un cache pour retrouver un libellé sous-jacent.
- En mode maître du jeu, un SVG de carte entière et un PDF peuvent contenir des éléments individuels sous des objets visibles. Le PDF hors mode joueur peut également conserver de la géométrie hors du cadre. Ne pas utiliser un rectangle opaque ou un simple recadrage comme protection.
- Pour un partage confidentiel, contrôler le fichier final. Privilégier une image unique en vue joueur. Un ZIP par calque permet d’observer chaque couche indépendamment du reste. Un projet modifiable, une sauvegarde ou un pack peut contenir des données privées.

Le brouillard de guerre est opaque dans les images joueur. En présence de brouillard, le ZIP joueur par calque est refusé pour empêcher l’accès aux couches sous-jacentes. Le ZIP de tuiles reste disponible. L’export d’une sélection conserve les masques du calque et la côte commune. Les indicateurs temporaires de l’éditeur restent exclus. Le format SVG utilise une image pour les filtres et masques incompatibles.

## TIFF

Le moteur prend en charge les extensions `.tif` et `.tiff`. Il écrit un TIFF classique à une image, en ordre petit-boutiste. Chaque pixel contient quatre composantes de huit bits dans l’ordre rouge, vert, bleu, alpha indépendant. Les deux résolutions valent 300 ppp. La compression Deflate sans perte s’effectue séparément pour chaque bande. L’API accepte aussi `CompressionLevel.NoCompression` pour les lecteurs anciens.

Le format classique adresse les octets sur 32 bits. Si le volume brut excède 4 Gio moins 8 Mio réservés à la structure et à la compression, choisir PNG ou des tuiles. Le moteur ne produit ni BigTIFF, ni séparation CMJN, ni profil colorimétrique d’imprimerie. Références techniques disponibles dans [TIFF 6.0](https://image-js.github.io/tiff/media/TIFF6.pdf) et [les constantes LibTIFF](https://libtiff.gitlab.io/libtiff/api/tiff_8h.html).

## SVG mixte

Pour garder les objets compatibles éditables, exporter la **carte entière hors vue joueur**. Le [format SVG](https://www.w3.org/TR/SVG2/) contient ses images PNG directement dans le fichier et ne fait aucun appel à une bibliothèque en ligne. Le texte est écrit avec un sérialiseur XML. Les polices restent des références locales. Un ordinateur où la police manque peut afficher une typographie différente.

- Les lignes, routes, frontières, rivières et régions compatibles deviennent des chemins. Les noms sont exportés en texte et les grilles en chemins. Les ombres et liserés peuvent créer des éléments supplémentaires.
- Le rendu des textures, du terrain et des illustrations est matriciel. Une gomme ou un mélange dans un calque translucide peut imposer l’aplatissement de ce calque. Une lumière, un mode de fusion spécial ou un pinceau écrêté peut imposer l’aplatissement de la pile jusqu’au calque concerné. Placer la toponymie et les frontières sur des calques normaux au-dessus des effets pour faciliter leur retouche.
- Un recadrage, même hors vue joueur, produit une seule image PNG intégrée. Le contenu extérieur au cadre est ainsi exclu. Une région explicitement égale au cadre complet conserve le comportement de la carte entière.
- Les corrections de couleur reposent sur une matrice SVG. Le vignettage est omis sur fond transparent dans le SVG mixte. L’interprétation des filtres et des polices dépend du lecteur. Pour une correspondance graphique plus fidèle, employer le PNG ou le TIFF.
- L’alternance fréquente d’images et de tracés peut produire plusieurs PNG intégrés et alourdir le SVG. L’[import SVG sécurisé](SVG.md) vise un sous-ensemble de formes simples. Il ne constitue pas un aller-retour d’édition du SVG mixte.

## Vérifications et limites

L’export écrit un fichier temporaire local, puis remplace la destination après succès. L’annulation est vérifiée entre les bandes, durant leur encodage ou entre les objets vectoriels. Les codecs et la finalisation d’un document peuvent retarder la réponse. Les bandes limitent le tampon de pixels utilisé par le rendu. La consommation totale dépend aussi des caches, du contenu et de la mémoire retenue par le générateur PDF.

Les tests de [formats complémentaires](../tests/ZHAtlas.Tests/MoreFormatsTests.cs) relisent les tables des bandes TIFF et les pixels, contrôlent la structure XML du SVG, comparent la sortie joueur à une scène sans secrets et vérifient la conservation d’une destination précédente après annulation. Les essais ne garantissent pas un résultat identique dans tous les lecteurs.\n